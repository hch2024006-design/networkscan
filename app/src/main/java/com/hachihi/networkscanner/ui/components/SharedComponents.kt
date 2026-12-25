package com.hachihi.networkscanner.ui.components

import androidx.compose.foundation.BorderStroke
import androidx.compose.foundation.background
import androidx.compose.foundation.border
import androidx.compose.foundation.clickable
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.Spacer
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.height
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.size
import androidx.compose.foundation.layout.width
import androidx.compose.foundation.shape.CircleShape
import androidx.compose.foundation.shape.RoundedCornerShape
import androidx.compose.material.icons.Icons
import androidx.compose.material.icons.outlined.CameraAlt
import androidx.compose.material.icons.outlined.Computer
import androidx.compose.material.icons.outlined.DevicesOther
import androidx.compose.material.icons.outlined.Print
import androidx.compose.material.icons.outlined.Router
import androidx.compose.material.icons.outlined.Smartphone
import androidx.compose.material.icons.outlined.Storage
import androidx.compose.material.icons.outlined.Tv
import androidx.compose.material3.Icon
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.Surface
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.draw.clip
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.graphics.vector.ImageVector
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.text.style.TextOverflow
import androidx.compose.ui.unit.dp
import androidx.compose.ui.unit.sp
import com.hachihi.networkscanner.core.DeviceClassifier
import com.hachihi.networkscanner.model.DeviceInfo
import com.hachihi.networkscanner.ui.theme.AppColors
import com.hachihi.networkscanner.ui.theme.JetBrainsMonoFamily

@Composable
fun PanelCard(
    modifier: Modifier = Modifier,
    borderColor: Color = AppColors.Border,
    backgroundColor: Color = AppColors.Panel,
    onClick: (() -> Unit)? = null,
    content: @Composable () -> Unit
) {
    val shape = RoundedCornerShape(14.dp)
    val base = modifier
        .clip(shape)
        .background(backgroundColor)
        .border(BorderStroke(1.dp, borderColor), shape)
        .let { if (onClick != null) it.clickable(onClick = onClick) else it }
    Box(modifier = base.padding(14.dp)) {
        content()
    }
}

@Composable
fun KpiCard(
    title: String,
    value: String,
    unit: String,
    subtitle: String,
    tint: Color,
    modifier: Modifier = Modifier,
    onClick: (() -> Unit)? = null
) {
    PanelCard(modifier = modifier, onClick = onClick) {
        Column(modifier = Modifier.fillMaxWidth()) {
            Row(verticalAlignment = Alignment.CenterVertically) {
                Box(
                    modifier = Modifier
                        .width(4.dp)
                        .height(14.dp)
                        .clip(RoundedCornerShape(2.dp))
                        .background(tint)
                )
                Spacer(Modifier.width(8.dp))
                Text(
                    text = title.uppercase(),
                    style = MaterialTheme.typography.labelSmall,
                    color = AppColors.Muted,
                    maxLines = 1,
                    overflow = TextOverflow.Ellipsis
                )
            }
            Spacer(Modifier.height(8.dp))
            Row(verticalAlignment = Alignment.Bottom) {
                Text(
                    text = value,
                    style = MaterialTheme.typography.headlineSmall.copy(
                        fontFamily = JetBrainsMonoFamily,
                        fontWeight = FontWeight.Bold
                    ),
                    color = AppColors.TextBright,
                    maxLines = 1
                )
                if (unit.isNotBlank()) {
                    Spacer(Modifier.width(4.dp))
                    Text(
                        text = unit,
                        style = MaterialTheme.typography.bodySmall,
                        color = AppColors.Muted,
                        modifier = Modifier.padding(bottom = 3.dp)
                    )
                }
            }
            if (subtitle.isNotBlank()) {
                Spacer(Modifier.height(4.dp))
                Text(
                    text = subtitle,
                    style = MaterialTheme.typography.bodySmall,
                    color = AppColors.Muted,
                    maxLines = 1,
                    overflow = TextOverflow.Ellipsis
                )
            }
        }
    }
}

@Composable
fun HealthStatusBanner(
    title: String,
    detail: String,
    tint: Color,
    modifier: Modifier = Modifier
) {
    Surface(
        modifier = modifier.fillMaxWidth(),
        shape = RoundedCornerShape(14.dp),
        color = tint.copy(alpha = 0.14f),
        border = BorderStroke(1.dp, tint.copy(alpha = 0.45f))
    ) {
        Row(
            modifier = Modifier
                .fillMaxWidth()
                .padding(horizontal = 16.dp, vertical = 14.dp),
            verticalAlignment = Alignment.CenterVertically
        ) {
            Box(contentAlignment = Alignment.Center) {
                Box(
                    modifier = Modifier
                        .size(28.dp)
                        .clip(CircleShape)
                        .background(tint.copy(alpha = 0.25f))
                )
                Box(
                    modifier = Modifier
                        .size(12.dp)
                        .clip(CircleShape)
                        .background(tint)
                )
            }
            Spacer(Modifier.width(14.dp))
            Column(modifier = Modifier.weight(1f)) {
                Text(
                    text = title,
                    style = MaterialTheme.typography.titleMedium,
                    color = AppColors.TextBright
                )
                Spacer(Modifier.height(2.dp))
                Text(
                    text = detail,
                    style = MaterialTheme.typography.bodySmall,
                    color = AppColors.Text.copy(alpha = 0.85f),
                    maxLines = 2,
                    overflow = TextOverflow.Ellipsis
                )
            }
        }
    }
}

@Composable
fun StatusPill(label: String, color: Color, modifier: Modifier = Modifier) {
    Box(
        modifier = modifier
            .clip(RoundedCornerShape(999.dp))
            .background(color.copy(alpha = 0.16f))
            .border(1.dp, color.copy(alpha = 0.45f), RoundedCornerShape(999.dp))
            .padding(horizontal = 8.dp, vertical = 3.dp)
    ) {
        Text(
            text = label,
            fontSize = 10.sp,
            fontWeight = FontWeight.SemiBold,
            color = color,
            maxLines = 1
        )
    }
}

fun deviceIconFor(device: DeviceInfo): ImageVector {
    val hay = "${device.deviceType} ${device.brand}".lowercase()
    return when {
        device.isGateway || "router" in hay || "gateway" in hay -> Icons.Outlined.Router
        device.isCamera -> Icons.Outlined.CameraAlt
        "nas" in hay || "synology" in hay || "qnap" in hay || "server" in hay -> Icons.Outlined.Storage
        "printer" in hay || "máy in" in hay -> Icons.Outlined.Print
        "tv" in hay -> Icons.Outlined.Tv
        "windows" in hay || "pc" in hay || "mac" in hay -> Icons.Outlined.Computer
        "android" in hay || "iphone" in hay || "điện thoại" in hay || "phone" in hay -> Icons.Outlined.Smartphone
        else -> Icons.Outlined.DevicesOther
    }
}

fun deviceTintFor(device: DeviceInfo): Color {
    return when {
        device.isGateway -> AppColors.Good
        device.isCamera -> AppColors.Amber
        device.deviceType.contains("NAS", true) || device.deviceType.contains("Server", true) -> AppColors.Purple
        device.deviceType.contains("Windows", true) || device.deviceType.contains("Mac", true) -> AppColors.Accent
        device.deviceType.contains("Android", true) || device.deviceType.contains("iPhone", true) -> AppColors.Teal
        else -> AppColors.Muted
    }
}

@Composable
fun DeviceRowCard(
    device: DeviceInfo,
    isRogue: Boolean = false,
    onClick: () -> Unit,
    modifier: Modifier = Modifier
) {
    val tint = if (isRogue) AppColors.Bad else deviceTintFor(device)
    val brandShown = DeviceClassifier.displayBrand(device.brand, device.macAddress)
    PanelCard(
        modifier = modifier.fillMaxWidth(),
        borderColor = if (isRogue) AppColors.Bad.copy(alpha = 0.7f) else AppColors.Border,
        onClick = onClick
    ) {
        Row(
            modifier = Modifier.fillMaxWidth(),
            verticalAlignment = Alignment.CenterVertically
        ) {
            Box(
                modifier = Modifier
                    .size(42.dp)
                    .clip(RoundedCornerShape(10.dp))
                    .background(tint.copy(alpha = 0.16f)),
                contentAlignment = Alignment.Center
            ) {
                Icon(
                    imageVector = deviceIconFor(device),
                    contentDescription = device.deviceType,
                    tint = tint,
                    modifier = Modifier.size(22.dp)
                )
            }
            Spacer(Modifier.width(12.dp))
            Column(modifier = Modifier.weight(1f)) {
                Row(
                    verticalAlignment = Alignment.CenterVertically,
                    horizontalArrangement = Arrangement.spacedBy(8.dp)
                ) {
                    Text(
                        text = device.ipAddress,
                        style = MaterialTheme.typography.titleMedium.copy(fontFamily = JetBrainsMonoFamily),
                        color = AppColors.TextBright
                    )
                    if (device.isGateway) {
                        StatusPill("GW", AppColors.Good)
                    } else if (isRogue) {
                        StatusPill("NEW", AppColors.Bad)
                    }
                }
                Spacer(Modifier.height(2.dp))
                val titleLine = listOfNotNull(
                    brandShown.takeIf { it != "Không rõ" },
                    device.hostname.takeIf { it != "Không xác định" }
                ).joinToString(" · ").ifBlank { device.deviceType }
                Text(
                    text = titleLine,
                    style = MaterialTheme.typography.bodySmall,
                    color = AppColors.Muted,
                    maxLines = 1,
                    overflow = TextOverflow.Ellipsis
                )
                if (device.macAddress != "Không rõ" || device.parsedPortNumbers.isNotEmpty()) {
                    Spacer(Modifier.height(3.dp))
                    val meta = buildString {
                        if (device.macAddress != "Không rõ") append(device.macAddress)
                        val ports = device.parsedPortNumbers
                        if (ports.isNotEmpty()) {
                            if (isNotEmpty()) append("  ·  ")
                            append("Ports: ${ports.take(5).joinToString(",")}")
                            if (ports.size > 5) append("+${ports.size - 5}")
                        }
                    }
                    Text(
                        text = meta,
                        style = MaterialTheme.typography.labelSmall.copy(fontFamily = JetBrainsMonoFamily),
                        color = AppColors.Dim,
                        maxLines = 1,
                        overflow = TextOverflow.Ellipsis
                    )
                }
            }
            Spacer(Modifier.width(8.dp))
            Column(horizontalAlignment = Alignment.End) {
                Box(
                    modifier = Modifier
                        .size(8.dp)
                        .clip(CircleShape)
                        .background(if (device.isOnline) AppColors.Good else AppColors.Dim)
                )
                Spacer(Modifier.height(6.dp))
                Text(
                    text = if (device.pingMs != "N/A" && device.pingMs != "--") "${device.pingMs} ms" else "—",
                    style = MaterialTheme.typography.labelSmall.copy(fontFamily = JetBrainsMonoFamily),
                    color = if (device.isOnline) AppColors.Accent else AppColors.Dim
                )
            }
        }
    }
}

@Composable
fun SectionHeader(title: String, subtitle: String = "", modifier: Modifier = Modifier) {
    Column(modifier = modifier.fillMaxWidth()) {
        Text(
            text = title,
            style = MaterialTheme.typography.titleMedium,
            color = AppColors.TextBright
        )
        if (subtitle.isNotBlank()) {
            Spacer(Modifier.height(2.dp))
            Text(
                text = subtitle,
                style = MaterialTheme.typography.bodySmall,
                color = AppColors.Muted
            )
        }
    }
}

@Composable
fun EmptyStatePanel(icon: ImageVector, title: String, message: String, modifier: Modifier = Modifier) {
    PanelCard(modifier = modifier.fillMaxWidth()) {
        Column(
            modifier = Modifier
                .fillMaxWidth()
                .padding(vertical = 24.dp, horizontal = 12.dp),
            horizontalAlignment = Alignment.CenterHorizontally
        ) {
            Box(
                modifier = Modifier
                    .size(56.dp)
                    .clip(CircleShape)
                    .background(AppColors.Accent.copy(alpha = 0.12f)),
                contentAlignment = Alignment.Center
            ) {
                Icon(icon, contentDescription = null, tint = AppColors.Accent, modifier = Modifier.size(28.dp))
            }
            Spacer(Modifier.height(12.dp))
            Text(title, style = MaterialTheme.typography.titleMedium, color = AppColors.TextBright)
            Spacer(Modifier.height(4.dp))
            Text(
                message,
                style = MaterialTheme.typography.bodySmall,
                color = AppColors.Muted
            )
        }
    }
}
