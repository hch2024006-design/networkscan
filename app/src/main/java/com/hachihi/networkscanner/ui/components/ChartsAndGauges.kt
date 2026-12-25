package com.hachihi.networkscanner.ui.components

import androidx.compose.animation.core.animateFloatAsState
import androidx.compose.animation.core.spring
import androidx.compose.foundation.Canvas
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.Spacer
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.height
import androidx.compose.foundation.layout.size
import androidx.compose.foundation.layout.width
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.runtime.getValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.geometry.Offset
import androidx.compose.ui.geometry.Size
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.graphics.Path
import androidx.compose.ui.graphics.StrokeCap
import androidx.compose.ui.graphics.StrokeJoin
import androidx.compose.ui.graphics.drawscope.Stroke
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.unit.dp
import androidx.compose.ui.unit.sp
import com.hachihi.networkscanner.ui.theme.AppColors
import com.hachihi.networkscanner.ui.theme.JetBrainsMonoFamily
import kotlin.math.ceil
import kotlin.math.max

@Composable
fun SecurityScoreGauge(
    score: Int,
    riskCount: Int,
    isEnglish: Boolean,
    modifier: Modifier = Modifier
) {
    val clamped = score.coerceIn(0, 100)
    val animated by animateFloatAsState(
        targetValue = clamped.toFloat(),
        animationSpec = spring(stiffness = 220f),
        label = "score"
    )
    val color = when {
        clamped >= 80 -> AppColors.Good
        clamped >= 60 -> AppColors.Amber
        else -> AppColors.Bad
    }
    val rating = when {
        clamped >= 80 -> if (isEnglish) "SECURE" else "AN TOÀN"
        clamped >= 60 -> if (isEnglish) "CAUTION" else "CẢNH BÁO"
        else -> if (isEnglish) "HIGH RISK" else "NGUY HIỂM"
    }

    PanelCard(modifier = modifier.fillMaxWidth()) {
        Row(
            modifier = Modifier.fillMaxWidth(),
            verticalAlignment = Alignment.CenterVertically
        ) {
            Box(modifier = Modifier.size(84.dp), contentAlignment = Alignment.Center) {
                Canvas(modifier = Modifier.fillMaxSize()) {
                    val stroke = 9.dp.toPx()
                    val pad = stroke / 2f
                    val arcSize = Size(size.width - stroke, size.height - stroke)
                    drawArc(
                        color = AppColors.Border,
                        startAngle = 135f,
                        sweepAngle = 270f,
                        useCenter = false,
                        topLeft = Offset(pad, pad),
                        size = arcSize,
                        style = Stroke(width = stroke, cap = StrokeCap.Round)
                    )
                    drawArc(
                        color = color,
                        startAngle = 135f,
                        sweepAngle = 270f * (animated / 100f),
                        useCenter = false,
                        topLeft = Offset(pad, pad),
                        size = arcSize,
                        style = Stroke(width = stroke, cap = StrokeCap.Round)
                    )
                }
                Column(horizontalAlignment = Alignment.CenterHorizontally) {
                    Text(
                        text = "$clamped",
                        style = MaterialTheme.typography.headlineSmall.copy(
                            fontFamily = JetBrainsMonoFamily,
                            fontWeight = FontWeight.Bold
                        ),
                        color = AppColors.TextBright
                    )
                    Text(
                        text = "/100",
                        style = MaterialTheme.typography.labelSmall,
                        color = AppColors.Muted
                    )
                }
            }
            Spacer(Modifier.width(16.dp))
            Column(modifier = Modifier.weight(1f)) {
                Text(
                    text = if (isEnglish) "NETWORK SECURITY SCORE" else "ĐÁNH GIÁ AN NINH MẠNG",
                    style = MaterialTheme.typography.labelSmall,
                    color = AppColors.Muted
                )
                Spacer(Modifier.height(4.dp))
                Text(
                    text = rating,
                    style = MaterialTheme.typography.titleLarge,
                    color = color
                )
                Spacer(Modifier.height(4.dp))
                Text(
                    text = if (riskCount > 0) {
                        if (isEnglish) "$riskCount open risk finding(s)" else "$riskCount cảnh báo bảo mật cần xử lý"
                    } else {
                        if (isEnglish) "No critical port risks detected" else "Hạ tầng đang an toàn"
                    },
                    style = MaterialTheme.typography.bodySmall,
                    color = AppColors.Muted
                )
            }
        }
    }
}

@Composable
fun PingSparklineChart(
    primarySeries: List<Double>,
    secondarySeries: List<Double> = emptyList(),
    primaryLabel: String = "Internet (1.1.1.1)",
    secondaryLabel: String = "Gateway",
    primaryColor: Color = AppColors.Accent,
    secondaryColor: Color = AppColors.Good,
    modifier: Modifier = Modifier
) {
    val maxCount = max(primarySeries.size, secondarySeries.size)
    val maxVal = run {
        val m = (primarySeries + secondarySeries).filter { it >= 0 }.maxOrNull() ?: 20.0
        when {
            m <= 20 -> 20.0
            m <= 50 -> 50.0
            m <= 100 -> 100.0
            m <= 200 -> 200.0
            else -> ceil(m / 100.0) * 100.0
        }
    }

    Column(modifier = modifier.fillMaxWidth()) {
        Row(
            modifier = Modifier.fillMaxWidth(),
            horizontalArrangement = Arrangement.SpaceBetween,
            verticalAlignment = Alignment.CenterVertically
        ) {
            Text(
                text = "0 – ${maxVal.toInt()} ms",
                style = MaterialTheme.typography.labelSmall.copy(fontFamily = JetBrainsMonoFamily),
                color = AppColors.Muted
            )
            Row(horizontalArrangement = Arrangement.spacedBy(12.dp)) {
                if (secondarySeries.isNotEmpty()) {
                    LegendDot(secondaryLabel, secondaryColor)
                }
                LegendDot(primaryLabel, primaryColor)
            }
        }
        Spacer(Modifier.height(8.dp))
        Canvas(
            modifier = Modifier
                .fillMaxWidth()
                .height(128.dp)
        ) {
            // Horizontal grid lines
            for (i in 0..4) {
                val y = size.height * i / 4f
                drawLine(
                    color = AppColors.Border.copy(alpha = 0.65f),
                    start = Offset(0f, y),
                    end = Offset(size.width, y),
                    strokeWidth = 1.dp.toPx()
                )
            }
            if (maxCount < 2) return@Canvas

            fun drawLineSeries(series: List<Double>, color: Color) {
                if (series.isEmpty()) return
                val offset = maxCount - series.size
                val seg = mutableListOf<Offset>()
                fun flush() {
                    if (seg.size >= 2) {
                        val linePath = Path().apply {
                            moveTo(seg.first().x, seg.first().y)
                            seg.drop(1).forEach { lineTo(it.x, it.y) }
                        }
                        val fillPath = Path().apply {
                            addPath(linePath)
                            lineTo(seg.last().x, size.height)
                            lineTo(seg.first().x, size.height)
                            close()
                        }
                        drawPath(fillPath, color.copy(alpha = 0.14f))
                        drawPath(
                            linePath,
                            color,
                            style = Stroke(width = 2.dp.toPx(), cap = StrokeCap.Round, join = StrokeJoin.Round)
                        )
                    } else if (seg.size == 1) {
                        drawCircle(color, radius = 3.dp.toPx(), center = seg.first())
                    }
                    seg.clear()
                }
                for (i in series.indices) {
                    val x = size.width * (offset + i) / (maxCount - 1).coerceAtLeast(1)
                    val v = series[i]
                    if (v < 0) {
                        flush()
                        drawRect(
                            color = AppColors.Bad,
                            topLeft = Offset(x - 2.dp.toPx(), size.height - 6.dp.toPx()),
                            size = Size(4.dp.toPx(), 6.dp.toPx())
                        )
                    } else {
                        val frac = (v / maxVal).coerceIn(0.0, 1.0).toFloat()
                        seg.add(Offset(x, size.height * (1f - frac)))
                    }
                }
                flush()
            }

            if (secondarySeries.isNotEmpty()) drawLineSeries(secondarySeries, secondaryColor)
            drawLineSeries(primarySeries, primaryColor)
        }
    }
}

@Composable
private fun LegendDot(label: String, color: Color) {
    Row(verticalAlignment = Alignment.CenterVertically) {
        Canvas(modifier = Modifier.size(8.dp)) { drawCircle(color) }
        Spacer(Modifier.width(4.dp))
        Text(label, style = MaterialTheme.typography.labelSmall, color = AppColors.Muted)
    }
}

@Composable
fun SpeedGauge(
    mbps: Double,
    phaseLabel: String,
    accentColor: Color,
    modifier: Modifier = Modifier
) {
    val marks = listOf(0.0, 5.0, 10.0, 25.0, 50.0, 100.0, 250.0, 500.0, 1000.0)
    fun fracOf(v: Double): Float {
        if (v <= 0.0) return 0f
        for (i in 0 until marks.size - 1) {
            if (v < marks[i + 1]) {
                return ((i + (v - marks[i]) / (marks[i + 1] - marks[i])) / (marks.size - 1)).toFloat()
            }
        }
        return 1f
    }

    val animatedFrac by animateFloatAsState(
        targetValue = fracOf(mbps),
        animationSpec = spring(stiffness = 180f),
        label = "speedGauge"
    )
    val valueText = when {
        mbps < 10 -> String.format("%.2f", mbps)
        mbps < 100 -> String.format("%.1f", mbps)
        else -> String.format("%.0f", mbps)
    }

    Box(modifier = modifier.size(216.dp), contentAlignment = Alignment.Center) {
        Canvas(modifier = Modifier.fillMaxSize()) {
            val stroke = 14.dp.toPx()
            val pad = stroke / 2f + 6.dp.toPx()
            val arcSize = Size(size.width - pad * 2, size.height - pad * 2)
            drawArc(
                color = AppColors.Panel,
                startAngle = 135f,
                sweepAngle = 270f,
                useCenter = false,
                topLeft = Offset(pad, pad),
                size = arcSize,
                style = Stroke(width = stroke, cap = StrokeCap.Round)
            )
            drawArc(
                color = AppColors.Border.copy(alpha = 0.7f),
                startAngle = 135f,
                sweepAngle = 270f,
                useCenter = false,
                topLeft = Offset(pad, pad),
                size = arcSize,
                style = Stroke(width = 1.dp.toPx())
            )
            if (animatedFrac > 0.003f) {
                drawArc(
                    color = accentColor,
                    startAngle = 135f,
                    sweepAngle = 270f * animatedFrac,
                    useCenter = false,
                    topLeft = Offset(pad, pad),
                    size = arcSize,
                    style = Stroke(width = stroke, cap = StrokeCap.Round)
                )
            }
        }
        Column(horizontalAlignment = Alignment.CenterHorizontally) {
            Text(
                text = valueText,
                fontFamily = JetBrainsMonoFamily,
                fontWeight = FontWeight.Bold,
                fontSize = 38.sp,
                color = AppColors.TextBright
            )
            Text(
                text = "Mbps",
                style = MaterialTheme.typography.bodySmall,
                color = AppColors.Muted
            )
            Spacer(Modifier.height(6.dp))
            Text(
                text = phaseLabel,
                style = MaterialTheme.typography.labelMedium,
                color = accentColor
            )
        }
    }
}

@Composable
fun RssiSparkline(history: List<Int>, modifier: Modifier = Modifier) {
    Canvas(
        modifier = modifier
            .fillMaxWidth()
            .height(92.dp)
    ) {
        // Guides for -40, -60, -80, -100
        for (i in 0..3) {
            val y = size.height * i / 3f
            drawLine(AppColors.Border.copy(alpha = 0.6f), Offset(0f, y), Offset(size.width, y), 1.dp.toPx())
        }
        if (history.size < 2) return@Canvas
        val path = Path()
        history.forEachIndexed { idx, rssi ->
            val x = size.width * idx / (history.size - 1).coerceAtLeast(1)
            val norm = ((rssi + 100f) / 65f).coerceIn(0f, 1f)
            val y = size.height * (1f - norm)
            if (idx == 0) path.moveTo(x, y) else path.lineTo(x, y)
        }
        val fill = Path().apply {
            addPath(path)
            lineTo(size.width, size.height)
            lineTo(0f, size.height)
            close()
        }
        drawPath(fill, AppColors.Purple.copy(alpha = 0.16f))
        drawPath(path, AppColors.Purple, style = Stroke(width = 2.dp.toPx(), cap = StrokeCap.Round, join = StrokeJoin.Round))
    }
}
