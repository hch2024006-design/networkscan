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
import androidx.compose.foundation.lazy.LazyRow
import androidx.compose.foundation.lazy.items
import androidx.compose.material.icons.Icons
import androidx.compose.material.icons.outlined.DevicesOther
import androidx.compose.material.icons.outlined.PlayArrow
import androidx.compose.material.icons.outlined.Search
import androidx.compose.material.icons.outlined.Stop
import androidx.compose.material3.Button
import androidx.compose.material3.ButtonDefaults
import androidx.compose.material3.FilterChip
import androidx.compose.material3.Icon
import androidx.compose.material3.LinearProgressIndicator
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.OutlinedTextField
import androidx.compose.material3.SegmentedButton
import androidx.compose.material3.SegmentedButtonDefaults
import androidx.compose.material3.SingleChoiceSegmentedButtonRow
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
import com.hachihi.networkscanner.ui.theme.AppColors
import com.hachihi.networkscanner.ui.theme.JetBrainsMonoFamily
import com.hachihi.networkscanner.ui.viewmodel.MainUiState

@Composable
fun LanDevicesScreen(
    state: MainUiState,
    onSubnetChange: (String) -> Unit,
    onModeChange: (String) -> Unit,
    onToggleScan: () -> Unit,
    onSearchChange: (String) -> Unit,
    onFilterChange: (String) -> Unit,
    onSelectDevice: (DeviceInfo) -> Unit
) {
    val en = state.isEn
    val rogueKeys = remember(state.rogueFindings) { state.rogueFindings.map { it.device.deviceKey }.toSet() }
    val riskIps = remember(state.risks) { state.risks.map { it.ip }.toSet() }

    val filtered = remember(state.devices, state.lanSearchQuery, state.lanFilter, rogueKeys, riskIps) {
        val q = state.lanSearchQuery.trim().lowercase()
        state.devices.filter { d ->
            val passFilter = when (state.lanFilter) {
                "online" -> d.isOnline
                "camera" -> d.isCamera
                "unknown" -> d.deviceKey in rogueKeys
                "risk" -> d.ipAddress in riskIps
                else -> true
            }
            val passQuery = q.isEmpty() ||
                d.ipAddress.lowercase().contains(q) ||
                d.macAddress.lowercase().contains(q) ||
                d.brand.lowercase().contains(q) ||
                d.hostname.lowercase().contains(q) ||
                d.deviceType.lowercase().contains(q)
            passFilter && passQuery
        }
    }

    LazyColumn(
        modifier = Modifier.fillMaxSize(),
        contentPadding = PaddingValues(16.dp),
        verticalArrangement = Arrangement.spacedBy(10.dp)
    ) {
        item {
            PanelCard(modifier = Modifier.fillMaxWidth()) {
                Column(verticalArrangement = Arrangement.spacedBy(10.dp)) {
                    OutlinedTextField(
                        value = state.subnetInput,
                        onValueChange = onSubnetChange,
                        label = { Text(if (en) "Subnet / CIDR / Range" else "Dải mạng (CIDR / Range)") },
                        singleLine = true,
                        modifier = Modifier
                            .fillMaxWidth()
                            .testTag("lan_subnet_input"),
                        textStyle = MaterialTheme.typography.bodyMedium.copy(fontFamily = JetBrainsMonoFamily)
                    )
                    SingleChoiceSegmentedButtonRow(modifier = Modifier.fillMaxWidth()) {
                        val modes = listOf("fast" to (if (en) "Fast" else "Nhanh"), "deep" to (if (en) "Deep" else "Sâu"))
                        modes.forEachIndexed { idx, (key, label) ->
                            SegmentedButton(
                                selected = state.scanMode == key,
                                onClick = { onModeChange(key) },
                                shape = SegmentedButtonDefaults.itemShape(index = idx, count = modes.size)
                            ) {
                                Text(label)
                            }
                        }
                    }
                    Button(
                        onClick = onToggleScan,
                        colors = ButtonDefaults.buttonColors(
                            containerColor = if (state.isScanningLan) AppColors.Bad else AppColors.Blue,
                            contentColor = AppColors.TextBright
                        ),
                        modifier = Modifier
                            .fillMaxWidth()
                            .height(48.dp)
                            .testTag("lan_scan_toggle_button")
                    ) {
                        Icon(
                            imageVector = if (state.isScanningLan) Icons.Outlined.Stop else Icons.Outlined.PlayArrow,
                            contentDescription = null
                        )
                        Spacer(Modifier.width(8.dp))
                        Text(
                            if (state.isScanningLan) {
                                if (en) "Stop Scan" else "Dừng quét"
                            } else {
                                if (en) "Start LAN Scan" else "Bắt đầu quét LAN"
                            }
                        )
                    }

                    if (state.isScanningLan || state.lanTotal > 0) {
                        val frac = if (state.lanTotal > 0) state.lanScanned.toFloat() / state.lanTotal else 0f
                        LinearProgressIndicator(
                            progress = { frac.coerceIn(0f, 1f) },
                            color = AppColors.Accent,
                            trackColor = AppColors.Border,
                            modifier = Modifier.fillMaxWidth()
                        )
                        Row(modifier = Modifier.fillMaxWidth(), horizontalArrangement = Arrangement.SpaceBetween) {
                            Text(
                                "${state.lanScanned} / ${state.lanTotal}",
                                style = MaterialTheme.typography.labelSmall.copy(fontFamily = JetBrainsMonoFamily),
                                color = AppColors.Muted
                            )
                            Text(
                                "${state.devices.size} ${if (en) "found" else "thiết bị"}",
                                style = MaterialTheme.typography.labelSmall,
                                color = AppColors.Accent
                            )
                        }
                    }
                }
            }
        }

        item {
            OutlinedTextField(
                value = state.lanSearchQuery,
                onValueChange = onSearchChange,
                leadingIcon = { Icon(Icons.Outlined.Search, contentDescription = null) },
                placeholder = { Text(if (en) "Search IP, MAC, vendor, hostname..." else "Tìm IP, MAC, hãng, tên máy...") },
                singleLine = true,
                modifier = Modifier
                    .fillMaxWidth()
                    .testTag("lan_search_input")
            )
        }

        item {
            val chips = listOf(
                "all" to (if (en) "All (${state.devices.size})" else "Tất cả (${state.devices.size})"),
                "online" to "Online",
                "camera" to "Camera",
                "risk" to (if (en) "Risks (${riskIps.size})" else "Rủi ro (${riskIps.size})"),
                "unknown" to (if (en) "New (${rogueKeys.size})" else "Thiết bị lạ (${rogueKeys.size})")
            )
            LazyRow(horizontalArrangement = Arrangement.spacedBy(8.dp)) {
                items(chips) { (key, label) ->
                    FilterChip(
                        selected = state.lanFilter == key,
                        onClick = { onFilterChange(key) },
                        label = { Text(label) }
                    )
                }
            }
        }

        if (filtered.isEmpty()) {
            item {
                EmptyStatePanel(
                    icon = Icons.Outlined.DevicesOther,
                    title = if (state.isScanningLan) {
                        if (en) "Scanning network..." else "Đang quét mạng..."
                    } else {
                        if (en) "No devices found" else "Chưa có thiết bị"
                    },
                    message = if (en) "Tap Start LAN Scan to discover routers, PCs, cameras, and phones."
                    else "Bấm Bắt đầu quét LAN để phát hiện router, PC, camera và điện thoại."
                )
            }
        } else {
            items(filtered, key = { it.ipAddress + "|" + it.macAddress }) { dev ->
                DeviceRowCard(
                    device = dev,
                    isRogue = dev.deviceKey in rogueKeys,
                    onClick = { onSelectDevice(dev) }
                )
            }
        }

        item {
            Spacer(Modifier.height(16.dp))
        }
    }
}
