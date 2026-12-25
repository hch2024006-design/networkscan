package com.hachihi.networkscanner.ui.screens

import androidx.compose.foundation.clickable
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.ExperimentalLayoutApi
import androidx.compose.foundation.layout.FlowRow
import androidx.compose.foundation.layout.PaddingValues
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.Spacer
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.height
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.width
import androidx.compose.foundation.lazy.LazyColumn
import androidx.compose.foundation.lazy.items
import androidx.compose.material.icons.Icons
import androidx.compose.material.icons.outlined.Description
import androidx.compose.material.icons.outlined.Radar
import androidx.compose.material.icons.outlined.Settings
import androidx.compose.material.icons.outlined.Speed
import androidx.compose.material.icons.outlined.Wifi
import androidx.compose.material3.Button
import androidx.compose.material3.ButtonDefaults
import androidx.compose.material3.Icon
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.OutlinedButton
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.platform.testTag
import androidx.compose.ui.unit.dp
import com.hachihi.networkscanner.core.RiskAnalyzer
import com.hachihi.networkscanner.ui.components.HealthStatusBanner
import com.hachihi.networkscanner.ui.components.KpiCard
import com.hachihi.networkscanner.ui.components.PanelCard
import com.hachihi.networkscanner.ui.components.PingSparklineChart
import com.hachihi.networkscanner.ui.components.SectionHeader
import com.hachihi.networkscanner.ui.components.StatusPill
import com.hachihi.networkscanner.ui.theme.AppColors
import com.hachihi.networkscanner.ui.theme.JetBrainsMonoFamily
import com.hachihi.networkscanner.ui.viewmodel.MainUiState

@OptIn(ExperimentalLayoutApi::class)
@Composable
fun OverviewScreen(
    state: MainUiState,
    onNavigate: (String) -> Unit,
    onQuickScanLan: () -> Unit,
    onExportReport: () -> Unit
) {
    val en = state.isEn
    val crit = RiskAnalyzer.critical(state.risks)
    val warn = RiskAnalyzer.warning(state.risks)
    val sp = state.latestSpeed

    // Banner state mirroring OverviewPanel.UpdateBanner
    val recentInet = state.internetHistory.takeLast(3)
    val recentGw = state.gatewayHistory.takeLast(3)
    val badReasons = mutableListOf<String>()
    val warnReasons = mutableListOf<String>()

    if (state.gatewayIp.isNotBlank() && recentGw.size >= 3 && recentGw.all { it < 0 }) {
        badReasons.add(if (en) "Gateway unreachable" else "Không ping được router")
    } else if (recentInet.size >= 3 && recentInet.all { it < 0 }) {
        badReasons.add(if (en) "Internet offline" else "Mất kết nối Internet")
    } else {
        val sample = state.internetHistory.takeLast(20)
        if (sample.size >= 6) {
            val loss = sample.count { it < 0 } * 100.0 / sample.size
            if (loss >= 10) warnReasons.add(if (en) "Packet loss ${loss.toInt()}%" else "Rớt gói ${loss.toInt()}%")
            val good = sample.filter { it >= 0 }
            if (good.isNotEmpty() && good.average() > 150) {
                warnReasons.add(if (en) "High ping (${good.average().toInt()} ms)" else "Ping cao (${good.average().toInt()} ms)")
            }
        }
    }
    if (state.wifiInfo.connected && state.wifiInfo.rssi in -119..-76) {
        warnReasons.add(if (en) "Weak WiFi (${state.wifiInfo.rssi} dBm)" else "WiFi yếu (${state.wifiInfo.rssi} dBm)")
    }
    if (sp != null && (sp.grade == "D" || sp.grade == "F")) {
        warnReasons.add(if (en) "Bufferbloat grade ${sp.grade}" else "Mạng nghẽn khi tải (${sp.grade})")
    }
    if (crit > 0) {
        warnReasons.add(if (en) "$crit critical LAN risk(s)" else "$crit rủi ro bảo mật nghiêm trọng")
    }

    val bannerTint = when {
        badReasons.isNotEmpty() -> AppColors.Bad
        warnReasons.isNotEmpty() -> AppColors.Amber
        else -> AppColors.Good
    }
    val bannerTitle = when {
        badReasons.isNotEmpty() -> if (en) "Network Incident" else "Có sự cố mạng"
        warnReasons.isNotEmpty() -> if (en) "Attention Needed" else "Cần chú ý"
        else -> if (en) "Network Healthy" else "Mạng đang ổn định"
    }
    val bannerDetail = when {
        badReasons.isNotEmpty() -> (badReasons + warnReasons).joinToString("  ·  ")
        warnReasons.isNotEmpty() -> warnReasons.joinToString("  ·  ")
        state.internetHistory.size < 2 -> if (en) "Collecting live latency telemetry..." else "Đang thu thập dữ liệu độ trễ..."
        else -> if (en) "Internet and gateway are responding normally." else "Internet và router phản hồi tốt, không có cảnh báo."
    }

    LazyColumn(
        modifier = Modifier.fillMaxSize(),
        contentPadding = PaddingValues(16.dp),
        verticalArrangement = Arrangement.spacedBy(12.dp)
    ) {
        item {
            HealthStatusBanner(
                title = bannerTitle,
                detail = bannerDetail,
                tint = bannerTint
            )
        }

        // Quick network info strip
        item {
            PanelCard(modifier = Modifier.fillMaxWidth()) {
                Row(
                    modifier = Modifier.fillMaxWidth(),
                    horizontalArrangement = Arrangement.SpaceBetween,
                    verticalAlignment = Alignment.CenterVertically
                ) {
                    Column(modifier = Modifier.weight(1f)) {
                        Text(if (en) "LOCAL / GATEWAY" else "IP CỤC BỘ / ROUTER", style = MaterialTheme.typography.labelSmall, color = AppColors.Muted)
                        Text(
                            "${state.localIp.ifBlank { "--" }}  →  ${state.gatewayIp.ifBlank { "--" }}",
                            style = MaterialTheme.typography.bodySmall.copy(fontFamily = JetBrainsMonoFamily),
                            color = AppColors.TextBright
                        )
                    }
                    Column(
                        horizontalAlignment = Alignment.End,
                        modifier = Modifier
                            .testTag("overview_wan_ip_button")
                            .padding(start = 12.dp)
                            .then(
                                Modifier
                                    .height(48.dp)
                                    .clickable { onNavigate("wan") }
                            ),
                        verticalArrangement = Arrangement.Center
                    ) {
                        Text(
                            if (en) "WAN IP ↗" else "IP WAN ↗",
                            style = MaterialTheme.typography.labelSmall,
                            color = AppColors.Muted
                        )
                        Text(
                            state.publicWanIp.ifBlank { "..." },
                            style = MaterialTheme.typography.bodySmall.copy(fontFamily = JetBrainsMonoFamily),
                            color = AppColors.Accent
                        )
                    }
                }
            }
        }

        // 6 KPI Cards (2x3 grid for clean mobile readability)
        item {
            Row(modifier = Modifier.fillMaxWidth(), horizontalArrangement = Arrangement.spacedBy(10.dp)) {
                KpiCard(
                    title = if (en) "LAN Devices" else "Thiết bị LAN",
                    value = if (state.devices.isEmpty()) "--" else "${state.devices.size}",
                    unit = if (en) "hosts" else "thiết bị",
                    subtitle = if (state.devices.isEmpty()) {
                        if (en) "Tap to scan LAN" else "Bấm để quét LAN"
                    } else {
                        "${state.devices.count { it.isOnline }} online"
                    },
                    tint = AppColors.Accent,
                    modifier = Modifier.weight(1f),
                    onClick = { onNavigate("devices") }
                )
                KpiCard(
                    title = if (en) "Security Score" else "Điểm bảo mật",
                    value = if (state.devices.isEmpty()) "--" else "${state.securityScore}",
                    unit = "/ 100",
                    subtitle = if (state.devices.isEmpty()) {
                        if (en) "Scan LAN first" else "Cần quét LAN"
                    } else {
                        if (en) "$crit crit · $warn warn" else "$crit nghiêm trọng · $warn cảnh báo"
                    },
                    tint = when {
                        state.devices.isEmpty() -> AppColors.Muted
                        state.securityScore >= 80 -> AppColors.Good
                        state.securityScore >= 60 -> AppColors.Amber
                        else -> AppColors.Bad
                    },
                    modifier = Modifier.weight(1f),
                    onClick = { onNavigate("security") }
                )
            }
        }

        item {
            Row(modifier = Modifier.fillMaxWidth(), horizontalArrangement = Arrangement.spacedBy(10.dp)) {
                val rssi = state.wifiInfo.rssi
                KpiCard(
                    title = if (en) "WiFi Signal" else "Tín hiệu WiFi",
                    value = if (rssi < 0) "$rssi" else "--",
                    unit = "dBm",
                    subtitle = if (state.wifiInfo.connected) {
                        state.wifiInfo.ssid + (if (state.wifiInfo.channel > 0) " · Ch ${state.wifiInfo.channel}" else "")
                    } else {
                        if (en) "Not on Wi-Fi" else "Không dùng WiFi"
                    },
                    tint = AppColors.forRssi(rssi),
                    modifier = Modifier.weight(1f),
                    onClick = { onNavigate("wifi") }
                )
                KpiCard(
                    title = "Ping Internet",
                    value = if (state.internetMs >= 0) "${state.internetMs.toInt()}" else if (state.internetHistory.isEmpty()) "--" else "X",
                    unit = if (state.internetMs >= 0) "ms" else "",
                    subtitle = if (state.gatewayMs >= 0) "Router ${state.gatewayMs.toInt()} ms" else (if (en) "Gateway n/a" else "Router chưa phản hồi"),
                    tint = when {
                        state.internetMs < 0 -> AppColors.Bad
                        state.internetMs < 60 -> AppColors.Good
                        state.internetMs < 150 -> AppColors.Amber
                        else -> AppColors.Bad
                    },
                    modifier = Modifier.weight(1f),
                    onClick = { onNavigate("monitor") }
                )
            }
        }

        item {
            Row(modifier = Modifier.fillMaxWidth(), horizontalArrangement = Arrangement.spacedBy(10.dp)) {
                KpiCard(
                    title = if (en) "Latest Speed" else "Tốc độ gần nhất",
                    value = sp?.let { String.format("%.0f", it.downMbps) } ?: "--",
                    unit = "Mbps ↓",
                    subtitle = sp?.let { "↑ %.0f Mbps".format(it.upMbps) } ?: (if (en) "Not tested yet" else "Chưa đo tốc độ"),
                    tint = AppColors.Accent,
                    modifier = Modifier.weight(1f),
                    onClick = { onNavigate("speed") }
                )
                KpiCard(
                    title = "Bufferbloat",
                    value = sp?.takeIf { it.bloatMs >= 0 }?.grade ?: "--",
                    unit = "",
                    subtitle = sp?.takeIf { it.bloatMs >= 0 }?.let {
                        if (en) "+${it.bloatMs.toInt()} ms under load" else "+${it.bloatMs.toInt()} ms khi tải"
                    } ?: "",
                    tint = sp?.let { AppColors.forGrade(it.grade) } ?: AppColors.Muted,
                    modifier = Modifier.weight(1f),
                    onClick = { onNavigate("speed") }
                )
            }
        }

        // Live Latency Sparkline Card
        item {
            PanelCard(modifier = Modifier.fillMaxWidth()) {
                Column(modifier = Modifier.fillMaxWidth()) {
                    Text(
                        text = if (en) "Real-Time Latency" else "Độ trễ mạng theo thời gian thực",
                        style = MaterialTheme.typography.titleMedium,
                        color = AppColors.TextBright
                    )
                    Spacer(Modifier.height(10.dp))
                    PingSparklineChart(
                        primarySeries = state.internetHistory,
                        secondarySeries = state.gatewayHistory,
                        primaryLabel = "Internet",
                        secondaryLabel = "Router"
                    )
                }
            }
        }

        // Quick Actions Row
        item {
            FlowRow(
                modifier = Modifier.fillMaxWidth(),
                horizontalArrangement = Arrangement.spacedBy(8.dp),
                verticalArrangement = Arrangement.spacedBy(8.dp)
            ) {
                Button(
                    onClick = onQuickScanLan,
                    colors = ButtonDefaults.buttonColors(containerColor = AppColors.Blue, contentColor = AppColors.TextBright),
                    modifier = Modifier
                        .height(48.dp)
                        .testTag("overview_scan_lan_button")
                ) {
                    Icon(Icons.Outlined.Radar, contentDescription = null)
                    Spacer(Modifier.width(6.dp))
                    Text(if (en) "Scan LAN" else "Quét mạng LAN")
                }
                OutlinedButton(
                    onClick = { onNavigate("speed") },
                    modifier = Modifier
                        .height(48.dp)
                        .testTag("overview_speed_button")
                ) {
                    Icon(Icons.Outlined.Speed, contentDescription = null)
                    Spacer(Modifier.width(6.dp))
                    Text(if (en) "Speed Test" else "Đo tốc độ")
                }
                OutlinedButton(
                    onClick = { onNavigate("wifi") },
                    modifier = Modifier.height(48.dp)
                ) {
                    Icon(Icons.Outlined.Wifi, contentDescription = null)
                    Spacer(Modifier.width(6.dp))
                    Text("WiFi")
                }
                OutlinedButton(
                    onClick = onExportReport,
                    modifier = Modifier.height(48.dp)
                ) {
                    Icon(Icons.Outlined.Description, contentDescription = null)
                    Spacer(Modifier.width(6.dp))
                    Text(if (en) "Report" else "Báo cáo")
                }
                OutlinedButton(
                    onClick = { onNavigate("settings") },
                    modifier = Modifier.height(48.dp)
                ) {
                    Icon(Icons.Outlined.Settings, contentDescription = null)
                    Spacer(Modifier.width(6.dp))
                    Text(if (en) "Settings" else "Cài đặt")
                }
            }
        }

        // Recent Alerts
        item {
            SectionHeader(title = if (en) "Recent Alerts" else "Cảnh báo gần đây")
        }

        if (state.alerts.isEmpty()) {
            item {
                PanelCard(modifier = Modifier.fillMaxWidth()) {
                    Text(
                        text = if (en) "No alerts yet. Everything looks normal." else "Chưa có cảnh báo nào. Mọi thứ đang bình thường.",
                        style = MaterialTheme.typography.bodySmall,
                        color = AppColors.Muted
                    )
                }
            }
        } else {
            items(state.alerts.take(10), key = { it.id }) { alert ->
                val color = AppColors.forAlert(alert.level)
                PanelCard(modifier = Modifier.fillMaxWidth(), borderColor = color.copy(alpha = 0.4f)) {
                    Row(
                        modifier = Modifier.fillMaxWidth(),
                        horizontalArrangement = Arrangement.SpaceBetween,
                        verticalAlignment = Alignment.Top
                    ) {
                        Column(modifier = Modifier.weight(1f)) {
                            Text(alert.title, style = MaterialTheme.typography.titleSmall, color = AppColors.TextBright)
                            Spacer(Modifier.height(2.dp))
                            Text(alert.message, style = MaterialTheme.typography.bodySmall, color = AppColors.Muted)
                        }
                        Spacer(Modifier.width(8.dp))
                        StatusPill(alert.time, color)
                    }
                }
            }
        }

        item { Spacer(Modifier.height(16.dp)) }
    }
}
