package com.hachihi.networkscanner.ui.components

import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.Spacer
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.height
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.width
import androidx.compose.foundation.rememberScrollState
import androidx.compose.foundation.verticalScroll
import androidx.compose.material.icons.Icons
import androidx.compose.material.icons.outlined.CheckCircle
import androidx.compose.material.icons.outlined.PowerSettingsNew
import androidx.compose.material.icons.outlined.Save
import androidx.compose.material.icons.outlined.TrackChanges
import androidx.compose.material3.Button
import androidx.compose.material3.ButtonDefaults
import androidx.compose.material3.ExperimentalMaterial3Api
import androidx.compose.material3.HorizontalDivider
import androidx.compose.material3.Icon
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.ModalBottomSheet
import androidx.compose.material3.OutlinedButton
import androidx.compose.material3.OutlinedTextField
import androidx.compose.material3.Text
import androidx.compose.material3.rememberModalBottomSheetState
import androidx.compose.runtime.Composable
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.setValue
import androidx.compose.ui.Modifier
import androidx.compose.ui.unit.dp
import com.hachihi.networkscanner.core.DeviceClassifier
import com.hachihi.networkscanner.model.AssetInfo
import com.hachihi.networkscanner.model.DeviceInfo
import com.hachihi.networkscanner.ui.theme.AppColors
import com.hachihi.networkscanner.ui.theme.JetBrainsMonoFamily

@OptIn(ExperimentalMaterial3Api::class)
@Composable
fun DeviceDetailSheet(
    device: DeviceInfo,
    existingAsset: AssetInfo?,
    isEnglish: Boolean,
    onDismiss: () -> Unit,
    onSaveAsset: (AssetInfo) -> Unit,
    onApproveBaseline: (DeviceInfo) -> Unit,
    onWakeOnLan: (DeviceInfo) -> Unit,
    onMonitorHost: (String) -> Unit
) {
    val sheetState = rememberModalBottomSheetState(skipPartiallyExpanded = true)
    var owner by remember(device.deviceKey) { mutableStateOf(existingAsset?.owner ?: "") }
    var department by remember(device.deviceKey) { mutableStateOf(existingAsset?.department ?: "") }
    var location by remember(device.deviceKey) { mutableStateOf(existingAsset?.location ?: "") }
    var assetCode by remember(device.deviceKey) { mutableStateOf(existingAsset?.assetCode ?: "") }
    var notes by remember(device.deviceKey) { mutableStateOf(existingAsset?.notes ?: device.note) }

    ModalBottomSheet(
        onDismissRequest = onDismiss,
        sheetState = sheetState,
        containerColor = AppColors.Panel,
        contentColor = AppColors.Text
    ) {
        Column(
            modifier = Modifier
                .fillMaxWidth()
                .verticalScroll(rememberScrollState())
                .padding(horizontal = 20.dp)
                .padding(bottom = 28.dp),
            verticalArrangement = Arrangement.spacedBy(10.dp)
        ) {
            Text(
                text = device.ipAddress,
                style = MaterialTheme.typography.headlineSmall.copy(fontFamily = JetBrainsMonoFamily),
                color = AppColors.TextBright
            )
            Text(
                text = "${DeviceClassifier.displayBrand(device.brand, device.macAddress)} · ${device.deviceType}",
                style = MaterialTheme.typography.bodyMedium,
                color = AppColors.Accent
            )

            HorizontalDivider(color = AppColors.Border)

            DetailLine("MAC", device.macAddress, mono = true)
            DetailLine(if (isEnglish) "Hostname" else "Tên máy", device.hostname)
            DetailLine("OS", device.operatingSystem)
            DetailLine(if (isEnglish) "Status" else "Trạng thái", device.status)
            DetailLine("Ping", if (device.pingMs != "N/A") "${device.pingMs} ms" else "N/A", mono = true)
            DetailLine(if (isEnglish) "Open Ports" else "Cổng mở", device.openPorts, mono = true)
            if (device.webTitle.isNotBlank()) {
                DetailLine("Web Title", device.webTitle)
            }

            Spacer(Modifier.height(4.dp))
            Row(modifier = Modifier.fillMaxWidth(), horizontalArrangement = Arrangement.spacedBy(8.dp)) {
                OutlinedButton(
                    onClick = { onMonitorHost(device.ipAddress); onDismiss() },
                    modifier = Modifier.weight(1f)
                ) {
                    Icon(Icons.Outlined.TrackChanges, contentDescription = null)
                    Spacer(Modifier.width(6.dp))
                    Text(if (isEnglish) "Monitor" else "Giám sát")
                }
                OutlinedButton(
                    onClick = { onWakeOnLan(device) },
                    modifier = Modifier.weight(1f)
                ) {
                    Icon(Icons.Outlined.PowerSettingsNew, contentDescription = null)
                    Spacer(Modifier.width(6.dp))
                    Text("WOL")
                }
            }
            OutlinedButton(
                onClick = { onApproveBaseline(device) },
                modifier = Modifier.fillMaxWidth()
            ) {
                Icon(Icons.Outlined.CheckCircle, contentDescription = null, tint = AppColors.Good)
                Spacer(Modifier.width(6.dp))
                Text(if (isEnglish) "Approve in Baseline" else "Duyệt vào danh sách chuẩn")
            }

            HorizontalDivider(color = AppColors.Border)
            Text(
                text = if (isEnglish) "IT Asset Info" else "Thông tin tài sản IT",
                style = MaterialTheme.typography.titleMedium,
                color = AppColors.TextBright
            )
            OutlinedTextField(
                value = owner,
                onValueChange = { owner = it },
                label = { Text(if (isEnglish) "Owner" else "Người sử dụng") },
                singleLine = true,
                modifier = Modifier.fillMaxWidth()
            )
            Row(modifier = Modifier.fillMaxWidth(), horizontalArrangement = Arrangement.spacedBy(8.dp)) {
                OutlinedTextField(
                    value = department,
                    onValueChange = { department = it },
                    label = { Text(if (isEnglish) "Dept" else "Phòng ban") },
                    singleLine = true,
                    modifier = Modifier.weight(1f)
                )
                OutlinedTextField(
                    value = assetCode,
                    onValueChange = { assetCode = it },
                    label = { Text(if (isEnglish) "Asset ID" else "Mã tài sản") },
                    singleLine = true,
                    modifier = Modifier.weight(1f)
                )
            }
            OutlinedTextField(
                value = location,
                onValueChange = { location = it },
                label = { Text(if (isEnglish) "Location" else "Vị trí") },
                singleLine = true,
                modifier = Modifier.fillMaxWidth()
            )
            OutlinedTextField(
                value = notes,
                onValueChange = { notes = it },
                label = { Text(if (isEnglish) "Notes" else "Ghi chú") },
                modifier = Modifier.fillMaxWidth()
            )
            Button(
                onClick = {
                    onSaveAsset(
                        AssetInfo(
                            deviceKey = device.deviceKey,
                            owner = owner.trim(),
                            department = department.trim(),
                            location = location.trim(),
                            assetCode = assetCode.trim(),
                            notes = notes.trim()
                        )
                    )
                    onDismiss()
                },
                colors = ButtonDefaults.buttonColors(containerColor = AppColors.Blue, contentColor = AppColors.TextBright),
                modifier = Modifier
                    .fillMaxWidth()
                    .height(48.dp)
            ) {
                Icon(Icons.Outlined.Save, contentDescription = null)
                Spacer(Modifier.width(8.dp))
                Text(if (isEnglish) "Save Asset" else "Lưu tài sản")
            }
        }
    }
}

@Composable
private fun DetailLine(label: String, value: String, mono: Boolean = false) {
    Row(modifier = Modifier.fillMaxWidth(), horizontalArrangement = Arrangement.SpaceBetween) {
        Text(label, style = MaterialTheme.typography.bodySmall, color = AppColors.Muted)
        Spacer(Modifier.width(12.dp))
        Text(
            text = value,
            style = if (mono) MaterialTheme.typography.bodySmall.copy(fontFamily = JetBrainsMonoFamily)
            else MaterialTheme.typography.bodySmall,
            color = AppColors.TextBright
        )
    }
}
