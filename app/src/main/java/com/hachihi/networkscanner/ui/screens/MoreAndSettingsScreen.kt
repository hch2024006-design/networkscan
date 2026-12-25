package com.hachihi.networkscanner.ui.screens

import android.content.Intent
import android.net.Uri
import androidx.compose.foundation.Image
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.PaddingValues
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.Spacer
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.height
import androidx.compose.foundation.layout.size
import androidx.compose.foundation.layout.width
import androidx.compose.foundation.lazy.LazyColumn
import androidx.compose.foundation.lazy.items
import androidx.compose.foundation.shape.RoundedCornerShape
import androidx.compose.material.icons.Icons
import androidx.compose.material.icons.outlined.CameraAlt
import androidx.compose.material.icons.outlined.CompareArrows
import androidx.compose.material.icons.outlined.Description
import androidx.compose.material.icons.outlined.Hub
import androidx.compose.material.icons.outlined.Info
import androidx.compose.material.icons.outlined.Inventory2
import androidx.compose.material.icons.outlined.Language
import androidx.compose.material.icons.outlined.PictureAsPdf
import androidx.compose.material.icons.outlined.Public
import androidx.compose.material.icons.outlined.Refresh
import androidx.compose.material.icons.outlined.Security
import androidx.compose.material.icons.outlined.Send
import androidx.compose.material.icons.outlined.Settings
import androidx.compose.material.icons.outlined.Speed
import androidx.compose.material.icons.outlined.Wifi
import androidx.compose.material3.Button
import androidx.compose.material3.ButtonDefaults
import androidx.compose.material3.Icon
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.OutlinedButton
import androidx.compose.material3.OutlinedTextField
import androidx.compose.material3.Switch
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.draw.clip
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.graphics.vector.ImageVector
import androidx.compose.ui.platform.LocalContext
import androidx.compose.ui.platform.testTag
import androidx.compose.ui.res.painterResource
import androidx.compose.ui.text.input.PasswordVisualTransformation
import androidx.compose.ui.unit.dp
import com.hachihi.networkscanner.R
import com.hachihi.networkscanner.core.AppInfo
import com.hachihi.networkscanner.model.AppSettingsData
import com.hachihi.networkscanner.ui.components.PanelCard
import com.hachihi.networkscanner.ui.components.SectionHeader
import com.hachihi.networkscanner.ui.components.StatusPill
import com.hachihi.networkscanner.ui.theme.AppColors
import com.hachihi.networkscanner.ui.theme.JetBrainsMonoFamily
import com.hachihi.networkscanner.ui.viewmodel.MainUiState

private data class HubItem(val route: String, val titleVi: String, val titleEn: String, val descVi: String, val descEn: String, val icon: ImageVector, val tint: Color)

@Composable
fun MoreHubScreen(
    isEnglish: Boolean,
    onNavigate: (String) -> Unit,
    onExportReport: () -> Unit,
    onExportPdf: () -> Unit
) {
    val tools = listOf(
        HubItem("topology", "Sơ đồ mạng", "Topology", "Kết nối trực quan từ router", "Interactive node map", Icons.Outlined.Hub, AppColors.Purple),
        HubItem("cameras", "Camera an ninh", "Cameras / NVR", "Hikvision, Dahua, RTSP, ONVIF", "Auto-detected cameras", Icons.Outlined.CameraAlt, AppColors.Amber),
        HubItem("assets", "Tài sản IT", "IT Assets", "Người dùng, mã TS, xuất CSV", "Owner & asset registry", Icons.Outlined.Inventory2, AppColors.Teal),
        HubItem("wan", "Check Port WAN", "WAN Port Check", "Cổng mở, GeoIP, SSL/TLS", "External ports & TLS", Icons.Outlined.Public, AppColors.Accent),
        HubItem("compare", "So sánh lần quét", "Compare Scans", "Thiết bị mới, mất, đổi IP", "Snapshot diff engine", Icons.Outlined.CompareArrows, AppColors.Blue),
        HubItem("wifi", "WiFi Meter", "WiFi Meter", "dBm thật, gợi ý kênh ít nhiễu", "RSSI & channel advisor", Icons.Outlined.Wifi, AppColors.Good),
        HubItem("speed", "Speed Test", "Speed Test", "Ping, Download, Upload, Bloat", "Cloudflare speed test", Icons.Outlined.Speed, AppColors.Orange),
        HubItem("settings", "Cài đặt", "Settings", "Ngôn ngữ, cảnh báo, quét", "Language & preferences", Icons.Outlined.Settings, AppColors.Muted),
        HubItem("about", "Về Hachihi", "About Hachihi", "Thông tin phiên bản & hỗ trợ", "Version & contact info", Icons.Outlined.Info, AppColors.Accent)
    )

    LazyColumn(
        modifier = Modifier.fillMaxSize(),
        contentPadding = PaddingValues(16.dp),
        verticalArrangement = Arrangement.spacedBy(10.dp)
    ) {
        item {
            Row(modifier = Modifier.fillMaxWidth(), horizontalArrangement = Arrangement.spacedBy(8.dp)) {
                OutlinedButton(
                    onClick = onExportReport,
                    modifier = Modifier.weight(1f).height(48.dp).testTag("more_export_html_button")
                ) {
                    Icon(Icons.Outlined.Description, contentDescription = null)
                    Spacer(Modifier.width(6.dp))
                    Text(if (isEnglish) "HTML Report" else "Báo cáo HTML")
                }
                OutlinedButton(
                    onClick = onExportPdf,
                    modifier = Modifier.weight(1f).height(48.dp).testTag("more_export_pdf_button")
                ) {
                    Icon(Icons.Outlined.PictureAsPdf, contentDescription = null)
                    Spacer(Modifier.width(6.dp))
                    Text(if (isEnglish) "PDF Report" else "Báo cáo PDF")
                }
            }
        }
        items(tools, key = { it.route }) { item ->
            PanelCard(modifier = Modifier.fillMaxWidth(), onClick = { onNavigate(item.route) }) {
                Row(verticalAlignment = Alignment.CenterVertically) {
                    Icon(item.icon, contentDescription = null, tint = item.tint, modifier = Modifier.size(28.dp))
                    Spacer(Modifier.width(14.dp))
                    Column(modifier = Modifier.weight(1f)) {
                        Text(if (isEnglish) item.titleEn else item.titleVi, style = MaterialTheme.typography.titleMedium, color = AppColors.TextBright)
                        Text(if (isEnglish) item.descEn else item.descVi, style = MaterialTheme.typography.bodySmall, color = AppColors.Muted)
                    }
                }
            }
        }
        item { Spacer(Modifier.height(16.dp)) }
    }
}

@Composable
fun SettingsScreen(
    state: MainUiState,
    onUpdateSettings: ((AppSettingsData) -> AppSettingsData) -> Unit,
    onUpdateOui: () -> Unit,
    onSaveSecrets: (tgToken: String, tgChatId: String, webhookUrl: String, slackToken: String, slackChannelId: String) -> Unit,
    onTestTelegram: () -> Unit,
    onTestWebhook: () -> Unit,
    onSendSlackCsv: () -> Unit
) {
    val en = state.isEn
    val s = state.settings
    var tgToken by remember(state.telegramToken) { mutableStateOf(state.telegramToken) }
    var tgChatId by remember(state.telegramChatId) { mutableStateOf(state.telegramChatId) }
    var webhookUrl by remember(state.webhookUrl) { mutableStateOf(state.webhookUrl) }
    var slackToken by remember(state.slackToken) { mutableStateOf(state.slackToken) }
    var slackChannel by remember(state.slackChannelId) { mutableStateOf(state.slackChannelId) }

    LazyColumn(
        modifier = Modifier.fillMaxSize(),
        contentPadding = PaddingValues(16.dp),
        verticalArrangement = Arrangement.spacedBy(12.dp)
    ) {
        item { SectionHeader(if (en) "Language & Scanning" else "Ngôn ngữ & Quét mạng") }
        item {
            SettingSwitchRow(
                title = if (en) "English Interface" else "Giao diện tiếng Anh",
                subtitle = if (en) "Switch between Vietnamese and English" else "Chuyển đổi giữa Tiếng Việt và English",
                checked = en,
                onCheckedChange = { checked -> onUpdateSettings { it.copy(language = if (checked) "en" else "vi") } }
            )
        }
        item {
            SettingSwitchRow(
                title = if (en) "Include ARP Cache Entries" else "Gồm thiết bị trong ARP Cache",
                subtitle = if (en) "Best-effort offline host detection" else "Cố gắng đọc thêm thiết bị từ bảng ARP (nếu hệ điều hành cho phép)",
                checked = s.includeArpOffline,
                onCheckedChange = { checked -> onUpdateSettings { it.copy(includeArpOffline = checked) } }
            )
        }
        item { SectionHeader(if (en) "Alerts" else "Cảnh báo") }
        item {
            SettingSwitchRow(
                title = if (en) "IP Monitor Alerts" else "Cảnh báo mất kết nối Giám sát IP",
                subtitle = if (en) "Trigger alert after 3 consecutive failures" else "Cảnh báo khi không phản hồi 3 lần liên tiếp",
                checked = s.alertMonitor,
                onCheckedChange = { checked -> onUpdateSettings { it.copy(alertMonitor = checked) } }
            )
        }
        item {
            SettingSwitchRow(
                title = if (en) "Rogue Device Alerts" else "Cảnh báo thiết bị lạ",
                subtitle = if (en) "Notify on unapproved or spoofed gateway MAC" else "Báo khi có thiết bị ngoài danh sách chuẩn",
                checked = s.alertRogue,
                onCheckedChange = { checked -> onUpdateSettings { it.copy(alertRogue = checked) } }
            )
        }
        item { SectionHeader(if (en) "Encrypted Alert Integrations" else "Tích hợp cảnh báo (Mã hóa Keystore)") }
        item {
            PanelCard(modifier = Modifier.fillMaxWidth()) {
                Column(verticalArrangement = Arrangement.spacedBy(8.dp)) {
                    Row(verticalAlignment = Alignment.CenterVertically, horizontalArrangement = Arrangement.spacedBy(6.dp)) {
                        Icon(Icons.Outlined.Security, contentDescription = null, tint = AppColors.Good, modifier = Modifier.size(18.dp))
                        Text(
                            if (en) "AES-256-GCM encrypted in Android Keystore" else "Mã hóa AES-256-GCM trong Android Keystore",
                            style = MaterialTheme.typography.labelSmall,
                            color = AppColors.Good
                        )
                    }
                    OutlinedTextField(
                        value = tgToken,
                        onValueChange = { tgToken = it },
                        label = { Text("Telegram Bot Token") },
                        singleLine = true,
                        visualTransformation = PasswordVisualTransformation(),
                        modifier = Modifier.fillMaxWidth()
                    )
                    OutlinedTextField(
                        value = tgChatId,
                        onValueChange = { tgChatId = it },
                        label = { Text("Telegram Chat ID") },
                        singleLine = true,
                        modifier = Modifier.fillMaxWidth()
                    )
                    OutlinedTextField(
                        value = webhookUrl,
                        onValueChange = { webhookUrl = it },
                        label = { Text("Webhook URL (Discord / Slack / Chat)") },
                        singleLine = true,
                        visualTransformation = PasswordVisualTransformation(),
                        modifier = Modifier.fillMaxWidth()
                    )
                    OutlinedTextField(
                        value = slackToken,
                        onValueChange = { slackToken = it },
                        label = { Text("Slack Bot Token (xoxb-...)") },
                        singleLine = true,
                        visualTransformation = PasswordVisualTransformation(),
                        modifier = Modifier.fillMaxWidth()
                    )
                    OutlinedTextField(
                        value = slackChannel,
                        onValueChange = { slackChannel = it },
                        label = { Text("Slack Channel ID") },
                        singleLine = true,
                        modifier = Modifier.fillMaxWidth()
                    )
                    Button(
                        onClick = { onSaveSecrets(tgToken, tgChatId, webhookUrl, slackToken, slackChannel) },
                        colors = ButtonDefaults.buttonColors(containerColor = AppColors.Blue, contentColor = AppColors.TextBright),
                        modifier = Modifier.fillMaxWidth().height(48.dp).testTag("settings_save_secrets_button")
                    ) {
                        Text(if (en) "Save Encrypted Credentials" else "Lưu cấu hình mã hóa")
                    }
                    Row(modifier = Modifier.fillMaxWidth(), horizontalArrangement = Arrangement.spacedBy(8.dp)) {
                        OutlinedButton(
                            onClick = {
                                onSaveSecrets(tgToken, tgChatId, webhookUrl, slackToken, slackChannel)
                                onTestTelegram()
                            },
                            enabled = !state.isSendingAlertTest,
                            modifier = Modifier.weight(1f).height(48.dp)
                        ) {
                            Icon(Icons.Outlined.Send, contentDescription = null)
                            Spacer(Modifier.width(4.dp))
                            Text("Telegram")
                        }
                        OutlinedButton(
                            onClick = {
                                onSaveSecrets(tgToken, tgChatId, webhookUrl, slackToken, slackChannel)
                                onTestWebhook()
                            },
                            enabled = !state.isSendingAlertTest,
                            modifier = Modifier.weight(1f).height(48.dp)
                        ) {
                            Icon(Icons.Outlined.Send, contentDescription = null)
                            Spacer(Modifier.width(4.dp))
                            Text("Webhook")
                        }
                    }
                    OutlinedButton(
                        onClick = {
                            onSaveSecrets(tgToken, tgChatId, webhookUrl, slackToken, slackChannel)
                            onSendSlackCsv()
                        },
                        enabled = !state.isSendingAlertTest,
                        modifier = Modifier.fillMaxWidth().height(48.dp).testTag("settings_send_slack_csv_button")
                    ) {
                        Icon(Icons.Outlined.Send, contentDescription = null)
                        Spacer(Modifier.width(6.dp))
                        Text(if (en) "Upload CSV Report to Slack" else "Gửi báo cáo CSV lên Slack")
                    }
                }
            }
        }
        item { SectionHeader(if (en) "OUI Vendor Database" else "Cơ sở dữ liệu hãng IEEE OUI") }
        item {
            PanelCard(modifier = Modifier.fillMaxWidth()) {
                Column(verticalArrangement = Arrangement.spacedBy(8.dp)) {
                    Text(
                        "${state.ouiCount} ${if (en) "vendor prefixes loaded" else "mã OUI đã nạp"}",
                        style = MaterialTheme.typography.titleSmall.copy(fontFamily = JetBrainsMonoFamily),
                        color = AppColors.Accent
                    )
                    Text(
                        if (en) "Bundled offline IEEE oui.csv (MA-L / MA-M / MA-S) with optional GitHub hot-update."
                        else "Đóng gói sẵn dữ liệu IEEE oui.csv ngoại tuyến, có thể cập nhật trực tuyến từ GitHub.",
                        style = MaterialTheme.typography.bodySmall,
                        color = AppColors.Muted
                    )
                    OutlinedButton(
                        onClick = onUpdateOui,
                        enabled = !state.isUpdatingOui,
                        modifier = Modifier.fillMaxWidth().height(48.dp).testTag("settings_update_oui_button")
                    ) {
                        Icon(Icons.Outlined.Refresh, contentDescription = null)
                        Spacer(Modifier.width(6.dp))
                        Text(
                            if (state.isUpdatingOui) {
                                if (en) "Updating OUI..." else "Đang cập nhật OUI..."
                            } else {
                                if (en) "Update OUI from GitHub" else "Cập nhật OUI từ GitHub"
                            }
                        )
                    }
                }
            }
        }
        item { Spacer(Modifier.height(16.dp)) }
    }
}

@Composable
private fun SettingSwitchRow(title: String, subtitle: String, checked: Boolean, onCheckedChange: (Boolean) -> Unit) {
    PanelCard(modifier = Modifier.fillMaxWidth()) {
        Row(
            modifier = Modifier.fillMaxWidth(),
            verticalAlignment = Alignment.CenterVertically,
            horizontalArrangement = Arrangement.SpaceBetween
        ) {
            Column(modifier = Modifier.weight(1f)) {
                Text(title, style = MaterialTheme.typography.titleSmall, color = AppColors.TextBright)
                Text(subtitle, style = MaterialTheme.typography.bodySmall, color = AppColors.Muted)
            }
            Spacer(Modifier.width(12.dp))
            Switch(checked = checked, onCheckedChange = onCheckedChange)
        }
    }
}

@Composable
fun AboutScreen(isEnglish: Boolean) {
    val ctx = LocalContext.current
    fun openUrl(url: String) {
        runCatching { ctx.startActivity(Intent(Intent.ACTION_VIEW, Uri.parse(url))) }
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
                    verticalArrangement = Arrangement.spacedBy(8.dp)
                ) {
                    Image(
                        painter = painterResource(id = R.drawable.ic_launcher_art_1798211061583),
                        contentDescription = "Hachihi Network Scanner Logo",
                        modifier = Modifier.size(88.dp).clip(RoundedCornerShape(20.dp))
                    )
                    Text("HACHIHI NETWORK SCANNER", style = MaterialTheme.typography.titleLarge, color = AppColors.TextBright)
                    Row(horizontalArrangement = Arrangement.spacedBy(8.dp)) {
                        StatusPill("ENTERPRISE", AppColors.Blue)
                        StatusPill(AppInfo.FULL_LABEL, AppColors.Good)
                        StatusPill("Android", AppColors.Accent)
                    }
                    Text(
                        if (isEnglish) "Network infrastructure, camera, and security monitoring for enterprises. Developed by HACHIHI.VN."
                        else "Giám sát hạ tầng mạng, camera và an ninh thông tin dành cho doanh nghiệp. Phát triển bởi HACHIHI.VN.",
                        style = MaterialTheme.typography.bodySmall,
                        color = AppColors.Muted
                    )
                }
            }
        }
        item {
            PanelCard(modifier = Modifier.fillMaxWidth()) {
                Column(verticalArrangement = Arrangement.spacedBy(6.dp)) {
                    Text(if (isEnglish) "Contact & Support" else "Liên hệ & Hỗ trợ", style = MaterialTheme.typography.titleMedium, color = AppColors.TextBright)
                    Text("Website: hachihi.vn", style = MaterialTheme.typography.bodySmall, color = AppColors.Text)
                    Text("Hotline: ${AppInfo.HOTLINE}", style = MaterialTheme.typography.bodySmall.copy(fontFamily = JetBrainsMonoFamily), color = AppColors.Text)
                    Text("Support: ${AppInfo.SUPPORT_PHONE}", style = MaterialTheme.typography.bodySmall.copy(fontFamily = JetBrainsMonoFamily), color = AppColors.Text)
                    Text("Email: ${AppInfo.SUPPORT_EMAIL}", style = MaterialTheme.typography.bodySmall, color = AppColors.Muted)
                    Spacer(Modifier.height(6.dp))
                    Row(modifier = Modifier.fillMaxWidth(), horizontalArrangement = Arrangement.spacedBy(8.dp)) {
                        Button(
                            onClick = { openUrl(AppInfo.WEBSITE_URL) },
                            colors = ButtonDefaults.buttonColors(containerColor = AppColors.Blue, contentColor = AppColors.TextBright),
                            modifier = Modifier.weight(1f).height(48.dp)
                        ) {
                            Icon(Icons.Outlined.Language, contentDescription = null)
                            Spacer(Modifier.width(6.dp))
                            Text("hachihi.vn")
                        }
                        OutlinedButton(
                            onClick = { openUrl(AppInfo.SUPPORT_URL) },
                            modifier = Modifier.weight(1f).height(48.dp)
                        ) {
                            Text(if (isEnglish) "Support" else "Hỗ trợ")
                        }
                    }
                }
            }
        }
        item {
            Text(
                "© 2026 HACHIHI.VN · ${if (isEnglish) "All rights reserved." else "Bảo lưu mọi quyền."}",
                style = MaterialTheme.typography.labelSmall,
                color = AppColors.Dim
            )
        }
        item { Spacer(Modifier.height(16.dp)) }
    }
}
