package com.hachihi.networkscanner.model

import kotlinx.serialization.Serializable
import java.text.SimpleDateFormat
import java.util.Date
import java.util.Locale
import java.util.UUID

fun nowTimeShort(): String = SimpleDateFormat("HH:mm:ss", Locale.getDefault()).format(Date())
fun nowTimestamp(): String = SimpleDateFormat("yyyy-MM-dd HH:mm:ss", Locale.getDefault()).format(Date())
fun nowDateMinute(): String = SimpleDateFormat("yyyy-MM-dd HH:mm", Locale.getDefault()).format(Date())

@Serializable
data class DeviceInfo(
    val stt: Int = 0,
    val ipAddress: String = "",
    val macAddress: String = "Không rõ",
    val brand: String = "Không rõ",
    val operatingSystem: String = "Không rõ",
    val deviceType: String = "Thiết bị mạng / Khác",
    val openPorts: String = "Không có cổng mở",
    val webTitle: String = "",
    val hostname: String = "Không xác định",
    val pingMs: String = "N/A",
    val status: String = "Online",
    val note: String = "",
    val timeDiscovered: String = nowTimeShort(),
    val isGateway: Boolean = false
) {
    val deviceKey: String
        get() = if (macAddress.isNotBlank() && macAddress != "Không rõ" && macAddress != "Xem ARP") {
            "mac:${macAddress.uppercase(Locale.US)}"
        } else {
            "ip:$ipAddress"
        }

    val numericPing: Double
        get() {
            if (pingMs.isBlank() || pingMs == "N/A" || pingMs == "--") return 0.0
            return pingMs.replace("ms", "").trim().toDoubleOrNull() ?: 0.0
        }

    val isOnline: Boolean
        get() = !status.contains("Offline", ignoreCase = true) && !status.contains("Mất mạng", ignoreCase = true)

    val isCamera: Boolean
        get() {
            val hay = "$deviceType $brand $webTitle $openPorts".lowercase(Locale.US)
            return hay.contains("camera") || hay.contains("nvr") || hay.contains("dvr") ||
                hay.contains("hikvision") || hay.contains("dahua") || hay.contains("ezviz") ||
                hay.contains("onvif") || hay.contains("rtsp") || hay.contains("554") ||
                hay.contains("8000") || hay.contains("37777") || hay.contains("8899")
        }

    val parsedPortNumbers: List<Int>
        get() = Regex("""(\d{1,5})\s*(?:\(|,|$)""")
            .findAll(openPorts)
            .mapNotNull { it.groupValues[1].toIntOrNull() }
            .filter { it in 1..65535 }
            .distinct()
            .sorted()
            .toList()
}

data class ScanMode(
    val key: String,
    val labelVi: String,
    val labelEn: String,
    val doPing: Boolean,
    val doHostname: Boolean,
    val doHttp: Boolean,
    val portList: IntArray
)

@Serializable
data class ScanSnapshot(
    val id: String = UUID.randomUUID().toString().take(8),
    val timestamp: String = nowTimestamp(),
    val subnet: String = "",
    val mode: String = "deep",
    val deviceCount: Int = 0,
    val devices: List<DeviceInfo> = emptyList()
)

@Serializable
data class AssetInfo(
    val deviceKey: String = "",
    val owner: String = "",
    val department: String = "",
    val location: String = "",
    val assetCode: String = "",
    val warrantyUntil: String = "",
    val notes: String = ""
)

@Serializable
data class BaselineEntry(
    val netKey: String = "",
    val devKey: String = "",
    val ip: String = "",
    val brand: String = "",
    val label: String = "",
    val isGateway: Boolean = false,
    val approved: String = ""
)

enum class RogueKind {
    UNKNOWN_DEVICE,
    UNKNOWN_RANDOM_MAC,
    GATEWAY_CHANGED
}

data class RogueFinding(
    val device: DeviceInfo,
    val kind: RogueKind,
    val severity: String, // CRITICAL / WARNING / INFO
    val message: String
)

data class RiskItem(
    val severity: String, // CRITICAL / WARNING / LOW
    val ip: String,
    val host: String,
    val port: String,
    val title: String,
    val recommendation: String
)

data class WanPortResult(
    val port: Int,
    val isOpen: Boolean,
    val state: String, // OPEN, CLOSED, FILTERED, TIMEOUT
    val serviceName: String,
    val latencyMs: Double = 0.0,
    val banner: String = "",
    val statusReason: String = ""
)

data class GeoIpResult(
    val ipAddress: String = "",
    val country: String = "",
    val countryCode: String = "",
    val city: String = "",
    val region: String = "",
    val isp: String = "",
    val organization: String = "",
    val asNumber: String = "",
    val asName: String = "",
    val ipType: String = "",
    val isVpn: Boolean = false,
    val isProxy: Boolean = false,
    val isTor: Boolean = false,
    val isDatacenter: Boolean = false,
    val timezone: String = "",
    val cachedSource: String = ""
)

data class SslCertInfo(
    val hasSsl: Boolean = false,
    val success: Boolean = false,
    val error: String = "",
    val tlsVersion: String = "",
    val cipher: String = "",
    val subject: String = "",
    val issuer: String = "",
    val validFrom: String = "",
    val validTo: String = "",
    val daysRemaining: Int = 0,
    val serialNumber: String = "",
    val subjectAltNames: String = ""
)

data class MonitorTickReport(
    val isAlive: Boolean,
    val lastRttMs: Double,
    val sentPackets: Int,
    val receivedPackets: Int,
    val packetLossPercent: Double,
    val totalDowntimeSeconds: Int,
    val rttHistory: List<Double>
)

@Serializable
data class SpeedResult(
    val timeMillis: Long = System.currentTimeMillis(),
    val timeLabel: String = nowTimestamp(),
    val server: String = "Cloudflare",
    val pingMs: Double = 0.0,
    val jitterMs: Double = 0.0,
    val downMbps: Double = 0.0,
    val upMbps: Double = 0.0,
    val bloatMs: Double = -1.0,
    val grade: String = "--",
    val ssid: String = "",
    val band: String = "",
    val rssi: Int = 0,
    val channel: Int = 0
)

data class WifiAp(
    val ssid: String,
    val bssid: String,
    val rssi: Int,
    val frequencyMhz: Int,
    val channel: Int,
    val band: String, // "2.4" / "5" / "6"
    val security: String,
    val connected: Boolean = false
)

@Serializable
data class WifiLocationSample(
    val label: String,
    val rssi: Int,
    val channel: Int,
    val band: String,
    val ssid: String,
    val time: String = nowTimeShort(),
    val x: Float = -1f,
    val y: Float = -1f
)

data class ChannelAdvice(
    val rec24: Int = 0,
    val rec5: Int = 0,
    val detail24: String = "",
    val detail5: String = "",
    val current: String = "",
    val summary: String = ""
)

enum class AlertLevel {
    INFO,
    SUCCESS,
    WARNING,
    CRITICAL
}

data class AppAlert(
    val id: String = UUID.randomUUID().toString().take(8),
    val time: String = nowTimeShort(),
    val level: AlertLevel,
    val title: String,
    val message: String,
    val source: String = ""
)

enum class ChangeKind {
    NEW,
    MISSING,
    CHANGED,
    UNCHANGED,
    UNMATCHED
}

data class FieldChange(
    val key: String,
    val label: String,
    val oldValue: String,
    val newValue: String
)

data class DeviceComparison(
    val kind: ChangeKind,
    val old: DeviceInfo? = null,
    val new: DeviceInfo? = null,
    val changes: List<FieldChange> = emptyList(),
    val matchBasis: String = "",
    val note: String = "",
    val summary: String = ""
) {
    val any: DeviceInfo get() = new ?: old ?: DeviceInfo()
}

data class SnapshotComparison(
    val oldSnap: ScanSnapshot,
    val newSnap: ScanSnapshot,
    val items: List<DeviceComparison>,
    val newCount: Int,
    val missingCount: Int,
    val changedCount: Int,
    val unchangedCount: Int,
    val unmatchedCount: Int,
    val oldTotal: Int,
    val newTotal: Int,
    val warnings: List<String>,
    val observations: List<String>,
    val conclusion: String,
    val rangeDiffers: Boolean,
    val portsComparable: Boolean
) {
    val hasNoChange: Boolean get() = newCount + missingCount + changedCount + unmatchedCount == 0
}

@Serializable
data class AppSettingsData(
    val language: String = "vi", // "vi" or "en"
    val alertMonitor: Boolean = true,
    val alertRogue: Boolean = true,
    val alertWifiWeak: Boolean = true,
    val defaultScanMode: String = "deep",
    val pingTimeoutMs: Int = 400,
    val portTimeoutMs: Int = 350,
    val includeArpOffline: Boolean = true
)

sealed interface UiState<out T> {
    data object Idle : UiState<Nothing>
    data object Loading : UiState<Nothing>
    data class Success<T>(val data: T) : UiState<T>
    data class Error(val message: String) : UiState<Nothing>
}
