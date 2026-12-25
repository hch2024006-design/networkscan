package com.hachihi.networkscanner.engine

import android.annotation.SuppressLint
import android.content.Context
import android.net.wifi.ScanResult
import android.net.wifi.WifiManager
import android.os.Build
import com.hachihi.networkscanner.core.NetworkUtils
import com.hachihi.networkscanner.model.MonitorTickReport
import com.hachihi.networkscanner.model.WifiAp
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.withContext
import java.net.InetAddress
import java.net.InetSocketAddress
import java.net.Socket

object ProbeHelper {
    suspend fun tcpOrReachableRtt(target: String, timeoutMs: Int = 1200): Double = withContext(Dispatchers.IO) {
        val clean = NetworkUtils.cleanTargetHost(target)
        if (clean.isBlank()) return@withContext -1.0
        // Try fast TCP connect on common ports (53 for DNS like 1.1.1.1, 80/443 for routers/hosts)
        val probePorts = if (clean == "1.1.1.1" || clean == "8.8.8.8") listOf(53, 443) else listOf(80, 443, 22, 53)
        for (p in probePorts) {
            val start = System.nanoTime()
            val ok = runCatching {
                Socket().use { it.connect(InetSocketAddress(clean, p), timeoutMs) }
                true
            }.getOrDefault(false)
            if (ok) return@withContext (System.nanoTime() - start) / 1_000_000.0
        }
        val start = System.nanoTime()
        val reachable = runCatching { InetAddress.getByName(clean).isReachable(timeoutMs) }.getOrDefault(false)
        if (reachable) (System.nanoTime() - start) / 1_000_000.0 else -1.0
    }
}

class RealtimeMonitorTracker {
    private var sent = 0
    private var received = 0
    private var downtimeSec = 0
    private var lastDownTimestampMs = 0L
    private val history = ArrayDeque<Double>()

    fun reset() {
        sent = 0
        received = 0
        downtimeSec = 0
        lastDownTimestampMs = 0L
        history.clear()
    }

    suspend fun tick(target: String, intervalSec: Int): MonitorTickReport {
        val rtt = ProbeHelper.tcpOrReachableRtt(target, 1200)
        val alive = rtt >= 0
        sent++
        if (alive) {
            received++
            lastDownTimestampMs = 0L
        } else {
            val now = System.currentTimeMillis()
            downtimeSec += if (lastDownTimestampMs > 0L) ((now - lastDownTimestampMs) / 1000L).toInt().coerceAtLeast(1) else intervalSec
            lastDownTimestampMs = now
        }
        history.addLast(if (alive) rtt else -1.0)
        while (history.size > 60) history.removeFirst()

        val loss = if (sent > 0) ((sent - received) * 100.0 / sent) else 0.0
        return MonitorTickReport(
            isAlive = alive,
            lastRttMs = if (alive) rtt else 0.0,
            sentPackets = sent,
            receivedPackets = received,
            packetLossPercent = loss,
            totalDowntimeSeconds = downtimeSec,
            rttHistory = history.toList()
        )
    }
}

data class ConnectedWifiInfo(
    val connected: Boolean = false,
    val ssid: String = "",
    val bssid: String = "",
    val rssi: Int = 0,
    val frequencyMhz: Int = 0,
    val channel: Int = 0,
    val band: String = "",
    val linkSpeedMbps: Int = 0,
    val ipAddress: String = ""
)

object WifiProReader {
    @Suppress("DEPRECATION")
    fun readConnected(context: Context): ConnectedWifiInfo {
        return try {
            val wm = context.applicationContext.getSystemService(Context.WIFI_SERVICE) as? WifiManager ?: return ConnectedWifiInfo()
            val info = wm.connectionInfo ?: return ConnectedWifiInfo()
            val rawSsid = info.ssid?.trim('"') ?: ""
            val ssid = if (rawSsid == "<unknown ssid>" || rawSsid == "0x") "" else rawSsid
            val freq = info.frequency
            val rssi = info.rssi
            val connected = NetworkUtils.getConnectionType(context) == "wifi" || (freq > 0 && rssi > -120 && rssi < 0)
            ConnectedWifiInfo(
                connected = connected,
                ssid = ssid.ifBlank { if (connected) "Wi-Fi" else "" },
                bssid = info.bssid?.takeIf { it != "02:00:00:00:00:00" } ?: "",
                rssi = if (rssi < 0 && rssi > -120) rssi else 0,
                frequencyMhz = freq,
                channel = NetworkUtils.frequencyToChannel(freq),
                band = NetworkUtils.frequencyToBand(freq),
                linkSpeedMbps = info.linkSpeed.coerceAtLeast(0),
                ipAddress = NetworkUtils.getLocalIpAddress(context)
            )
        } catch (_: Exception) {
            ConnectedWifiInfo()
        }
    }

    @SuppressLint("MissingPermission")
    @Suppress("DEPRECATION")
    fun scanNearby(context: Context, connectedBssid: String): List<WifiAp> {
        return try {
            val wm = context.applicationContext.getSystemService(Context.WIFI_SERVICE) as? WifiManager ?: return emptyList()
            runCatching { wm.startScan() }
            val results: List<ScanResult> = wm.scanResults ?: emptyList()
            results.map { sr ->
                val ssid = if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.TIRAMISU) {
                    sr.wifiSsid?.toString()?.trim('"') ?: ""
                } else {
                    sr.SSID ?: ""
                }
                val caps = sr.capabilities ?: ""
                val sec = when {
                    "WPA3" in caps -> "WPA3"
                    "WPA2" in caps -> "WPA2"
                    "WPA" in caps -> "WPA"
                    "WEP" in caps -> "WEP"
                    else -> "Open"
                }
                WifiAp(
                    ssid = ssid.ifBlank { "(Hidden)" },
                    bssid = sr.BSSID ?: "",
                    rssi = sr.level,
                    frequencyMhz = sr.frequency,
                    channel = NetworkUtils.frequencyToChannel(sr.frequency),
                    band = NetworkUtils.frequencyToBand(sr.frequency),
                    security = sec,
                    connected = connectedBssid.isNotBlank() && sr.BSSID.equals(connectedBssid, ignoreCase = true)
                )
            }.sortedByDescending { it.rssi }
        } catch (_: Exception) {
            emptyList()
        }
    }
}
