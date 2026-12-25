package com.hachihi.networkscanner.ui.theme

import androidx.compose.foundation.shape.RoundedCornerShape
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.Shapes
import androidx.compose.material3.Typography
import androidx.compose.material3.darkColorScheme
import androidx.compose.runtime.Composable
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.text.TextStyle
import androidx.compose.ui.text.font.Font
import androidx.compose.ui.text.font.FontFamily
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.unit.dp
import androidx.compose.ui.unit.sp
import com.hachihi.networkscanner.R
import com.hachihi.networkscanner.model.AlertLevel

// Exact color palette preserved from original Hachihi Network Scanner UI/AppTheme.cs
object AppColors {
    val Bg = Color(0xFF0F172A)         // slate-900
    val BgDeep = Color(0xFF0B1120)     // sidebar / nav bar
    val Panel = Color(0xFF1E293B)      // slate-800 cards
    val PanelHover = Color(0xFF151F32) // elevated card hover
    val Border = Color(0xFF334155)     // slate-700
    val Text = Color(0xFFE2E8F0)       // slate-200
    val TextBright = Color(0xFFF8FAFC) // slate-50
    val Muted = Color(0xFF94A3B8)      // slate-400
    val Dim = Color(0xFF64748B)        // slate-500
    val Accent = Color(0xFF38BDF8)     // sky-400
    val Blue = Color(0xFF2563EB)       // blue-600
    val Purple = Color(0xFFA78BFA)     // violet-400
    val Amber = Color(0xFFFBBF24)      // amber-400
    val Orange = Color(0xFFF97316)     // orange-500
    val Good = Color(0xFF22C55E)       // green-500
    val Bad = Color(0xFFEF4444)        // red-500
    val Teal = Color(0xFF14B8A6)       // teal-500

    fun forAlert(level: AlertLevel): Color = when (level) {
        AlertLevel.CRITICAL -> Bad
        AlertLevel.WARNING -> Amber
        AlertLevel.SUCCESS -> Good
        AlertLevel.INFO -> Accent
    }

    fun forGrade(grade: String): Color = when (grade) {
        "A+", "A" -> Good
        "B" -> Accent
        "C" -> Amber
        "D" -> Orange
        "F" -> Bad
        else -> Muted
    }

    fun forRssi(rssi: Int): Color = when {
        rssi == 0 -> Dim
        rssi >= -60 -> Good
        rssi >= -72 -> Amber
        else -> Bad
    }
}

val InterFontFamily = FontFamily(
    Font(R.font.inter, FontWeight.Normal),
    Font(R.font.inter, FontWeight.Medium),
    Font(R.font.inter, FontWeight.SemiBold),
    Font(R.font.inter, FontWeight.Bold)
)

val JetBrainsMonoFamily = FontFamily(
    Font(R.font.jetbrains_mono, FontWeight.Normal),
    Font(R.font.jetbrains_mono, FontWeight.Medium),
    Font(R.font.jetbrains_mono, FontWeight.Bold)
)

private val HachihiColorScheme = darkColorScheme(
    primary = AppColors.Accent,
    onPrimary = AppColors.BgDeep,
    primaryContainer = AppColors.Blue,
    onPrimaryContainer = AppColors.TextBright,
    secondary = AppColors.Purple,
    onSecondary = AppColors.BgDeep,
    secondaryContainer = AppColors.Panel,
    onSecondaryContainer = AppColors.Text,
    tertiary = AppColors.Good,
    background = AppColors.Bg,
    onBackground = AppColors.Text,
    surface = AppColors.Panel,
    onSurface = AppColors.Text,
    surfaceVariant = AppColors.PanelHover,
    onSurfaceVariant = AppColors.Muted,
    outline = AppColors.Border,
    outlineVariant = Color(0xFF243247),
    error = AppColors.Bad,
    onError = AppColors.TextBright
)

private val HachihiTypography = Typography(
    displaySmall = TextStyle(fontFamily = InterFontFamily, fontWeight = FontWeight.Bold, fontSize = 28.sp, lineHeight = 34.sp),
    headlineSmall = TextStyle(fontFamily = InterFontFamily, fontWeight = FontWeight.Bold, fontSize = 22.sp, lineHeight = 28.sp),
    titleLarge = TextStyle(fontFamily = InterFontFamily, fontWeight = FontWeight.Bold, fontSize = 18.sp, lineHeight = 24.sp),
    titleMedium = TextStyle(fontFamily = InterFontFamily, fontWeight = FontWeight.SemiBold, fontSize = 15.sp, lineHeight = 21.sp),
    titleSmall = TextStyle(fontFamily = InterFontFamily, fontWeight = FontWeight.SemiBold, fontSize = 13.sp, lineHeight = 18.sp),
    bodyLarge = TextStyle(fontFamily = InterFontFamily, fontWeight = FontWeight.Normal, fontSize = 14.sp, lineHeight = 20.sp),
    bodyMedium = TextStyle(fontFamily = InterFontFamily, fontWeight = FontWeight.Normal, fontSize = 13.sp, lineHeight = 18.sp),
    bodySmall = TextStyle(fontFamily = InterFontFamily, fontWeight = FontWeight.Normal, fontSize = 11.sp, lineHeight = 15.sp),
    labelLarge = TextStyle(fontFamily = InterFontFamily, fontWeight = FontWeight.SemiBold, fontSize = 13.sp, lineHeight = 18.sp),
    labelMedium = TextStyle(fontFamily = InterFontFamily, fontWeight = FontWeight.SemiBold, fontSize = 11.sp, lineHeight = 14.sp),
    labelSmall = TextStyle(fontFamily = InterFontFamily, fontWeight = FontWeight.Medium, fontSize = 10.sp, lineHeight = 13.sp)
)

private val HachihiShapes = Shapes(
    small = RoundedCornerShape(8.dp),
    medium = RoundedCornerShape(12.dp),
    large = RoundedCornerShape(16.dp)
)

@Composable
fun HachihiTheme(content: @Composable () -> Unit) {
    MaterialTheme(
        colorScheme = HachihiColorScheme,
        typography = HachihiTypography,
        shapes = HachihiShapes,
        content = content
    )
}
