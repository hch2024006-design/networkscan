package com.hachihi.networkscanner.ui.screens

import android.graphics.Bitmap
import android.graphics.Paint
import android.graphics.Typeface
import androidx.compose.foundation.Canvas
import androidx.compose.foundation.background
import androidx.compose.foundation.gestures.detectDragGestures
import androidx.compose.foundation.gestures.detectTapGestures
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.BoxWithConstraints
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
import androidx.compose.foundation.layout.size
import androidx.compose.foundation.layout.width
import androidx.compose.foundation.lazy.LazyColumn
import androidx.compose.foundation.lazy.items
import androidx.compose.foundation.shape.RoundedCornerShape
import androidx.compose.material.icons.Icons
import androidx.compose.material.icons.outlined.Download
import androidx.compose.material.icons.outlined.Hub
import androidx.compose.material.icons.outlined.RestartAlt
import androidx.compose.material3.FilterChip
import androidx.compose.material3.Icon
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.OutlinedButton
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateMapOf
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.draw.clip
import androidx.compose.ui.geometry.Offset
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.graphics.drawscope.Stroke
import androidx.compose.ui.graphics.toArgb
import androidx.compose.ui.input.pointer.pointerInput
import androidx.compose.ui.platform.LocalContext
import androidx.compose.ui.platform.testTag
import androidx.compose.ui.text.TextStyle
import androidx.compose.ui.text.drawText
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.text.rememberTextMeasurer
import androidx.compose.ui.unit.dp
import androidx.compose.ui.unit.sp
import com.hachihi.networkscanner.core.ReportExporter
import com.hachihi.networkscanner.model.DeviceInfo
import com.hachihi.networkscanner.ui.components.DeviceRowCard
import com.hachihi.networkscanner.ui.components.EmptyStatePanel
import com.hachihi.networkscanner.ui.components.PanelCard
import com.hachihi.networkscanner.ui.components.deviceTintFor
import com.hachihi.networkscanner.ui.theme.AppColors
import com.hachihi.networkscanner.ui.theme.JetBrainsMonoFamily
import com.hachihi.networkscanner.ui.viewmodel.MainUiState
import kotlin.math.PI
import kotlin.math.cos
import kotlin.math.hypot
import kotlin.math.min
import kotlin.math.sin

@OptIn(ExperimentalLayoutApi::class)
@Composable
fun TopologyScreen(
    state: MainUiState,
    onSelectDevice: (DeviceInfo) -> Unit,
    onLayoutChange: (String) -> Unit,
    onNodeMoved: (String, Float, Float) -> Unit,
    onResetLayout: () -> Unit
) {
    val en = state.isEn
    val ctx = LocalContext.current
    val textMeasurer = rememberTextMeasurer()
    val dragOverrides = remember { mutableStateMapOf<String, Offset>() }
    var draggingIp by remember { mutableStateOf<String?>(null) }

    LazyColumn(
        modifier = Modifier.fillMaxSize(),
        contentPadding = PaddingValues(16.dp),
        verticalArrangement = Arrangement.spacedBy(12.dp)
    ) {
        if (state.devices.isEmpty()) {
            item {
                EmptyStatePanel(
                    icon = Icons.Outlined.Hub,
                    title = if (en) "No topology map yet" else "Chưa có sơ đồ mạng",
                    message = if (en) "Run a LAN scan to visualize the gateway and connected devices."
                    else "Hãy quét mạng LAN để vẽ sơ đồ kết nối từ router tới các thiết bị."
                )
            }
        } else {
            item {
                val gateway = state.devices.firstOrNull { it.isGateway }
                    ?: state.devices.firstOrNull { it.ipAddress == state.gatewayIp }
                    ?: state.devices.first()
                val others = state.devices.filter { it.ipAddress != gateway.ipAddress }.take(20)
                val allNodes = listOf(gateway) + others

                fun defaultNormPos(dev: DeviceInfo, layout: String): Pair<Float, Float> {
                    if (dev.ipAddress == gateway.ipAddress) {
                        return when (layout) {
                            "vertical" -> 0.5f to 0.16f
                            "horizontal" -> 0.15f to 0.5f
                            else -> 0.5f to 0.5f
                        }
                    }
                    val idx = others.indexOfFirst { it.ipAddress == dev.ipAddress }.coerceAtLeast(0)
                    val total = others.size.coerceAtLeast(1)
                    return when (layout) {
                        "vertical" -> {
                            val row = idx / 5
                            val col = idx % 5
                            val inRow = min(5, total - row * 5)
                            val x = (col + 1f) / (inRow + 1f)
                            val rows = ((total - 1) / 5) + 1
                            val y = 0.42f + (row.toFloat() / rows.coerceAtLeast(1)) * 0.46f
                            x to y
                        }
                        "horizontal" -> {
                            val col = idx / 5
                            val row = idx % 5
                            val inCol = min(5, total - col * 5)
                            val cols = ((total - 1) / 5) + 1
                            val x = 0.40f + (col.toFloat() / cols.coerceAtLeast(1)) * 0.48f
                            val y = (row + 1f) / (inCol + 1f)
                            x to y
                        }
                        else -> {
                            val angle = -PI / 2.0 + (2.0 * PI * idx / total)
                            val rx = 0.36f
                            val ry = 0.36f
                            (0.5f + rx * cos(angle).toFloat()) to (0.5f + ry * sin(angle).toFloat())
                        }
                    }
                }

                fun resolvedNorm(dev: DeviceInfo): Pair<Float, Float> {
                    dragOverrides[dev.ipAddress]?.let { return it.x to it.y }
                    state.topologyPositions[dev.ipAddress]?.let { return it }
                    return defaultNormPos(dev, state.topologyLayout)
                }

                PanelCard(modifier = Modifier.fillMaxWidth()) {
                    Column(verticalArrangement = Arrangement.spacedBy(8.dp)) {
                        Text(
                            text = if (en) "Network Topology (${state.devices.size} nodes)" else "Sơ đồ mạng (${state.devices.size} thiết bị)",
                            style = MaterialTheme.typography.titleMedium,
                            color = AppColors.TextBright
                        )
                        Text(
                            text = if (en) "Drag any node to rearrange · Tap to inspect & WOL"
                            else "Kéo thả nút để sắp xếp · Chạm để xem chi tiết / WOL",
                            style = MaterialTheme.typography.bodySmall,
                            color = AppColors.Muted
                        )

                        // Layout switcher
                        FlowRow(
                            horizontalArrangement = Arrangement.spacedBy(8.dp),
                            verticalArrangement = Arrangement.spacedBy(4.dp)
                        ) {
                            listOf(
                                "radial" to (if (en) "Radial" else "Tỏa tròn"),
                                "vertical" to (if (en) "Top-Down" else "Trên → Dưới"),
                                "horizontal" to (if (en) "Left-Right" else "Trái → Phải")
                            ).forEach { (key, label) ->
                                FilterChip(
                                    selected = state.topologyLayout == key,
                                    onClick = {
                                        dragOverrides.clear()
                                        onLayoutChange(key)
                                    },
                                    label = { Text(label) }
                                )
                            }
                        }

                        BoxWithConstraints(
                            modifier = Modifier
                                .fillMaxWidth()
                                .height(360.dp)
                                .clip(RoundedCornerShape(12.dp))
                                .background(AppColors.BgDeep)
                        ) {
                            val wPx = constraints.maxWidth.toFloat().coerceAtLeast(1f)
                            val hPx = constraints.maxHeight.toFloat().coerceAtLeast(1f)

                            Canvas(
                                modifier = Modifier
                                    .fillMaxSize()
                                    .pointerInput(allNodes, state.topologyLayout, state.topologyPositions) {
                                        detectTapGestures { tap ->
                                            val hit = allNodes.firstOrNull { dev ->
                                                val (nx, ny) = resolvedNorm(dev)
                                                hypot(tap.x - nx * wPx, tap.y - ny * hPx) <= 28.dp.toPx()
                                            }
                                            if (hit != null) onSelectDevice(hit)
                                        }
                                    }
                                    .pointerInput(allNodes, state.topologyLayout, state.topologyPositions) {
                                        detectDragGestures(
                                            onDragStart = { start ->
                                                val hit = allNodes.firstOrNull { dev ->
                                                    val (nx, ny) = resolvedNorm(dev)
                                                    hypot(start.x - nx * wPx, start.y - ny * hPx) <= 32.dp.toPx()
                                                }
                                                draggingIp = hit?.ipAddress
                                                if (hit != null) {
                                                    val (nx, ny) = resolvedNorm(hit)
                                                    dragOverrides[hit.ipAddress] = Offset(nx, ny)
                                                }
                                            },
                                            onDrag = { change, dragAmount ->
                                                val ip = draggingIp ?: return@detectDragGestures
                                                change.consume()
                                                val current = dragOverrides[ip] ?: return@detectDragGestures
                                                val next = Offset(
                                                    (current.x + dragAmount.x / wPx).coerceIn(0.06f, 0.94f),
                                                    (current.y + dragAmount.y / hPx).coerceIn(0.08f, 0.92f)
                                                )
                                                dragOverrides[ip] = next
                                            },
                                            onDragEnd = {
                                                val ip = draggingIp
                                                val pos = ip?.let { dragOverrides[it] }
                                                if (ip != null && pos != null) {
                                                    onNodeMoved(ip, pos.x, pos.y)
                                                }
                                                draggingIp = null
                                            },
                                            onDragCancel = {
                                                draggingIp?.let { dragOverrides.remove(it) }
                                                draggingIp = null
                                            }
                                        )
                                    }
                            ) {
                                val (gwNx, gwNy) = resolvedNorm(gateway)
                                val gwPos = Offset(gwNx * size.width, gwNy * size.height)

                                // Faint grid
                                val gridColor = AppColors.Border.copy(alpha = 0.25f)
                                for (i in 1..4) {
                                    val gx = size.width * i / 5f
                                    val gy = size.height * i / 5f
                                    drawLine(gridColor, Offset(gx, 0f), Offset(gx, size.height), 1f)
                                    drawLine(gridColor, Offset(0f, gy), Offset(size.width, gy), 1f)
                                }

                                // Edges
                                others.forEach { dev ->
                                    val (nx, ny) = resolvedNorm(dev)
                                    val p = Offset(nx * size.width, ny * size.height)
                                    drawLine(
                                        color = deviceTintFor(dev).copy(alpha = 0.55f),
                                        start = gwPos,
                                        end = p,
                                        strokeWidth = 1.6.dp.toPx()
                                    )
                                }

                                // Leaf nodes
                                others.forEach { dev ->
                                    val (nx, ny) = resolvedNorm(dev)
                                    val pos = Offset(nx * size.width, ny * size.height)
                                    val tint = deviceTintFor(dev)
                                    val isDragging = draggingIp == dev.ipAddress
                                    val nodeRadius = if (isDragging) 18.dp.toPx() else 15.dp.toPx()
                                    drawCircle(color = AppColors.BgDeep, radius = nodeRadius, center = pos)
                                    drawCircle(color = tint, radius = nodeRadius, center = pos, style = Stroke(2.dp.toPx()))
                                    drawCircle(color = tint.copy(alpha = 0.25f), radius = nodeRadius - 4.dp.toPx(), center = pos)
                                    val lastOctet = dev.ipAddress.substringAfterLast('.')
                                    val label = textMeasurer.measure(
                                        text = ".$lastOctet",
                                        style = TextStyle(
                                            fontFamily = JetBrainsMonoFamily,
                                            fontSize = 9.sp,
                                            fontWeight = FontWeight.Bold,
                                            color = AppColors.TextBright
                                        )
                                    )
                                    drawText(
                                        textLayoutResult = label,
                                        topLeft = Offset(pos.x - label.size.width / 2f, pos.y - label.size.height / 2f)
                                    )
                                }

                                // Gateway root node
                                drawCircle(color = AppColors.Good.copy(alpha = 0.22f), radius = 32.dp.toPx(), center = gwPos)
                                drawCircle(color = AppColors.BgDeep, radius = 23.dp.toPx(), center = gwPos)
                                drawCircle(color = AppColors.Good, radius = 23.dp.toPx(), center = gwPos, style = Stroke(3.dp.toPx()))
                                val gwLabel = textMeasurer.measure(
                                    text = "GW",
                                    style = TextStyle(
                                        fontFamily = JetBrainsMonoFamily,
                                        fontSize = 11.sp,
                                        fontWeight = FontWeight.Bold,
                                        color = AppColors.Good
                                    )
                                )
                                drawText(
                                    gwLabel,
                                    topLeft = Offset(gwPos.x - gwLabel.size.width / 2f, gwPos.y - gwLabel.size.height / 2f)
                                )
                            }
                        }

                        Row(
                            modifier = Modifier.fillMaxWidth(),
                            horizontalArrangement = Arrangement.spacedBy(8.dp)
                        ) {
                            OutlinedButton(
                                onClick = {
                                    dragOverrides.clear()
                                    onResetLayout()
                                },
                                modifier = Modifier
                                    .weight(1f)
                                    .height(48.dp)
                                    .testTag("topo_reset_button")
                            ) {
                                Icon(Icons.Outlined.RestartAlt, contentDescription = null)
                                Spacer(Modifier.width(6.dp))
                                Text(if (en) "Reset Layout" else "Đặt lại")
                            }
                            OutlinedButton(
                                onClick = {
                                    val bmp = renderTopologyBitmap(
                                        gateway = gateway,
                                        others = others,
                                        normPosOf = { resolvedNorm(it) },
                                        title = "Hachihi Topology (${state.subnetInput})"
                                    )
                                    ReportExporter.saveAndShareBitmapPng(
                                        context = ctx,
                                        bitmap = bmp,
                                        prefix = "Hachihi_Topology",
                                        chooserTitle = if (en) "Share Topology PNG" else "Chia sẻ sơ đồ PNG"
                                    )
                                },
                                modifier = Modifier
                                    .weight(1f)
                                    .height(48.dp)
                                    .testTag("topo_export_png_button")
                            ) {
                                Icon(Icons.Outlined.Download, contentDescription = null)
                                Spacer(Modifier.width(6.dp))
                                Text(if (en) "Export PNG" else "Xuất PNG")
                            }
                        }

                        Row(
                            modifier = Modifier.fillMaxWidth(),
                            horizontalArrangement = Arrangement.SpaceEvenly
                        ) {
                            TopoLegend("Gateway", AppColors.Good)
                            TopoLegend("PC / Mac", AppColors.Accent)
                            TopoLegend("Camera", AppColors.Amber)
                            TopoLegend("NAS / Srv", AppColors.Purple)
                        }
                    }
                }
            }

            items(state.devices, key = { it.ipAddress + "|topo" }) { dev ->
                DeviceRowCard(device = dev, onClick = { onSelectDevice(dev) })
            }
        }
        item { Spacer(Modifier.height(16.dp)) }
    }
}

private fun renderTopologyBitmap(
    gateway: DeviceInfo,
    others: List<DeviceInfo>,
    normPosOf: (DeviceInfo) -> Pair<Float, Float>,
    title: String
): Bitmap {
    val w = 1280
    val h = 840
    val bmp = Bitmap.createBitmap(w, h, Bitmap.Config.ARGB_8888)
    val c = android.graphics.Canvas(bmp)
    c.drawColor(android.graphics.Color.rgb(11, 17, 32))

    val titlePaint = Paint(Paint.ANTI_ALIAS_FLAG).apply {
        color = android.graphics.Color.rgb(248, 250, 252)
        textSize = 30f
        typeface = Typeface.create(Typeface.DEFAULT, Typeface.BOLD)
    }
    c.drawText(title, 36f, 52f, titlePaint)

    val padTop = 80f
    val drawH = h - padTop - 40f
    val drawW = w - 80f
    val (gx, gy) = normPosOf(gateway)
    val gwX = 40f + gx * drawW
    val gwY = padTop + gy * drawH

    val edgePaint = Paint(Paint.ANTI_ALIAS_FLAG).apply {
        strokeWidth = 3f
        alpha = 160
    }
    val fillPaint = Paint(Paint.ANTI_ALIAS_FLAG)
    val strokePaint = Paint(Paint.ANTI_ALIAS_FLAG).apply {
        style = Paint.Style.STROKE
        strokeWidth = 4f
    }
    val textPaint = Paint(Paint.ANTI_ALIAS_FLAG).apply {
        color = android.graphics.Color.rgb(248, 250, 252)
        textSize = 18f
        textAlign = Paint.Align.CENTER
        typeface = Typeface.create(Typeface.MONOSPACE, Typeface.BOLD)
    }

    others.forEach { dev ->
        val (nx, ny) = normPosOf(dev)
        val px = 40f + nx * drawW
        val py = padTop + ny * drawH
        edgePaint.color = deviceTintFor(dev).toArgb()
        edgePaint.alpha = 150
        c.drawLine(gwX, gwY, px, py, edgePaint)
    }

    others.forEach { dev ->
        val (nx, ny) = normPosOf(dev)
        val px = 40f + nx * drawW
        val py = padTop + ny * drawH
        val tint = deviceTintFor(dev).toArgb()
        fillPaint.color = android.graphics.Color.rgb(15, 23, 42)
        c.drawCircle(px, py, 30f, fillPaint)
        strokePaint.color = tint
        c.drawCircle(px, py, 30f, strokePaint)
        c.drawText(".${dev.ipAddress.substringAfterLast('.')}", px, py + 6f, textPaint)
    }

    fillPaint.color = android.graphics.Color.rgb(15, 23, 42)
    c.drawCircle(gwX, gwY, 44f, fillPaint)
    strokePaint.color = AppColors.Good.toArgb()
    c.drawCircle(gwX, gwY, 44f, strokePaint)
    textPaint.textSize = 24f
    textPaint.color = AppColors.Good.toArgb()
    c.drawText("GW", gwX, gwY + 8f, textPaint)
    return bmp
}

@Composable
private fun TopoLegend(label: String, color: Color) {
    Row(verticalAlignment = Alignment.CenterVertically) {
        Canvas(modifier = Modifier.size(8.dp)) { drawCircle(color) }
        Spacer(Modifier.width(4.dp))
        Text(label, style = MaterialTheme.typography.labelSmall, color = AppColors.Muted)
    }
}
