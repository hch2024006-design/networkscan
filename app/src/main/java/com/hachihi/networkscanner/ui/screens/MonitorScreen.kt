package com.hachihi.networkscanner.ui.screens

import android.Manifest
import android.content.pm.PackageManager
import android.os.Build
import androidx.activity.compose.rememberLauncherForActivityResult
import androidx.activity.result.contract.ActivityResultContracts
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.PaddingValues
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.Spacer
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.height
import androidx.compose.foundation.layout.width
import androidx.compose.foundation.lazy.LazyColumn
import androidx.compose.material.icons.Icons
import androidx.compose.material.icons.outlined.PlayArrow
import androidx.compose.material.icons.outlined.Stop
import androidx.compose.material3.Button
import androidx.compose.material3.ButtonDefaults
import androidx.compose.material3.FilterChip
import androidx.compose.material3.Icon
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.OutlinedTextField
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.platform.LocalContext
import androidx.compose.ui.platform.testTag
import androidx.compose.ui.unit.dp
import androidx.core.content.ContextCompat
import com.hachihi.networkscanner.ui.components.KpiCard
import com.hachihi.networkscanner.ui.components.PanelCard
import com.hachihi.networkscanner.ui.components.PingSparklineChart
import com.hachihi.networkscanner.ui.components.StatusPill
import com.hachihi.networkscanner.ui.theme.AppColors
import com.hachihi.networkscanner.ui.theme.JetBrainsMonoFamily
import com.hachihi.networkscanner.ui.viewmodel.MainUiState

@Composable
fun MonitorScreen(
    state: MainUiState,
    onTargetChange: (String) -> Unit,
    onIntervalChange: (Int) -> Unit,
    onToggleMonitor: () -> Unit
) {
    val en = state.isEn
    val ctx = LocalContext.current
    val rep = state.monitorReport

    val notifLauncher = rememberLauncherForActivityResult(
        ActivityResultContracts.RequestPermission()
    ) { _ ->
        onToggleMonitor()
    }

    fun handleToggle() {
        if (!state.isMonitoring && Build.VERSION.SDK_INT >= Build.VERSION_CODES.TIRAMISU) {
            val granted = ContextCompat.checkSelfPermission(ctx, Manifest.permission.POST_NOTIFICATIONS) ==
                PackageManager.PERMISSION_GRANTED
            if (!granted) {
                notifLauncher.launch(Manifest.permission.POST_NOTIFICATIONS)
                return
            }
        }
        onToggleMonitor()
    }

    LazyColumn(
        modifier = Modifier.fillMaxSize(),
        contentPadding = PaddingValues(16.dp),
        verticalArrangement = Arrangement.spacedBy(12.dp)
    ) {
        item {
            PanelCard(modifier = Modifier.fillMaxWidth()) {
                Column(verticalArrangement = Arrangement.spacedBy(10.dp)) {
                    Row(
                        modifier = Modifier.fillMaxWidth(),
                        horizontalArrangement = Arrangement.SpaceBetween,
                        verticalAlignment = Alignment.CenterVertically
                    ) {
                        Text(
                            if (en) "Background IP Monitor" else "Giám sát IP chạy nền",
                            style = MaterialTheme.typography.titleSmall,
                            color = AppColors.TextBright
                        )
                        StatusPill(
                            if (state.isMonitoring) (if (en) "ACTIVE" else "ĐANG CHẠY") else (if (en) "IDLE" else "DỪNG"),
                            if (state.isMonitoring) AppColors.Good else AppColors.Dim
                        )
                    }
                    OutlinedTextField(
                        value = state.monitorTarget,
                        onValueChange = onTargetChange,
                        label = { Text(if (en) "Target IP / Domain" else "IP / Tên miền cần giám sát") },
                        singleLine = true,
                        modifier = Modifier.fillMaxWidth().testTag("monitor_target_input"),
                        textStyle = MaterialTheme.typography.bodyMedium.copy(fontFamily = JetBrainsMonoFamily)
                    )
                    Row(horizontalArrangement = Arrangement.spacedBy(8.dp)) {
                        listOf(1, 2, 5, 10).forEach { sec ->
                            FilterChip(
                                selected = state.monitorIntervalSec == sec,
                                onClick = { onIntervalChange(sec) },
                                label = { Text("${sec}s") }
                            )
                        }
                    }
                    Row(horizontalArrangement = Arrangement.spacedBy(8.dp)) {
                        listOf("1.1.1.1", "8.8.8.8", state.gatewayIp.ifBlank { "192.168.1.1" }).distinct().forEach { preset ->
                            FilterChip(
                                selected = state.monitorTarget == preset,
                                onClick = { onTargetChange(preset) },
                                label = { Text(preset, fontFamily = JetBrainsMonoFamily) }
                            )
                        }
                    }
                    Button(
                        onClick = { handleToggle() },
                        colors = ButtonDefaults.buttonColors(
                            containerColor = if (state.isMonitoring) AppColors.Bad else AppColors.Blue,
                            contentColor = AppColors.TextBright
                        ),
                        modifier = Modifier.fillMaxWidth().height(48.dp).testTag("monitor_toggle_button")
                    ) {
                        Icon(if (state.isMonitoring) Icons.Outlined.Stop else Icons.Outlined.PlayArrow, contentDescription = null)
                        Spacer(Modifier.width(8.dp))
                        Text(
                            if (state.isMonitoring) {
                                if (en) "Stop Monitor" else "Dừng giám sát"
                            } else {
                                if (en) "Start Monitor" else "Bắt đầu giám sát"
                            }
                        )
                    }
                    Text(
                        if (en) "Runs as a foreground service with ongoing notification & Stop action."
                        else "Chạy nền bằng Foreground Service kèm thông báo trạng thái và nút Dừng.",
                        style = MaterialTheme.typography.labelSmall,
                        color = AppColors.Dim
                    )
                }
            }
        }

        item {
            Row(modifier = Modifier.fillMaxWidth(), horizontalArrangement = Arrangement.spacedBy(10.dp)) {
                KpiCard(
                    title = if (en) "Last RTT" else "RTT hiện tại",
                    value = when {
                        rep == null -> "--"
                        rep.isAlive -> String.format("%.1f", rep.lastRttMs)
                        else -> "LOST"
                    },
                    unit = if (rep?.isAlive == true) "ms" else "",
                    subtitle = if (rep == null) "" else "${rep.receivedPackets}/${rep.sentPackets} OK",
                    tint = if (rep?.isAlive == true) AppColors.Good else AppColors.Bad,
                    modifier = Modifier.weight(1f)
                )
                KpiCard(
                    title = if (en) "Packet Loss" else "Tỷ lệ rớt gói",
                    value = rep?.let { String.format("%.1f", it.packetLossPercent) } ?: "--",
                    unit = "%",
                    subtitle = if (en) "Downtime: ${rep?.totalDowntimeSeconds ?: 0}s" else "Gián đoạn: ${rep?.totalDowntimeSeconds ?: 0}s",
                    tint = when {
                        rep == null -> AppColors.Muted
                        rep.packetLossPercent <= 0.1 -> AppColors.Good
                        rep.packetLossPercent < 10 -> AppColors.Amber
                        else -> AppColors.Bad
                    },
                    modifier = Modifier.weight(1f)
                )
            }
        }

        item {
            PanelCard(modifier = Modifier.fillMaxWidth()) {
                Column {
                    Text(
                        if (en) "RTT History (${state.monitorTarget})" else "Biểu đồ RTT (${state.monitorTarget})",
                        style = MaterialTheme.typography.titleMedium,
                        color = AppColors.TextBright
                    )
                    Spacer(Modifier.height(10.dp))
                    PingSparklineChart(
                        primarySeries = rep?.rttHistory ?: emptyList(),
                        primaryLabel = "RTT",
                        primaryColor = if (rep?.isAlive != false) AppColors.Accent else AppColors.Bad
                    )
                }
            }
        }
        item { Spacer(Modifier.height(16.dp)) }
    }
}
