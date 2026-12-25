package com.hachihi.networkscanner.ui.screens

import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.PaddingValues
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.Spacer
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.height
import androidx.compose.foundation.layout.width
import androidx.compose.foundation.lazy.LazyColumn
import androidx.compose.foundation.lazy.items
import androidx.compose.material.icons.Icons
import androidx.compose.material.icons.outlined.PlayArrow
import androidx.compose.material.icons.outlined.Stop
import androidx.compose.material3.Button
import androidx.compose.material3.ButtonDefaults
import androidx.compose.material3.Icon
import androidx.compose.material3.LinearProgressIndicator
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.platform.testTag
import androidx.compose.ui.unit.dp
import com.hachihi.networkscanner.ui.components.KpiCard
import com.hachihi.networkscanner.ui.components.PanelCard
import com.hachihi.networkscanner.ui.components.SectionHeader
import com.hachihi.networkscanner.ui.components.SpeedGauge
import com.hachihi.networkscanner.ui.components.StatusPill
import com.hachihi.networkscanner.ui.theme.AppColors
import com.hachihi.networkscanner.ui.theme.JetBrainsMonoFamily
import com.hachihi.networkscanner.ui.viewmodel.MainUiState

@Composable
fun SpeedTestScreen(
    state: MainUiState,
    onToggleTest: () -> Unit
) {
    val en = state.isEn
    val prog = state.speedProgress
    val latest = state.latestSpeed

    val phaseColor = when (prog.phase) {
        "upload" -> AppColors.Purple
        "ping" -> AppColors.Amber
        "done" -> AppColors.Good
        else -> AppColors.Accent
    }
    val phaseText = when (prog.phase) {
        "ping" -> if (en) "Measuring Ping..." else "Đang đo Ping..."
        "download" -> if (en) "Download..." else "Đang tải xuống..."
        "upload" -> if (en) "Upload..." else "Đang tải lên..."
        "done" -> if (en) "Complete" else "Hoàn tất"
        else -> if (en) "Ready" else "Sẵn sàng"
    }

    val shownMbps = when {
        state.isRunningSpeed -> prog.currentMbps
        latest != null -> latest.downMbps
        else -> 0.0
    }

    LazyColumn(
        modifier = Modifier.fillMaxSize(),
        contentPadding = PaddingValues(16.dp),
        verticalArrangement = Arrangement.spacedBy(12.dp)
    ) {
        item {
            PanelCard(modifier = Modifier.fillMaxWidth()) {
                Column(
                    modifier = Modifier.fillMaxWidth(),
                    horizontalAlignment = Alignment.CenterHorizontally,
                    verticalArrangement = Arrangement.spacedBy(10.dp)
                ) {
                    Text(
                        "Cloudflare Edge · Multi-Stream",
                        style = MaterialTheme.typography.labelSmall,
                        color = AppColors.Muted
                    )
                    Box(contentAlignment = Alignment.Center) {
                        SpeedGauge(
                            mbps = shownMbps,
                            phaseLabel = phaseText,
                            accentColor = phaseColor
                        )
                    }
                    if (state.isRunningSpeed) {
                        LinearProgressIndicator(
                            progress = { prog.fraction.coerceIn(0f, 1f) },
                            color = phaseColor,
                            trackColor = AppColors.Border,
                            modifier = Modifier.fillMaxWidth()
                        )
                    }
                    Button(
                        onClick = onToggleTest,
                        colors = ButtonDefaults.buttonColors(
                            containerColor = if (state.isRunningSpeed) AppColors.Bad else AppColors.Blue,
                            contentColor = AppColors.TextBright
                        ),
                        modifier = Modifier.fillMaxWidth().height(48.dp).testTag("speed_start_button")
                    ) {
                        Icon(if (state.isRunningSpeed) Icons.Outlined.Stop else Icons.Outlined.PlayArrow, contentDescription = null)
                        Spacer(Modifier.width(8.dp))
                        Text(
                            if (state.isRunningSpeed) {
                                if (en) "Stop Test" else "Dừng đo"
                            } else {
                                if (en) "Start Speed Test" else "Bắt đầu đo tốc độ"
                            }
                        )
                    }
                    state.speedError?.let {
                        Text(it, style = MaterialTheme.typography.bodySmall, color = AppColors.Bad)
                    }
                }
            }
        }

        item {
            Row(modifier = Modifier.fillMaxWidth(), horizontalArrangement = Arrangement.spacedBy(10.dp)) {
                val pingVal = if (state.isRunningSpeed) prog.pingMs else (latest?.pingMs ?: 0.0)
                val jitterVal = if (state.isRunningSpeed) prog.jitterMs else (latest?.jitterMs ?: 0.0)
                KpiCard(
                    title = "Ping",
                    value = if (pingVal > 0) String.format("%.1f", pingVal) else "--",
                    unit = "ms",
                    subtitle = "Jitter: ${if (jitterVal > 0) String.format("%.1f ms", jitterVal) else "--"}",
                    tint = AppColors.Amber,
                    modifier = Modifier.weight(1f)
                )
                val grade = if (state.isRunningSpeed) prog.grade else (latest?.grade ?: "--")
                val bloat = if (state.isRunningSpeed) prog.bloatMs else (latest?.bloatMs ?: -1.0)
                KpiCard(
                    title = "Bufferbloat",
                    value = grade,
                    unit = "",
                    subtitle = if (bloat >= 0) "+${bloat.toInt()} ms loaded" else "",
                    tint = AppColors.forGrade(grade),
                    modifier = Modifier.weight(1f)
                )
            }
        }

        item {
            Row(modifier = Modifier.fillMaxWidth(), horizontalArrangement = Arrangement.spacedBy(10.dp)) {
                val downVal = if (state.isRunningSpeed && prog.downMbps > 0) prog.downMbps else (latest?.downMbps ?: 0.0)
                val upVal = if (state.isRunningSpeed) prog.upMbps else (latest?.upMbps ?: 0.0)
                KpiCard(
                    title = "Download",
                    value = if (downVal > 0) String.format("%.1f", downVal) else "--",
                    unit = "Mbps",
                    subtitle = "",
                    tint = AppColors.Accent,
                    modifier = Modifier.weight(1f)
                )
                KpiCard(
                    title = "Upload",
                    value = if (upVal > 0) String.format("%.1f", upVal) else "--",
                    unit = "Mbps",
                    subtitle = "",
                    tint = AppColors.Purple,
                    modifier = Modifier.weight(1f)
                )
            }
        }

        if (state.speedHistory.isNotEmpty()) {
            item {
                SectionHeader(title = if (en) "History (${state.speedHistory.size})" else "Lịch sử đo (${state.speedHistory.size})")
            }
            items(state.speedHistory.reversed()) { item ->
                PanelCard(modifier = Modifier.fillMaxWidth()) {
                    Row(
                        modifier = Modifier.fillMaxWidth(),
                        horizontalArrangement = Arrangement.SpaceBetween,
                        verticalAlignment = Alignment.CenterVertically
                    ) {
                        Column {
                            Text(
                                "↓ %.1f  ↑ %.1f Mbps".format(item.downMbps, item.upMbps),
                                style = MaterialTheme.typography.titleSmall.copy(fontFamily = JetBrainsMonoFamily),
                                color = AppColors.TextBright
                            )
                            Text(
                                "${item.timeLabel} · Ping %.0f ms".format(item.pingMs),
                                style = MaterialTheme.typography.labelSmall,
                                color = AppColors.Muted
                            )
                        }
                        StatusPill(item.grade, AppColors.forGrade(item.grade))
                    }
                }
            }
        }
        item { Spacer(Modifier.height(16.dp)) }
    }
}
