package com.hachihi.networkscanner.core

import android.content.Context
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.withContext
import java.io.BufferedReader
import java.io.File
import java.io.FileInputStream
import java.io.InputStreamReader
import java.net.HttpURLConnection
import java.net.URL
import java.util.Locale
import java.util.concurrent.ConcurrentHashMap

data class HostnamePatternRule(
    val pattern: Regex,
    val osLabel: String,
    val deviceTypeLabel: String,
    val brandHint: String?
)

data class PortClassification(
    val devType: String,
    val brand: String,
    val osOverride: String?,
    val tentative: Boolean
)

object DeviceClassifier {
    private const val OUI_GITHUB_URL = "https://raw.githubusercontent.com/haihoanggmail/scanip/main/oui.csv"
    private const val CUSTOM_OUI_FILE = "oui_custom.csv"

    private val customOuiMap = ConcurrentHashMap<String, String>()
    private val bundledOuiMap = ConcurrentHashMap<String, String>()
    @Volatile
    private var loaded = false
    private val loadLock = Any()
    private val lookupLengths = intArrayOf(9, 7, 6)

    private val intelRx = Regex("""\bintel\b""")
    private val canonRx = Regex("""\bcanon\b""")
    private val suffixRx = Regex(
        """,?\s*(Inc\.?|Co\.?,?\s*Ltd\.?|LLC|Corporation|Corp\.?|GmbH|B\.V\.|Technology|Technologies|International|Electronics|Systems)$""",
        RegexOption.IGNORE_CASE
    )

    val hostnamePatterns: List<HostnamePatternRule> = listOf(
        HostnamePatternRule(Regex("""\b(RT-|GT-AX|GT-AC|TUF-AX|ZENWIFI)""", RegexOption.IGNORE_CASE), "Router - Linux", "Router/Gateway (Wi-Fi)", "ASUS"),
        HostnamePatternRule(Regex("""\barcher\b|\bdeco\b|\btl-wr|\btl-mr""", RegexOption.IGNORE_CASE), "Router - Linux", "Router/Gateway (Wi-Fi)", "TP-Link"),
        HostnamePatternRule(Regex("""mikrotik|routeros""", RegexOption.IGNORE_CASE), "Router - RouterOS/Linux", "Router/Gateway", "MikroTik"),
        HostnamePatternRule(Regex("""gpon|\bont\b|home\s*gateway|\bhg\d{3,4}|zxhn|\bvigor\b""", RegexOption.IGNORE_CASE), "Router - Linux", "Router/Gateway (Modem quang)", null),
        HostnamePatternRule(Regex("""^gateway$|^router$|^modem$""", RegexOption.IGNORE_CASE), "Router - Linux", "Router/Gateway", null),
        HostnamePatternRule(Regex("""diskstation|\bds-?\d|synology""", RegexOption.IGNORE_CASE), "NAS - Linux", "NAS Storage", "Synology"),
        HostnamePatternRule(Regex("""\bqnap\b""", RegexOption.IGNORE_CASE), "NAS - Linux", "NAS Storage", "QNAP"),
        HostnamePatternRule(Regex("""printer|laserjet|deskjet|officejet|pixma|\bepson\b|\bbrother\b""", RegexOption.IGNORE_CASE), "Embedded (Printer)", "Máy in mạng", null),
        HostnamePatternRule(Regex("""hikvision|\bipc-|\bipcam""", RegexOption.IGNORE_CASE), "Embedded (Camera)", "Camera / NVR", "Hikvision"),
        HostnamePatternRule(Regex("""\bdahua\b|\bdvr-|\bnvr-""", RegexOption.IGNORE_CASE), "Embedded (Camera)", "Camera / NVR", "Dahua"),
        HostnamePatternRule(Regex("""zkteco|chamcong""", RegexOption.IGNORE_CASE), "Embedded (Attendance)", "Máy chấm công", "ZKTeco"),
        HostnamePatternRule(Regex("""iphone""", RegexOption.IGNORE_CASE), "iOS", "Điện thoại (iPhone)", "Apple"),
        HostnamePatternRule(Regex("""ipad""", RegexOption.IGNORE_CASE), "iPadOS", "Máy tính bảng (iPad)", "Apple"),
        HostnamePatternRule(Regex("""\bipod\b""", RegexOption.IGNORE_CASE), "iOS", "Thiết bị Apple (iPod)", "Apple"),
        HostnamePatternRule(Regex("""macbook|imac\b|mac-?mini|mac-?pro""", RegexOption.IGNORE_CASE), "macOS", "Máy tính (Mac)", "Apple"),
        HostnamePatternRule(Regex("""\bsm-[a-z]\d|galaxy|\bredmi\b|\bpoco\b|\bxiaomi\b|\boppo\b|\bvivo\b|\brealme\b|\boneplus\b|\bhonor\b|\bhuawei\b|\bpixel\b|\binfinix\b|\btecno\b|\bzenfone\b|\bmoto[- ]?g|\bnexus\b|android""", RegexOption.IGNORE_CASE), "Android", "Điện thoại/Máy tính bảng (Android)", null),
        HostnamePatternRule(Regex("""\btab[- ]?[a-z]?\d|tablet""", RegexOption.IGNORE_CASE), "Android", "Máy tính bảng (Android)", null),
        HostnamePatternRule(Regex("""^(desktop|laptop|win|pc)[-_]""", RegexOption.IGNORE_CASE), "Windows", "Windows PC / Server", null),
        HostnamePatternRule(Regex("""raspberrypi|raspbian""", RegexOption.IGNORE_CASE), "Linux/Unix", "Raspberry Pi", "Raspberry Pi"),
        HostnamePatternRule(Regex("""\bubuntu\b|\bdebian\b|\bcentos\b|\bfedora\b|\bopenwrt\b|\bkali\b""", RegexOption.IGNORE_CASE), "Linux/Unix", "Linux Server", null),
        HostnamePatternRule(Regex("""smarttv|chromecast|\bfiretv\b|\broku\b|androidtv|bravia""", RegexOption.IGNORE_CASE), "Smart TV", "Smart TV / Media", null)
    )

    fun ensureLoaded(context: Context) {
        if (loaded) return
        synchronized(loadLock) {
            if (loaded) return
            try {
                context.assets.open("oui.csv").use { loadStreamInto(it, bundledOuiMap) }
            } catch (_: Exception) {
            }
            try {
                val customFile = File(context.filesDir, CUSTOM_OUI_FILE)
                if (customFile.exists()) {
                    FileInputStream(customFile).use { loadStreamInto(it, customOuiMap) }
                }
            } catch (_: Exception) {
            }
            loaded = true
        }
    }

    /** Downloads fresh oui.csv from GitHub and hot-reloads customOuiMap (highest priority). */
    suspend fun updateOuiFromGitHub(context: Context): Result<Int> = withContext(Dispatchers.IO) {
        runCatching {
            val conn = (URL(OUI_GITHUB_URL).openConnection() as HttpURLConnection).apply {
                connectTimeout = 8000
                readTimeout = 15000
                setRequestProperty("User-Agent", AppInfo.USER_AGENT)
            }
            val tmpFile = File(context.filesDir, "$CUSTOM_OUI_FILE.tmp")
            val destFile = File(context.filesDir, CUSTOM_OUI_FILE)
            try {
                require(conn.responseCode in 200..299) { "HTTP ${conn.responseCode}" }
                conn.inputStream.use { input ->
                    tmpFile.outputStream().use { out -> input.copyTo(out) }
                }
            } finally {
                conn.disconnect()
            }
            if (tmpFile.length() < 10_000) {
                tmpFile.delete()
                error("Downloaded file too small")
            }
            tmpFile.renameTo(destFile)
            val fresh = ConcurrentHashMap<String, String>()
            FileInputStream(destFile).use { loadStreamInto(it, fresh) }
            customOuiMap.clear()
            customOuiMap.putAll(fresh)
            entryCount()
        }
    }

    private fun loadStreamInto(stream: java.io.InputStream, target: ConcurrentHashMap<String, String>) {
        BufferedReader(InputStreamReader(stream, Charsets.UTF_8), 32 * 1024).use { reader ->
            reader.readLine() // header
            var line = reader.readLine()
            while (line != null) {
                if (line.isNotBlank()) {
                    val fields = parseCsvLine(line)
                    if (fields.size >= 3) {
                        val assignment = fields[1].trim().uppercase(Locale.US)
                        val org = fields[2].trim()
                        if ((assignment.length == 6 || assignment.length == 7 || assignment.length == 9) && !isPlaceholderOrg(org)) {
                            target[assignment] = simplifyVendorName(org)
                        }
                    }
                }
                line = reader.readLine()
            }
        }
    }

    fun entryCount(): Int {
        val unique = HashSet<String>(bundledOuiMap.keys.size + customOuiMap.keys.size)
        unique.addAll(bundledOuiMap.keys)
        unique.addAll(customOuiMap.keys)
        return unique.size + NetworkConstants.MAC_PREFIX_DB.size
    }

    private fun parseCsvLine(line: String): List<String> {
        val result = ArrayList<String>(4)
        var inQuotes = false
        val sb = StringBuilder()
        for (c in line) {
            when {
                c == '"' -> inQuotes = !inQuotes
                c == ',' && !inQuotes -> {
                    result.add(sb.toString())
                    sb.setLength(0)
                }
                else -> sb.append(c)
            }
        }
        result.add(sb.toString())
        return result
    }

    private fun isPlaceholderOrg(org: String): Boolean {
        if (org.isBlank()) return true
        val l = org.trim().trim('"').trim().lowercase(Locale.US)
        return l == "private" || l.startsWith("ieee registration authority")
    }

    fun simplifyVendorName(orgName: String): String {
        if (orgName.isBlank()) return "Không rõ"
        val clean = orgName.trim('"', ' ', '\t')
        val lower = clean.lowercase(Locale.US)
        return when {
            "cisco" in lower -> "Cisco"
            "huawei" in lower -> "Huawei"
            "tp-link" in lower || "tplink" in lower -> "TP-Link"
            "mikrotik" in lower || "routerboard" in lower -> "MikroTik"
            "hikvision" in lower -> "Hikvision"
            "dahua" in lower -> "Dahua"
            "apple" in lower -> "Apple"
            "samsung" in lower -> "Samsung"
            "intel" in lower && intelRx.containsMatchIn(lower) -> "Intel"
            "hewlett" in lower || "hp inc" in lower || "hp enterprise" in lower -> "HP"
            "dell" in lower -> "Dell"
            "nokia" in lower -> "Nokia"
            "zte" in lower -> "ZTE"
            "sony" in lower -> "Sony"
            "xiaomi" in lower -> "Xiaomi"
            "honor" in lower -> "Honor"
            "asus" in lower || "asustek" in lower -> "ASUS"
            "synology" in lower -> "Synology"
            "qnap" in lower -> "QNAP"
            "ubiquiti" in lower -> "Ubiquiti"
            "fiberhome" in lower -> "Fiberhome"
            "ruijie" in lower || "reyee" in lower -> "Ruijie Reyee"
            "d-link" in lower -> "D-Link"
            "tenda" in lower -> "Tenda"
            "canon" in lower && canonRx.containsMatchIn(lower) -> "Canon"
            "epson" in lower -> "Epson"
            "brother" in lower -> "Brother"
            "realtek" in lower -> "Realtek"
            "ezviz" in lower -> "Ezviz"
            "zkteco" in lower || "zksoftware" in lower -> "ZKTeco"
            "uniview" in lower -> "Uniview"
            "kbvision" in lower -> "KBVision"
            "hanwha" in lower -> "Hanwha"
            "reolink" in lower -> "Reolink"
            "vnpt" in lower -> "VNPT"
            "viettel" in lower -> "Viettel"
            "fpt telecom" in lower -> "FPT"
            "vinsmart" in lower || "vsmart" in lower -> "VinSmart"
            "grandstream" in lower -> "Grandstream"
            "tuya" in lower -> "Tuya"
            "espressif" in lower -> "Espressif"
            "oppo mobile" in lower -> "OPPO"
            "vivo mobile" in lower -> "vivo"
            "realme" in lower -> "realme"
            "oneplus" in lower -> "OnePlus"
            "lg electronics" in lower -> "LG"
            "microsoft" in lower -> "Microsoft"
            else -> suffixRx.replace(clean, "").trim().ifBlank { clean }
        }
    }

    /** Priority: (1) oui_custom.csv from GitHub, (2) bundled assets/oui.csv, (3) Hachihi fallback table. */
    fun getBrand(mac: String): String {
        if (mac.isBlank() || mac == "Không rõ") return "Không rõ"
        val clean = mac.replace(Regex("[^0-9A-Fa-f]"), "").uppercase(Locale.US)
        if (clean.length < 6) return "Không rõ"
        for (len in lookupLengths) {
            if (clean.length >= len) customOuiMap[clean.substring(0, len)]?.let { return it }
        }
        for (len in lookupLengths) {
            if (clean.length >= len) bundledOuiMap[clean.substring(0, len)]?.let { return it }
        }
        val colon = "${clean.substring(0, 2)}:${clean.substring(2, 4)}:${clean.substring(4, 6)}"
        NetworkConstants.MAC_PREFIX_DB[colon]?.let { return it }
        return "Không rõ"
    }

    fun displayBrand(brand: String, mac: String): String {
        val unknown = brand.isBlank() || brand == "Không rõ"
        return if (unknown && NetworkUtils.isLocallyAdministeredMac(mac)) "MAC ngẫu nhiên" else brand
    }

    fun getServiceName(port: Int): String = NetworkConstants.SERVICE_NAMES[port] ?: "?"

    fun classifyByPorts(openPorts: Set<Int>, macPrefix: String, initialBrand: String): PortClassification {
        var devType = "Thiết bị mạng / Khác"
        var brand = initialBrand
        var osOverride: String? = null
        var tentative = false

        if (22 in openPorts) {
            devType = "Linux/Unix Server"
            osOverride = "Linux/Unix"
            if (brand == "Không rõ") brand = "Linux Host"
        }
        when {
            3389 in openPorts -> {
                devType = "Windows PC / Server"
                osOverride = "Windows"
                if (brand == "Không rõ") brand = "Microsoft Windows"
            }
            8291 in openPorts -> {
                brand = "MikroTik"
                devType = "Router/Gateway (RouterOS)"
                osOverride = "RouterOS / Linux"
            }
            5001 in openPorts || macPrefix == "00:11:32" -> {
                brand = "Synology"
                devType = "NAS Storage"
                osOverride = "NAS - Linux"
            }
            8000 in openPorts -> {
                brand = "Hikvision"
                devType = "Camera / NVR"
                osOverride = "Embedded (Camera)"
            }
            37777 in openPorts -> {
                brand = "Dahua"
                devType = "Camera / NVR"
                osOverride = "Embedded (Camera)"
            }
            554 in openPorts || 8899 in openPorts -> {
                devType = "Camera IP / ONVIF"
                osOverride = "Embedded (Camera)"
            }
            9000 in openPorts -> {
                brand = "ZKTeco"
                devType = "Máy chấm công"
                osOverride = "Embedded (Attendance)"
            }
            9100 in openPorts -> {
                devType = "Máy in mạng"
                tentative = true
            }
            161 in openPorts -> {
                devType = "SNMP Device"
                tentative = true
            }
            445 in openPorts && 3389 !in openPorts -> {
                devType = "NAS / Samba Share"
                tentative = true
            }
        }
        return PortClassification(devType, brand, osOverride, tentative)
    }

    fun refineByHostname(hostname: String, current: PortClassification): PortClassification {
        if (hostname.isBlank() || hostname == "Không xác định" || hostname == "N/A") return current
        if (!current.tentative && current.devType != "Thiết bị mạng / Khác") return current
        for (rule in hostnamePatterns) {
            if (rule.pattern.containsMatchIn(hostname)) {
                return current.copy(
                    devType = rule.deviceTypeLabel,
                    osOverride = rule.osLabel,
                    brand = if (current.brand == "Không rõ" && rule.brandHint != null) rule.brandHint else current.brand
                )
            }
        }
        return current
    }

    fun refineGenericDevType(macPrefix: String, brand: String): String {
        val bl = brand.lowercase(Locale.US)
        if ("apple" in bl) return "Thiết bị Apple (chưa rõ loại)"
        if (NetworkConstants.MOBILE_VENDOR_HINTS.any { it in bl }) return "Điện thoại / Máy tính bảng"
        if (NetworkUtils.isLocallyAdministeredMac(macPrefix)) return "Thiết bị di động (MAC ngẫu nhiên)"
        return "Thiết bị mạng / Khác"
    }

    fun inferBrandFromText(vararg texts: String): String? {
        val combined = texts.joinToString(" ").lowercase(Locale.US)
        if (combined.isBlank()) return null
        val known = listOf(
            "hikvision" to "Hikvision", "dahua" to "Dahua", "ezviz" to "Ezviz",
            "mikrotik" to "MikroTik", "routeros" to "MikroTik",
            "synology" to "Synology", "qnap" to "QNAP",
            "ubiquiti" to "Ubiquiti", "unifi" to "Ubiquiti",
            "tp-link" to "TP-Link", "archer" to "TP-Link",
            "asus" to "ASUS", "ruijie" to "Ruijie Reyee", "reyee" to "Ruijie Reyee",
            "draytek" to "DrayTek", "cisco" to "Cisco",
            "samsung" to "Samsung", "iphone" to "Apple", "ipad" to "Apple",
            "macbook" to "Apple", "apple" to "Apple",
            "xiaomi" to "Xiaomi", "redmi" to "Xiaomi", "oppo" to "OPPO",
            "huawei" to "Huawei", "epson" to "Epson", "canon" to "Canon",
            "brother" to "Brother", "zkteco" to "ZKTeco",
            "bravia" to "Sony", "chromecast" to "Google", "google home" to "Google"
        )
        return known.firstOrNull { it.first in combined }?.second
    }
}
