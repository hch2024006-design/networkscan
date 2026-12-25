package com.hachihi.networkscanner.ui.screens

import android.Manifest
import android.content.pm.PackageManager
import android.graphics.BitmapFactory
import android.os.Build
import androidx.activity.compose.rememberLauncherForActivityResult
import androidx.activity.result.PickVisualMediaRequest
import androidx.activity.result.contract.ActivityResultContracts
import androidx.compose.foundation.Canvas
import androidx.compose.foundation.Image
import androidx.compose.foundation.background
import androidx.compose.foundation.gestures.detectTapGestures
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
import androidx.compose.foundation.shape.RoundedCornerShape
import androidx.compose.material.icons.Icons
import androidx.compose.material.icons.outlined.AddLocationAlt
import androidx.compose.material.icons.outlined.DeleteOutline
import androidx.compose.material.icons.outlined.Image
import androidx.compose.material.icons.outlined.Refresh
import androidx.compose.material.icons.outlined.Wifi
import androidx.compose.material3.Button
import androidx.compose.material3.ButtonDefaults
import androidx.compose.material3.Icon
import androidx.compose.material3.IconButton
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.OutlinedButton
import androidx.compose.material3.OutlinedTextField
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableLongStateOf
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.rememberCoroutineScope
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.draw.clip
import androidx.compose.ui.geometry.Offset
import androidx.compose.ui.graphics.Brush
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.graphics.asImageBitmap
import androidx.compose.ui.input.pointer.pointerInput
import androidx.compose.ui.layout.ContentScale
import androidx.compose.ui.platform.LocalContext
import androidx.compose.ui.platform.testTag
import androidx.compose.ui.text.TextStyle
import androidx.compose.ui.text.drawText
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.text.rememberTextMeasurer
import androidx.compose.ui.unit.dp
import androidx.compose.ui.unit.sp
import androidx.core.content.ContextCompat
import com.hachihi.networkscanner.ui.components.EmptyStatePanel
import com.hachihi.networkscanner.ui.components.KpiCard
import com.hachihi.networkscanner.ui.components.PanelCard
import com.hachihi.networkscanner.ui.components.RssiSparkline
import com.hachihi.networkscanner.ui.components.SectionHeader
import com.hachihi.networkscanner.ui.components.StatusPill
import com.hachihi.networkscanner.ui.theme.AppColors
import com.hachihi.networkscanner.ui.theme.JetBrainsMonoFamily
import com.hachihi.networkscanner.ui.viewmodel.MainUiState
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.delay
import kotlinx.coroutines.launch
import kotlinx.coroutines.withContext
import java.io.File

@Composable
fun WifiMeterScreen(
    state: MainUiState,
    onScanNearby: () -> Unit,
    onLogSample: (String, Float, Float) -> Unit,
    onClearSamples: () -> Unit,
    onFloorplanSelected: (String) -> Unit
) {
    val en = state.isEn
    val ctx = LocalContext.current
    val scope = rememberCoroutineScope()
    val textMeasurer = rememberTextMeasurer()

    var sampleLabel by remember { mutableStateOf("") }
    var permissionDenied by remember { mutableStateOf(false) }
    var nowMs by remember { mutableLongStateOf(System.currentTimeMillis()) }

    // Keep Android 4 scans / 2 min throttling countdown live
    val recentScans = remember(state.wifiScanTimestamps, nowMs) {
        state.wifiScanTimestamps.filter { nowMs - it < 120_000L }
    }
    val remainingScans = (4 - recentScans.size).coerceAtLeast(0)
    val nextResetSec = remember(recentScans, nowMs) {
        if (remainingScans > 0 || recentScans.isEmpty()) 0
        else ((120_000L - (nowMs - recentScans.min())) / 1000L).toInt().coerceAtLeast(1)
    }

    LaunchedEffect(state.wifiScanTimestamps) {
        while (state.wifiScanTimestamps.any { System.currentTimeMillis() - it < 120_000L }) {
            nowMs = System.currentTimeMillis()
            delay(1000L)
        }
        nowMs = System.currentTimeMillis()
    }

    // Load persisted floorplan bitmap if present
    val floorplanBitmap = remember(state.wifiFloorplanUri) {
        if (state.wifiFloorplanUri.isBlank()) null
        else runCatching {
            val f = File(state.wifiFloorplanUri)
            if (f.exists()) BitmapFactory.decodeFile(f.absolutePath)?.asImageBitmap() else null
        }.getOrNull()
    }

    val photoPicker = rememberLauncherForActivityResult(
        ActivityResultContracts.PickVisualMedia()
    ) { uri ->
        if (uri != null) {
            scope.launch {
                val savedPath = withContext(Dispatchers.IO) {
                    runCatching {
                        val dest = File(ctx.filesDir, "wifi_floorplan.img")
                        ctx.contentResolver.openInputStream(uri)?.use { input ->
                            dest.outputStream().use { out -> input.copyTo(out) }
                        }
                        dest.absolutePath
                    }.getOrNull()
                }
                if (savedPath != null) onFloorplanSelected(savedPath)
            }
        }
    }

    val permissionLauncher = rememberLauncherForActivityResult(
        ActivityResultContracts.RequestMultiplePermissions()
    ) { results ->
        val fineGranted = results[Manifest.permission.ACCESS_FINE_LOCATION] == true
        val nearbyGranted = if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.TIRAMISU) {
            results[Manifest.permission.NEARBY_WIFI_DEVICES] == true
        } else true
        permissionDenied = !(fineGranted || nearbyGranted)
        if (!permissionDenied) onScanNearby()
    }

    fun triggerScanWithPermission() {
        val needed = buildList {
            if (ContextCompat.checkSelfPermission(ctx, Manifest.permission.ACCESS_FINE_LOCATION) != PackageManager.PERMISSION_GRANTED) {
                add(Manifest.permission.ACCESS_FINE_LOCATION)
            }
            if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.TIRAMISU &&
                ContextCompat.checkSelfPermission(ctx, Manifest.permission.NEARBY_WIFI_DEVICES) != PackageManager.PERMISSION_GRANTED
            ) {
                add(Manifest.permission.NEARBY_WIFI_DEVICES)
            }
        }
        if (needed.isEmpty()) {
            permissionDenied = false
            onScanNearby()
        } else {
            permissionLauncher.launch(needed.toTypedArray())
        }
    }

    val wifi = state.wifiInfo

    LazyColumn(
        modifier = Modifier.fillMaxSize(),
        contentPadding = PaddingValues(16.dp),
        verticalArrangement = Arrangement.spacedBy(10.dp)
    ) {
        item {
            Row(modifier = Modifier.fillMaxWidth(), horizontalArrangement = Arrangement.spacedBy(10.dp)) {
                KpiCard(
                    title = if (en) "Signal (RSSI)" else "Cường độ (RSSI)",
                    value = if (wifi.rssi < 0) "${wifi.rssi}" else "--",
                    unit = "dBm",
                    subtitle = wifi.ssid.ifBlank { if (en) "Not connected" else "Chưa kết nối" },
                    tint = AppColors.forRssi(wifi.rssi),
                    modifier = Modifier.weight(1f)
                )
                KpiCard(
                    title = if (en) "Channel / Link" else "Kênh / Tốc độ",
                    value = if (wifi.channel > 0) "${wifi.channel}" else "--",
                    unit = if (wifi.band.isNotBlank()) "${wifi.band} GHz" else "",
                    subtitle = if (wifi.linkSpeedMbps > 0) "${wifi.linkSpeedMbps} Mbps" else "",
                    tint = AppColors.Accent,
                    modifier = Modifier.weight(1f)
                )
            }
        }

        item {
            PanelCard(modifier = Modifier.fillMaxWidth()) {
                Column {
                    Text(
                        if (en) "Live Signal Stability" else "Biểu đồ tín hiệu theo thời gian",
                        style = MaterialTheme.typography.titleMedium,
                        color = AppColors.TextBright
                    )
                    Spacer(Modifier.height(8.dp))
                    RssiSparkline(state.wifiRssiHistory)
                }
            }
        }

        item {
            Column(verticalArrangement = Arrangement.spacedBy(4.dp)) {
                Button(
                    onClick = { triggerScanWithPermission() },
                    colors = ButtonDefaults.buttonColors(containerColor = AppColors.Blue, contentColor = AppColors.TextBright),
                    modifier = Modifier.fillMaxWidth().height(48.dp).testTag("wifi_scan_button")
                ) {
                    Icon(Icons.Outlined.Refresh, contentDescription = null)
                    Spacer(Modifier.width(8.dp))
                    Text(
                        if (state.isScanningWifi) {
                            if (en) "Scanning nearby WiFi..." else "Đang quét WiFi xung quanh..."
                        } else {
                            if (en) "Scan Nearby WiFi & Channel Advice" else "Quét WiFi & gợi ý kênh ít nhiễu"
                        }
                    )
                }
                Text(
                    if (remainingScans > 0) {
                        if (en) "Android Wi-Fi scan quota: $remainingScans/4 left per 2 min."
                        else "Giới hạn quét Wi-Fi Android: còn $remainingScans/4 lượt mỗi 2 phút."
                    } else {
                        if (en) "Throttled by Android (4/2 min). Fresh scan available in ${nextResetSec}s."
                        else "Android đang tạm giới hạn (4 lượt/2 phút). Quét mới sau ${nextResetSec}s."
                    },
                    style = MaterialTheme.typography.labelSmall,
                    color = if (remainingScans > 0) AppColors.Dim else AppColors.Amber
                )
            }
        }

        if (permissionDenied) {
            item {
                PanelCard(modifier = Modifier.fillMaxWidth(), borderColor = AppColors.Amber) {
                    Text(
                        if (en) "Location / Nearby Wi-Fi permission is required by Android to read nearby APs and SSID names."
                        else "Android yêu cầu quyền Vị trí / Thiết bị Wi-Fi gần đây để quét các AP và hiển thị tên mạng (SSID).",
                        style = MaterialTheme.typography.bodySmall,
                        color = AppColors.Amber
                    )
                }
            }
        }

        if (state.channelAdvice.summary.isNotBlank()) {
            item {
                PanelCard(modifier = Modifier.fillMaxWidth(), borderColor = AppColors.Accent.copy(alpha = 0.55f)) {
                    Column(verticalArrangement = Arrangement.spacedBy(4.dp)) {
                        Text(
                            if (en) "Channel Advisor" else "Gợi ý tối ưu kênh WiFi",
                            style = MaterialTheme.typography.titleSmall,
                            color = AppColors.Accent
                        )
                        Text(state.channelAdvice.summary, style = MaterialTheme.typography.bodySmall, color = AppColors.TextBright)
                        if (state.channelAdvice.detail24.isNotBlank()) {
                            Text(state.channelAdvice.detail24, style = MaterialTheme.typography.labelSmall, color = AppColors.Muted)
                        }
                        if (state.channelAdvice.detail5.isNotBlank()) {
                            Text(state.channelAdvice.detail5, style = MaterialTheme.typography.labelSmall, color = AppColors.Muted)
                        }
                    }
                }
            }
        }

        // Interactive Floorplan Heatmap
        item {
            PanelCard(modifier = Modifier.fillMaxWidth()) {
                Column(verticalArrangement = Arrangement.spacedBy(8.dp)) {
                    Row(
                        modifier = Modifier.fillMaxWidth(),
                        horizontalArrangement = Arrangement.SpaceBetween,
                        verticalAlignment = Alignment.CenterVertically
                    ) {
                        Text(
                            if (en) "Floorplan Heatmap (${state.wifiSamples.size})" else "Bản đồ nhiệt WiFi (${state.wifiSamples.size})",
                            style = MaterialTheme.typography.titleSmall,
                            color = AppColors.TextBright
                        )
                        if (state.wifiSamples.isNotEmpty()) {
                            IconButton(onClick = onClearSamples) {
                                Icon(Icons.Outlined.DeleteOutline, contentDescription = "Clear", tint = AppColors.Dim)
                            }
                        }
                    }
                    Row(horizontalArrangement = Arrangement.spacedBy(8.dp), verticalAlignment = Alignment.CenterVertically) {
                        OutlinedButton(
                            onClick = {
                                photoPicker.launch(PickVisualMediaRequest(ActivityResultContracts.PickVisualMedia.ImageOnly))
                            },
                            modifier = Modifier.height(48.dp).testTag("wifi_pick_floorplan_button")
                        ) {
                            Icon(Icons.Outlined.Image, contentDescription = null)
                            Spacer(Modifier.width(6.dp))
                            Text(if (en) "Floorplan" else "Chọn mặt bằng")
                        }
                        if (floorplanBitmap != null) {
                            OutlinedButton(
                                onClick = { onFloorplanSelected("") },
                                modifier = Modifier.height(48.dp)
                            ) {
                                Text(if (en) "Blank Grid" else "Lưới trống")
                            }
                        }
                    }
                    OutlinedTextField(
                        value = sampleLabel,
                        onValueChange = { sampleLabel = it },
                        placeholder = { Text(if (en) "Zone label (then tap map below)..." else "Tên phòng/khu vực (rồi chạm lên bản đồ)...") },
                        singleLine = true,
                        modifier = Modifier.fillMaxWidth(),
                        trailingIcon = {
                            IconButton(
                                onClick = {
                                    onLogSample(sampleLabel.trim(), -1f, -1f)
                                    sampleLabel = ""
                                }
                            ) {
                                Icon(Icons.Outlined.AddLocationAlt, contentDescription = "Log current spot", tint = AppColors.Accent)
                            }
                        }
                    )

                    val pinnedSamples = remember(state.wifiSamples) {
                        state.wifiSamples.filter { it.x in 0f..1f && it.y in 0f..1f }
                    }
                    Box(
                        modifier = Modifier
                            .fillMaxWidth()
                            .height(220.dp)
                            .clip(RoundedCornerShape(12.dp))
                            .background(AppColors.BgDeep)
                            .pointerInput(sampleLabel, state.wifiInfo.rssi) {
                                detectTapGestures { offset ->
                                    val nx = (offset.x / size.width.toFloat()).coerceIn(0f, 1f)
                                    val ny = (offset.y / size.height.toFloat()).coerceIn(0f, 1f)
                                    onLogSample(sampleLabel.trim(), nx, ny)
                                    sampleLabel = ""
                                }
                            }
                    ) {
                        if (floorplanBitmap != null) {
                            Image(
                                bitmap = floorplanBitmap,
                                contentDescription = if (en) "Floorplan" else "Sơ đồ mặt bằng",
                                contentScale = ContentScale.Crop,
                                modifier = Modifier.fillMaxSize()
                            )
                        }
                        Canvas(modifier = Modifier.fillMaxSize()) {
                            // Draw subtle blueprint grid when no image
                            if (floorplanBitmap == null) {
                                val grid = AppColors.Border.copy(alpha = 0.45f)
                                for (i in 1..5) {
                                    val gx = size.width * i / 6f
                                    drawLine(grid, Offset(gx, 0f), Offset(gx, size.height), 1f)
                                }
                                for (j in 1..3) {
                                    val gy = size.height * j / 4f
                                    drawLine(grid, Offset(0f, gy), Offset(size.width, gy), 1f)
                                }
                            }
                            pinnedSamples.forEach { sp ->
                                val px = sp.x * size.width
                                val py = sp.y * size.height
                                val color = AppColors.forRssi(sp.rssi)
                                drawCircle(
                                    brush = Brush.radialGradient(
                                        colors = listOf(color.copy(alpha = 0.55f), Color.Transparent),
                                        center = Offset(px, py),
                                        radius = 44.dp.toPx()
                                    ),
                                    radius = 44.dp.toPx(),
                                    center = Offset(px, py)
                                )
                                drawCircle(color = color, radius = 6.dp.toPx(), center = Offset(px, py))
                                val lbl = textMeasurer.measure(
                                    text = "${sp.rssi}",
                                    style = TextStyle(
                                        fontFamily = JetBrainsMonoFamily,
                                        fontSize = 9.sp,
                                        fontWeight = FontWeight.Bold,
                                        color = Color.White
                                    )
                                )
                                drawText(lbl, topLeft = Offset(px - lbl.size.width / 2f, py - 18.dp.toPx()))
                            }
                        }
                        if (pinnedSamples.isEmpty()) {
                            Text(
                                text = if (en) "Tap anywhere to pin live RSSI" else "Chạm vào bất kỳ vị trí nào để ghim dBm",
                                style = MaterialTheme.typography.labelSmall,
                                color = AppColors.Muted,
                                modifier = Modifier.align(Alignment.Center)
                            )
                        }
                    }

                    state.wifiSamples.reversed().take(5).forEach { sample ->
                        Row(
                            modifier = Modifier.fillMaxWidth(),
                            horizontalArrangement = Arrangement.SpaceBetween
                        ) {
                            Text("${sample.label} · ${sample.time}", style = MaterialTheme.typography.bodySmall, color = AppColors.Text)
                            Text(
                                "${sample.rssi} dBm (Ch ${sample.channel})",
                                style = MaterialTheme.typography.bodySmall.copy(fontFamily = JetBrainsMonoFamily),
                                color = AppColors.forRssi(sample.rssi)
                            )
                        }
                    }
                }
            }
        }

        item {
            SectionHeader(title = if (en) "Nearby Access Points (${state.nearbyAps.size})" else "Mạng WiFi xung quanh (${state.nearbyAps.size})")
        }
        if (state.nearbyAps.isEmpty()) {
            item {
                EmptyStatePanel(
                    icon = Icons.Outlined.Wifi,
                    title = if (en) "No scan results yet" else "Chưa có dữ liệu quét",
                    message = if (en) "Tap Scan Nearby WiFi above to detect access points and interference."
                    else "Bấm Quét WiFi ở trên để xem các AP xung quanh và mức độ chồng lấn kênh."
                )
            }
        } else {
            items(state.nearbyAps, key = { it.bssid + it.channel }) { ap ->
                val color = AppColors.forRssi(ap.rssi)
                PanelCard(
                    modifier = Modifier.fillMaxWidth(),
                    borderColor = if (ap.connected) AppColors.Good else AppColors.Border
                ) {
                    Row(
                        modifier = Modifier.fillMaxWidth(),
                        horizontalArrangement = Arrangement.SpaceBetween,
                        verticalAlignment = Alignment.CenterVertically
                    ) {
                        Column(modifier = Modifier.weight(1f)) {
                            Row(horizontalArrangement = Arrangement.spacedBy(6.dp), verticalAlignment = Alignment.CenterVertically) {
                                Text(ap.ssid, style = MaterialTheme.typography.titleSmall, color = AppColors.TextBright)
                                if (ap.connected) StatusPill(if (en) "CONNECTED" else "ĐANG DÙNG", AppColors.Good)
                            }
                            Text(
                                "Ch ${ap.channel} (${ap.band} GHz) · ${ap.security} · ${ap.bssid}",
                                style = MaterialTheme.typography.labelSmall.copy(fontFamily = JetBrainsMonoFamily),
                                color = AppColors.Muted
                            )
                        }
                        Text(
                            "${ap.rssi} dBm",
                            style = MaterialTheme.typography.titleSmall.copy(fontFamily = JetBrainsMonoFamily),
                            color = color
                        )
                    }
                }
            }
        }
        item { Spacer(Modifier.height(16.dp)) }
    }
}
