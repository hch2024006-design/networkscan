package com.hachihi.networkscanner.ui.screens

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
import androidx.compose.foundation.lazy.items
import androidx.compose.material.icons.Icons
import androidx.compose.material.icons.outlined.CompareArrows
import androidx.compose.material.icons.outlined.DeleteOutline
import androidx.compose.material.icons.outlined.Description
import androidx.compose.material.icons.outlined.TableChart
import androidx.compose.material3.Button
import androidx.compose.material3.ButtonDefaults
import androidx.compose.material3.Icon
import androidx.compose.material3.IconButton
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.OutlinedButton
import androidx.compose.material3.RadioButton
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.platform.testTag
import androidx.compose.ui.unit.dp
import com.hachihi.networkscanner.model.ChangeKind
import com.hachihi.networkscanner.ui.components.EmptyStatePanel
import com.hachihi.networkscanner.ui.components.KpiCard
import com.hachihi.networkscanner.ui.components.PanelCard
import com.hachihi.networkscanner.ui.components.SectionHeader
import com.hachihi.networkscanner.ui.components.StatusPill
import com.hachihi.networkscanner.ui.theme.AppColors
import com.hachihi.networkscanner.ui.theme.JetBrainsMonoFamily
import com.hachihi.networkscanner.ui.viewmodel.MainUiState

@Composable
fun CompareScansScreen(
    state: MainUiState,
    onSelectPair: (String, String) -> Unit,
    onRunCompare: () -> Unit,
    onDeleteSnapshot: (String) -> Unit,
    onExportCsv: () -> Unit,
    onExportHtml: () -> Unit
) {
    val en = state.isEn
    LazyColumn(
        modifier = Modifier.fillMaxSize(),
        contentPadding = PaddingValues(16.dp),
        verticalArrangement = Arrangement.spacedBy(10.dp)
    ) {
        if (state.history.size < 2) {
            item {
                EmptyStatePanel(
                    icon = Icons.Outlined.CompareArrows,
                    title = if (en) "Need at least 2 scans" else "Cần ít nhất 2 lần quét",
                    message = if (en) "You currently have ${state.history.size} saved snapshot(s). Run another LAN scan to compare changes over time."
                    else "Hiện có ${state.history.size} bản lưu. Hãy quét mạng LAN thêm lần nữa để so sánh thiết bị mới, mất hoặc đổi IP/cổng."
                )
            }
        } else {
            item {
                PanelCard(modifier = Modifier.fillMaxWidth()) {
                    Column(verticalArrangement = Arrangement.spacedBy(8.dp)) {
                        Text(
                            if (en) "Select 2 snapshots to compare" else "Chọn 2 lần quét để so sánh",
                            style = MaterialTheme.typography.titleMedium,
                            color = AppColors.TextBright
                        )
                        state.history.reversed().take(6).forEach { snap ->
                            val isOld = snap.id == state.compareOldId
                            val isNew = snap.id == state.compareNewId
                            Row(
                                modifier = Modifier.fillMaxWidth(),
                                verticalAlignment = Alignment.CenterVertically
                            ) {
                                RadioButton(
                                    selected = isOld,
                                    onClick = { onSelectPair(snap.id, state.compareNewId) }
                                )
                                RadioButton(
                                    selected = isNew,
                                    onClick = { onSelectPair(state.compareOldId, snap.id) }
                                )
                                Column(modifier = Modifier.weight(1f)) {
                                    Text(
                                        "${snap.timestamp} · ${snap.deviceCount} dev",
                                        style = MaterialTheme.typography.bodySmall.copy(fontFamily = JetBrainsMonoFamily),
                                        color = AppColors.TextBright
                                    )
                                    Text(
                                        "${snap.subnet} (${snap.mode})",
                                        style = MaterialTheme.typography.labelSmall,
                                        color = AppColors.Muted
                                    )
                                }
                                IconButton(onClick = { onDeleteSnapshot(snap.id) }) {
                                    Icon(Icons.Outlined.DeleteOutline, contentDescription = "Delete", tint = AppColors.Dim)
                                }
                            }
                        }
                        Text(
                            if (en) "Left radio = Older scan · Right radio = Newer scan" else "Cột trái = Lần quét cũ · Cột phải = Lần quét mới",
                            style = MaterialTheme.typography.labelSmall,
                            color = AppColors.Dim
                        )
                        Button(
                            onClick = onRunCompare,
                            colors = ButtonDefaults.buttonColors(containerColor = AppColors.Blue, contentColor = AppColors.TextBright),
                            modifier = Modifier.fillMaxWidth().height(48.dp)
                        ) {
                            Icon(Icons.Outlined.CompareArrows, contentDescription = null)
                            Spacer(Modifier.width(8.dp))
                            Text(if (en) "Compare Snapshots" else "So sánh ngay")
                        }
                    }
                }
            }

            state.comparison?.let { cmp ->
                item {
                    Row(modifier = Modifier.fillMaxWidth(), horizontalArrangement = Arrangement.spacedBy(8.dp)) {
                        KpiCard(if (en) "New" else "Mới", "${cmp.newCount}", "", "", AppColors.Good, Modifier.weight(1f))
                        KpiCard(if (en) "Missing" else "Mất", "${cmp.missingCount}", "", "", AppColors.Amber, Modifier.weight(1f))
                        KpiCard(if (en) "Changed" else "Đổi", "${cmp.changedCount}", "", "", AppColors.Accent, Modifier.weight(1f))
                    }
                }
                item {
                    PanelCard(modifier = Modifier.fillMaxWidth()) {
                        Column(verticalArrangement = Arrangement.spacedBy(4.dp)) {
                            Text(cmp.conclusion, style = MaterialTheme.typography.bodyMedium, color = AppColors.TextBright)
                            cmp.warnings.forEach { w ->
                                Text("⚠ $w", style = MaterialTheme.typography.bodySmall, color = AppColors.Amber)
                            }
                        }
                    }
                }
                item {
                    Row(modifier = Modifier.fillMaxWidth(), horizontalArrangement = Arrangement.spacedBy(8.dp)) {
                        OutlinedButton(
                            onClick = onExportCsv,
                            modifier = Modifier.weight(1f).height(48.dp).testTag("compare_export_csv_button")
                        ) {
                            Icon(Icons.Outlined.TableChart, contentDescription = null)
                            Spacer(Modifier.width(6.dp))
                            Text(if (en) "Export CSV" else "Xuất CSV")
                        }
                        OutlinedButton(
                            onClick = onExportHtml,
                            modifier = Modifier.weight(1f).height(48.dp).testTag("compare_export_html_button")
                        ) {
                            Icon(Icons.Outlined.Description, contentDescription = null)
                            Spacer(Modifier.width(6.dp))
                            Text(if (en) "Export HTML" else "Xuất HTML")
                        }
                    }
                }
                item {
                    SectionHeader(title = if (en) "Comparison Details" else "Chi tiết so sánh")
                }
                items(cmp.items.filter { it.kind != ChangeKind.UNCHANGED }) { item ->
                    val (label, color) = when (item.kind) {
                        ChangeKind.NEW -> (if (en) "NEW" else "MỚI") to AppColors.Good
                        ChangeKind.MISSING -> (if (en) "MISSING" else "KHÔNG THẤY") to AppColors.Amber
                        ChangeKind.CHANGED -> (if (en) "CHANGED" else "THAY ĐỔI") to AppColors.Accent
                        ChangeKind.UNMATCHED -> (if (en) "UNMATCHED" else "CHƯA RÕ") to AppColors.Purple
                        else -> "OK" to AppColors.Dim
                    }
                    PanelCard(modifier = Modifier.fillMaxWidth(), borderColor = color.copy(alpha = 0.45f)) {
                        Column(verticalArrangement = Arrangement.spacedBy(4.dp)) {
                            Row(
                                modifier = Modifier.fillMaxWidth(),
                                horizontalArrangement = Arrangement.SpaceBetween,
                                verticalAlignment = Alignment.CenterVertically
                            ) {
                                Text(
                                    item.any.ipAddress,
                                    style = MaterialTheme.typography.titleSmall.copy(fontFamily = JetBrainsMonoFamily),
                                    color = AppColors.TextBright
                                )
                                StatusPill(label, color)
                            }
                            Text(item.summary, style = MaterialTheme.typography.bodySmall, color = AppColors.Muted)
                            item.changes.forEach { ch ->
                                Text(
                                    "• ${ch.label}: ${ch.oldValue} → ${ch.newValue}",
                                    style = MaterialTheme.typography.labelSmall.copy(fontFamily = JetBrainsMonoFamily),
                                    color = AppColors.Text
                                )
                            }
                        }
                    }
                }
            }
        }
        item { Spacer(Modifier.height(16.dp)) }
    }
}
