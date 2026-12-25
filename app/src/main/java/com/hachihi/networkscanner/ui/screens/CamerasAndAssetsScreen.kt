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
import androidx.compose.material.icons.outlined.CameraAlt
import androidx.compose.material.icons.outlined.Description
import androidx.compose.material.icons.outlined.Inventory2
import androidx.compose.material.icons.outlined.TableChart
import androidx.compose.material3.Icon
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.OutlinedButton
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.runtime.remember
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.platform.testTag
import androidx.compose.ui.unit.dp
import com.hachihi.networkscanner.model.DeviceInfo
import com.hachihi.networkscanner.ui.components.DeviceRowCard
import com.hachihi.networkscanner.ui.components.EmptyStatePanel
import com.hachihi.networkscanner.ui.components.PanelCard
import com.hachihi.networkscanner.ui.components.StatusPill
import com.hachihi.networkscanner.ui.theme.AppColors
import com.hachihi.networkscanner.ui.theme.JetBrainsMonoFamily
import com.hachihi.networkscanner.ui.viewmodel.MainUiState

@Composable
fun CamerasScreen(
    state: MainUiState,
    onSelectDevice: (DeviceInfo) -> Unit,
    onScanCameras: () -> Unit
) {
    val en = state.isEn
    val cameras = remember(state.devices) { state.devices.filter { it.isCamera } }

    LazyColumn(
        modifier = Modifier.fillMaxSize(),
        contentPadding = PaddingValues(16.dp),
        verticalArrangement = Arrangement.spacedBy(10.dp)
    ) {
        item {
            PanelCard(modifier = Modifier.fillMaxWidth()) {
                Column(verticalArrangement = Arrangement.spacedBy(8.dp)) {
                    Text(
                        text = if (en) "Detected Cameras / NVR (${cameras.size})" else "Camera an ninh / NVR (${cameras.size})",
                        style = MaterialTheme.typography.titleMedium,
                        color = AppColors.TextBright
                    )
                    Text(
                        text = if (en) "Dedicated discovery via Hikvision SADP (37020), ONVIF WS-Discovery (3702), Dahua (37810), RTSP (554)."
                        else "Quét chuyên biệt qua Hikvision SADP (37020), ONVIF WS-Discovery (3702), Dahua (37810), RTSP (554).",
                        style = MaterialTheme.typography.bodySmall,
                        color = AppColors.Muted
                    )
                    androidx.compose.material3.Button(
                        onClick = onScanCameras,
                        enabled = !state.isScanningCameras,
                        colors = androidx.compose.material3.ButtonDefaults.buttonColors(
                            containerColor = AppColors.Amber,
                            contentColor = AppColors.BgDeep
                        ),
                        modifier = Modifier
                            .fillMaxWidth()
                            .height(48.dp)
                            .testTag("scan_cameras_button")
                    ) {
                        Icon(Icons.Outlined.CameraAlt, contentDescription = null)
                        Spacer(Modifier.width(8.dp))
                        Text(
                            if (state.isScanningCameras) {
                                if (en) "Scanning cameras..." else "Đang quét camera..."
                            } else {
                                if (en) "Scan Cameras (SADP / ONVIF / Dahua)" else "Quét Camera (SADP / ONVIF / Dahua)"
                            }
                        )
                    }
                }
            }
        }
        if (cameras.isEmpty()) {
            item {
                EmptyStatePanel(
                    icon = Icons.Outlined.CameraAlt,
                    title = if (en) "No cameras found" else "Chưa phát hiện camera",
                    message = if (en) "Run a Deep LAN scan to detect IP cameras and NVRs on this subnet."
                    else "Hãy chạy quét LAN chế độ Sâu để tìm camera IP và đầu ghi NVR."
                )
            }
        } else {
            items(cameras, key = { it.ipAddress + "|cam" }) { cam ->
                DeviceRowCard(device = cam, onClick = { onSelectDevice(cam) })
            }
        }
        item { Spacer(Modifier.height(16.dp)) }
    }
}

@Composable
fun AssetsScreen(
    state: MainUiState,
    onSelectDevice: (DeviceInfo) -> Unit,
    onExportCsv: () -> Unit,
    onExportHtml: () -> Unit
) {
    val en = state.isEn
    LazyColumn(
        modifier = Modifier.fillMaxSize(),
        contentPadding = PaddingValues(16.dp),
        verticalArrangement = Arrangement.spacedBy(10.dp)
    ) {
        item {
            Row(modifier = Modifier.fillMaxWidth(), horizontalArrangement = Arrangement.spacedBy(8.dp)) {
                OutlinedButton(onClick = onExportCsv, modifier = Modifier.weight(1f).height(48.dp)) {
                    Icon(Icons.Outlined.TableChart, contentDescription = null)
                    Spacer(Modifier.width(6.dp))
                    Text(if (en) "Export CSV" else "Xuất CSV")
                }
                OutlinedButton(onClick = onExportHtml, modifier = Modifier.weight(1f).height(48.dp)) {
                    Icon(Icons.Outlined.Description, contentDescription = null)
                    Spacer(Modifier.width(6.dp))
                    Text(if (en) "Export HTML" else "Xuất HTML")
                }
            }
        }

        if (state.devices.isEmpty()) {
            item {
                EmptyStatePanel(
                    icon = Icons.Outlined.Inventory2,
                    title = if (en) "No IT assets yet" else "Chưa có tài sản IT",
                    message = if (en) "Scan LAN first, then tap any device to assign owner, department, location, and asset ID."
                    else "Hãy quét LAN trước, sau đó chạm thiết bị để gán người dùng, phòng ban và mã tài sản."
                )
            }
        } else {
            items(state.devices, key = { it.ipAddress + "|asset" }) { dev ->
                val asset = state.assets[dev.deviceKey]
                PanelCard(modifier = Modifier.fillMaxWidth(), onClick = { onSelectDevice(dev) }) {
                    Column(verticalArrangement = Arrangement.spacedBy(4.dp)) {
                        Row(
                            modifier = Modifier.fillMaxWidth(),
                            horizontalArrangement = Arrangement.SpaceBetween,
                            verticalAlignment = Alignment.CenterVertically
                        ) {
                            Text(
                                dev.ipAddress,
                                style = MaterialTheme.typography.titleMedium.copy(fontFamily = JetBrainsMonoFamily),
                                color = AppColors.TextBright
                            )
                            if (!asset?.assetCode.isNullOrBlank()) {
                                StatusPill(asset!!.assetCode, AppColors.Teal)
                            }
                        }
                        Text(
                            "${dev.brand} · ${dev.deviceType}",
                            style = MaterialTheme.typography.bodySmall,
                            color = AppColors.Muted
                        )
                        if (asset != null && (asset.owner.isNotBlank() || asset.department.isNotBlank() || asset.location.isNotBlank())) {
                            Text(
                                listOf(asset.owner, asset.department, asset.location).filter { it.isNotBlank() }.joinToString(" · "),
                                style = MaterialTheme.typography.bodySmall,
                                color = AppColors.Accent
                            )
                        } else {
                            Text(
                                if (en) "Tap to assign owner / asset code" else "Chạm để gán người dùng / mã tài sản",
                                style = MaterialTheme.typography.labelSmall,
                                color = AppColors.Dim
                            )
                        }
                    }
                }
            }
        }
        item { Spacer(Modifier.height(16.dp)) }
    }
}
