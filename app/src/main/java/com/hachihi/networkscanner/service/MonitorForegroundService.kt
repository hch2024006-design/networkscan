package com.hachihi.networkscanner.service

import android.app.Notification
import android.app.NotificationChannel
import android.app.NotificationManager
import android.app.PendingIntent
import android.app.Service
import android.content.Context
import android.content.Intent
import android.content.pm.ServiceInfo
import android.os.Build
import android.os.IBinder
import androidx.core.app.NotificationCompat
import com.hachihi.networkscanner.MainActivity
import com.hachihi.networkscanner.R
import com.hachihi.networkscanner.engine.RealtimeMonitorTracker
import com.hachihi.networkscanner.model.MonitorTickReport
import kotlinx.coroutines.CoroutineScope
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.Job
import kotlinx.coroutines.SupervisorJob
import kotlinx.coroutines.cancel
import kotlinx.coroutines.delay
import kotlinx.coroutines.flow.MutableStateFlow
import kotlinx.coroutines.flow.StateFlow
import kotlinx.coroutines.flow.asStateFlow
import kotlinx.coroutines.isActive
import kotlinx.coroutines.launch

/**
 * Keeps continuous IP monitoring alive in the background with an ongoing notification.
 */
class MonitorForegroundService : Service() {
    private val serviceScope = CoroutineScope(SupervisorJob() + Dispatchers.IO)
    private var monitorJob: Job? = null
    private val tracker = RealtimeMonitorTracker()

    override fun onBind(intent: Intent?): IBinder? = null

    override fun onCreate() {
        super.onCreate()
        createChannel()
    }

    override fun onStartCommand(intent: Intent?, flags: Int, startId: Int): Int {
        if (intent?.action == ACTION_STOP) {
            stopMonitoring()
            stopSelf()
            return START_NOT_STICKY
        }

        val target = intent?.getStringExtra(EXTRA_TARGET)?.takeIf { it.isNotBlank() } ?: "1.1.1.1"
        val intervalSec = (intent?.getIntExtra(EXTRA_INTERVAL_SEC, 2) ?: 2).coerceIn(1, 30)

        val notification = buildNotification(target, "Starting...")
        if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.Q) {
            startForeground(NOTIF_ID, notification, ServiceInfo.FOREGROUND_SERVICE_TYPE_DATA_SYNC)
        } else {
            startForeground(NOTIF_ID, notification)
        }

        startLoop(target, intervalSec)
        return START_STICKY
    }

    private fun startLoop(target: String, intervalSec: Int) {
        monitorJob?.cancel()
        tracker.reset()
        _isRunning.value = true
        _activeTarget.value = target
        var fails = 0
        var alerted = false
        val nm = getSystemService(Context.NOTIFICATION_SERVICE) as NotificationManager

        monitorJob = serviceScope.launch {
            while (isActive) {
                val rep = tracker.tick(target, intervalSec)
                _latestReport.value = rep
                fails = if (rep.isAlive) 0 else fails + 1

                val text = if (rep.isAlive) {
                    "RTT: %.1f ms · Loss: %.1f%% (%d/%d)".format(
                        rep.lastRttMs, rep.packetLossPercent, rep.receivedPackets, rep.sentPackets
                    )
                } else {
                    "UNREACHABLE ($fails) · Downtime: ${rep.totalDowntimeSeconds}s"
                }
                nm.notify(NOTIF_ID, buildNotification(target, text))

                if (fails >= 3 && !alerted) {
                    alerted = true
                    nm.notify(
                        ALERT_NOTIF_ID,
                        NotificationCompat.Builder(this@MonitorForegroundService, CHANNEL_ALERT)
                            .setSmallIcon(R.mipmap.ic_launcher)
                            .setContentTitle("Host unreachable: $target")
                            .setContentText("Failed $fails consecutive probes.")
                            .setPriority(NotificationCompat.PRIORITY_HIGH)
                            .setAutoCancel(true)
                            .build()
                    )
                } else if (fails == 0 && alerted) {
                    alerted = false
                    nm.notify(
                        ALERT_NOTIF_ID,
                        NotificationCompat.Builder(this@MonitorForegroundService, CHANNEL_ALERT)
                            .setSmallIcon(R.mipmap.ic_launcher)
                            .setContentTitle("Host recovered: $target")
                            .setContentText("Total downtime: ${rep.totalDowntimeSeconds}s")
                            .setPriority(NotificationCompat.PRIORITY_DEFAULT)
                            .setAutoCancel(true)
                            .build()
                    )
                }
                delay(intervalSec * 1000L)
            }
        }
    }

    private fun stopMonitoring() {
        monitorJob?.cancel()
        monitorJob = null
        _isRunning.value = false
    }

    private fun createChannel() {
        val nm = getSystemService(Context.NOTIFICATION_SERVICE) as NotificationManager
        nm.createNotificationChannel(
            NotificationChannel(CHANNEL_MONITOR, "IP Monitor", NotificationManager.IMPORTANCE_LOW)
        )
        nm.createNotificationChannel(
            NotificationChannel(CHANNEL_ALERT, "Network Alerts", NotificationManager.IMPORTANCE_HIGH)
        )
    }

    private fun buildNotification(target: String, statusText: String): Notification {
        val openIntent = PendingIntent.getActivity(
            this, 0, Intent(this, MainActivity::class.java),
            PendingIntent.FLAG_UPDATE_CURRENT or PendingIntent.FLAG_IMMUTABLE
        )
        val stopIntent = PendingIntent.getService(
            this, 1, Intent(this, MonitorForegroundService::class.java).apply { action = ACTION_STOP },
            PendingIntent.FLAG_UPDATE_CURRENT or PendingIntent.FLAG_IMMUTABLE
        )
        return NotificationCompat.Builder(this, CHANNEL_MONITOR)
            .setSmallIcon(R.mipmap.ic_launcher)
            .setContentTitle("Monitoring $target")
            .setContentText(statusText)
            .setContentIntent(openIntent)
            .setOngoing(true)
            .addAction(0, "Stop", stopIntent)
            .build()
    }

    override fun onDestroy() {
        stopMonitoring()
        serviceScope.cancel()
        super.onDestroy()
    }

    companion object {
        const val ACTION_START = "com.hachihi.networkscanner.MONITOR_START"
        const val ACTION_STOP = "com.hachihi.networkscanner.MONITOR_STOP"
        const val EXTRA_TARGET = "target"
        const val EXTRA_INTERVAL_SEC = "interval_sec"
        private const val CHANNEL_MONITOR = "monitor_ongoing"
        private const val CHANNEL_ALERT = "network_alerts"
        private const val NOTIF_ID = 1001
        private const val ALERT_NOTIF_ID = 1002

        private val _isRunning = MutableStateFlow(false)
        val isRunning: StateFlow<Boolean> = _isRunning.asStateFlow()

        private val _activeTarget = MutableStateFlow("")
        val activeTarget: StateFlow<String> = _activeTarget.asStateFlow()

        private val _latestReport = MutableStateFlow<MonitorTickReport?>(null)
        val latestReport: StateFlow<MonitorTickReport?> = _latestReport.asStateFlow()

        fun start(context: Context, target: String, intervalSec: Int) {
            val intent = Intent(context, MonitorForegroundService::class.java).apply {
                action = ACTION_START
                putExtra(EXTRA_TARGET, target)
                putExtra(EXTRA_INTERVAL_SEC, intervalSec)
            }
            context.startForegroundService(intent)
        }

        fun stop(context: Context) {
            val intent = Intent(context, MonitorForegroundService::class.java).apply {
                action = ACTION_STOP
            }
            runCatching { context.startService(intent) }
        }
    }
}
