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
import androidx.compose.material.icons.outlined.CheckCircle
import androidx.compose.material.icons.outlined.DeleteOutline
import androidx.compose.material.icons.outlined.Shield
import androidx.compose.material.icons.outlined.VerifiedUser
import androidx.compose.material3.Button
import androidx.compose.material3.ButtonDefaults
import androidx.compose.material3.Icon
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.OutlinedButton
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.unit.dp
import com.hachihi.networkscanner.core.DeviceBaseline
import com.hachihi.networkscanner.core.RiskAnalyzer
import com.hachihi.networkscanner.ui.components.EmptyStatePanel
import com.hachihi.networkscanner.ui.components.KpiCard
import com.hachihi.networkscanner.ui.components.PanelCard
import com.hachihi.networkscanner.ui.components.SectionHeader
import com.hachihi.networkscanner.ui.components.SecurityScoreGauge
import com.hachihi.networkscanner.ui.components.StatusPill
import com.hachihi.networkscanner.ui.theme.AppColors
import com.hachihi.networkscanner.ui.theme.JetBrainsMonoFamily
import com.hachihi.networkscanner.ui.viewmodel.MainUiState

@Composable
fun SecurityAuditScreen(
    state: MainUiState,
    onApproveAllBaseline: () -> Unit,
    onClearBaseline: () -> Unit,
    onApproveDevice: (com.hachihi.networkscanner.model.DeviceInfo) -> Unit
) {
    val en = state.isEn
    val crit = RiskAnalyzer.critical(state.risks)
    val warn = RiskAnalyzer.warning(state.risks)
    val low = RiskAnalyzer.low(state.risks)
    val netBaseCount = DeviceBaseline.forNetwork(state.baseline, state.currentNetKey).size

    LazyColumn(
        modifier = Modifier.fillMaxSize(),
        contentPadding = PaddingValues(16.dp),
        verticalArrangement = Arrangement.spacedBy(10.dp)
    ) {
        item {
            SecurityScoreGauge(
                score = state.securityScore,
                riskCount = state.risks.size,
                isEnglish = en
            )
        }

        item {
            Row(modifier = Modifier.fillMaxWidth(), horizontalArrangement = Arrangement.spacedBy(8.dp)) {
                KpiCard(
                    title = if (en) "Critical" else "Nghiêm trọng",
                    value = "$crit",
                    unit = "",
                    subtitle = "Telnet",
                    tint = AppColors.Bad,
                    modifier = Modifier.weight(1f)
                )
                KpiCard(
                    title = if (en) "Warning" else "Cảnh báo",
                    value = "$warn",
                    unit = "",
                    subtitle = "SMB/RDP/FTP",
                    tint = AppColors.Amber,
                    modifier = Modifier.weight(1f)
                )
                KpiCard(
                    title = if (en) "Low" else "Thấp",
                    value = "$low",
                    unit = "",
                    subtitle = "HTTP",
                    tint = AppColors.Accent,
                    modifier = Modifier.weight(1f)
                )
            }
        }

        // Baseline / Rogue Device Detection Card
        item {
            PanelCard(modifier = Modifier.fillMaxWidth()) {
                Column(verticalArrangement = Arrangement.spacedBy(8.dp)) {
                    Row(verticalAlignment = Alignment.CenterVertically) {
                        Icon(Icons.Outlined.VerifiedUser, contentDescription = null, tint = AppColors.Good)
                        Spacer(Modifier.width(8.dp))
                        Text(
                            text = if (en) "Rogue Device Baseline ($netBaseCount approved)"
                            else "Danh sách thiết bị chuẩn ($netBaseCount đã duyệt)",
                            style = MaterialTheme.typography.titleMedium,
                            color = AppColors.TextBright
                        )
                    }
                    Text(
                        text = if (en) "Approve current LAN hosts as trusted so new or spoofed devices trigger alerts."
                        else "Duyệt các thiết bị hiện tại làm chuẩn để phát hiện thiết bị lạ hoặc đổi MAC gateway.",
                        style = MaterialTheme.typography.bodySmall,
                        color = AppColors.Muted
                    )
                    Row(modifier = Modifier.fillMaxWidth(), horizontalArrangement = Arrangement.spacedBy(8.dp)) {
                        Button(
                            onClick = onApproveAllBaseline,
                            colors = ButtonDefaults.buttonColors(containerColor = AppColors.Blue, contentColor = AppColors.TextBright),
                            modifier = Modifier.weight(1f).height(48.dp)
                        ) {
                            Icon(Icons.Outlined.CheckCircle, contentDescription = null)
                            Spacer(Modifier.width(6.dp))
                            Text(if (en) "Approve All" else "Đặt làm chuẩn")
                        }
                        OutlinedButton(
                            onClick = onClearBaseline,
                            modifier = Modifier.height(48.dp)
                        ) {
                            Icon(Icons.Outlined.DeleteOutline, contentDescription = if (en) "Clear" else "Xóa")
                        }
                    }
                }
            }
        }

        if (state.rogueFindings.isNotEmpty()) {
            item {
                SectionHeader(title = if (en) "Unapproved / Rogue Devices (${state.rogueFindings.size})" else "Thiết bị lạ chưa duyệt (${state.rogueFindings.size})")
            }
            items(state.rogueFindings, key = { it.device.deviceKey + "|rogue" }) { finding ->
                val color = when (finding.severity) {
                    "CRITICAL" -> AppColors.Bad
                    "WARNING" -> AppColors.Amber
                    else -> AppColors.Accent
                }
                PanelCard(modifier = Modifier.fillMaxWidth(), borderColor = color.copy(alpha = 0.55f)) {
                    Column(verticalArrangement = Arrangement.spacedBy(6.dp)) {
                        Row(
                            modifier = Modifier.fillMaxWidth(),
                            horizontalArrangement = Arrangement.SpaceBetween,
                            verticalAlignment = Alignment.CenterVertically
                        ) {
                            Text(
                                finding.device.ipAddress,
                                style = MaterialTheme.typography.titleSmall.copy(fontFamily = JetBrainsMonoFamily),
                                color = AppColors.TextBright
                            )
                            StatusPill(finding.severity, color)
                        }
                        Text(finding.message, style = MaterialTheme.typography.bodySmall, color = AppColors.Muted)
                        OutlinedButton(
                            onClick = { onApproveDevice(finding.device) },
                            modifier = Modifier.height(48.dp)
                        ) {
                            Text(if (en) "Approve Device" else "Duyệt thiết bị này")
                        }
                    }
                }
            }
        }

        item {
            SectionHeader(title = if (en) "Open Port Risks (${state.risks.size})" else "Rủi ro cổng mở (${state.risks.size})")
        }

        if (state.risks.isEmpty()) {
            item {
                EmptyStatePanel(
                    icon = Icons.Outlined.Shield,
                    title = if (state.devices.isEmpty()) {
                        if (en) "Scan LAN to audit security" else "Hãy quét LAN để đánh giá"
                    } else {
                        if (en) "No port risks found" else "Không phát hiện rủi ro cổng mở"
                    },
                    message = if (en) "Checks Telnet (23), SMB (445), RDP (3389), FTP (21), VNC (5900), DB (3306/1433), and HTTP-only admin pages."
                    else "Kiểm tra Telnet (23), SMB (445), RDP (3389), FTP (21), VNC (5900), DB (3306/1433) và HTTP chưa mã hóa."
                )
            }
        } else {
            items(state.risks) { risk ->
                val color = when (risk.severity) {
                    "CRITICAL" -> AppColors.Bad
                    "WARNING" -> AppColors.Amber
                    else -> AppColors.Accent
                }
                PanelCard(modifier = Modifier.fillMaxWidth(), borderColor = color.copy(alpha = 0.5f)) {
                    Column(verticalArrangement = Arrangement.spacedBy(4.dp)) {
                        Row(
                            modifier = Modifier.fillMaxWidth(),
                            horizontalArrangement = Arrangement.SpaceBetween,
                            verticalAlignment = Alignment.CenterVertically
                        ) {
                            Text(
                                "${risk.host}  ·  :${risk.port}",
                                style = MaterialTheme.typography.titleSmall.copy(fontFamily = JetBrainsMonoFamily),
                                color = AppColors.TextBright
                            )
                            StatusPill(risk.severity, color)
                        }
                        Text(risk.title, style = MaterialTheme.typography.bodyMedium, color = AppColors.Text)
                        Text(
                            "→ ${risk.recommendation}",
                            style = MaterialTheme.typography.bodySmall,
                            color = AppColors.Muted
                        )
                    }
                }
            }
        }
        item { Spacer(Modifier.height(16.dp)) }
    }
}
