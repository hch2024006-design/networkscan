package com.hachihi.networkscanner.core

import com.hachihi.networkscanner.model.ScanMode

object AppInfo {
    const val MAJOR = "3"
    const val MINOR = "0"
    const val PATCH = "1"
    const val SHORT_VERSION = "$MAJOR.$MINOR"
    const val VERSION = "$MAJOR.$MINOR.$PATCH"
    const val SHORT_LABEL = "v$SHORT_VERSION"
    const val FULL_LABEL = "v$VERSION"
    const val PRODUCT_NAME = "Hachihi Network Scanner"
    const val USER_AGENT = "HachihiScanner/$SHORT_VERSION (Android)"
    const val SUPPORT_EMAIL = "support@hachihi.vn"
    const val WEBSITE_URL = "https://hachihi.vn"
    const val SUPPORT_URL = "https://support.hachihi.vn"
    const val FEEDBACK_URL = "https://forms.gle/oxzHNchN4s2ucKKh6"
    const val HOTLINE = "0938 136 236"
    const val SUPPORT_PHONE = "09-1800-1944"
}

object NetworkConstants {
    const val PORT_TIMEOUT_MS = 350
    const val PING_TIMEOUT_MS = 400
    const val HTTP_TIMEOUT_MS = 1500
    const val WAN_PORT_TIMEOUT_MS = 3500
    const val MAX_SCAN_HOSTS = 1022 // Safe mobile cap (up to /22); single /24 = 254 hosts
    const val MAX_HISTORY_SNAPSHOTS = 20
    const val MAX_SPEED_HISTORY = 30

    val SERVICE_NAMES: Map<Int, String> = mapOf(
        21 to "FTP", 22 to "SSH", 23 to "Telnet", 25 to "SMTP", 53 to "DNS",
        80 to "HTTP Web", 81 to "HTTP-Alt", 110 to "POP3", 135 to "RPC",
        139 to "NetBIOS", 143 to "IMAP", 161 to "SNMP", 443 to "HTTPS Web",
        445 to "SMB/File Sharing", 465 to "SMTPS", 554 to "RTSP Camera",
        587 to "SMTP Submission", 993 to "IMAPS", 995 to "POP3S",
        1194 to "OpenVPN", 1433 to "MS SQL", 1521 to "Oracle DB", 1723 to "PPTP VPN",
        3306 to "MySQL", 3389 to "RDP Remote Desktop",
        5000 to "Synology DSM (HTTP)", 5001 to "Synology DSM (HTTPS)",
        5060 to "SIP VoIP", 5432 to "PostgreSQL", 5900 to "VNC Remote",
        6379 to "Redis", 8000 to "Hikvision SDK / HTTP-Alt",
        8080 to "HTTP-Proxy / Web", 8081 to "HTTP-Alt", 8291 to "MikroTik Winbox",
        8443 to "HTTPS-Alt", 8888 to "HTTP-Alt", 8899 to "ONVIF Camera",
        9000 to "ZKTeco / Portainer", 9100 to "Printer / RAW", 9200 to "Elasticsearch",
        10000 to "Webmin", 27017 to "MongoDB", 32400 to "Plex Media Server",
        37777 to "Dahua DVR/NVR", 50000 to "Synology Backup", 51820 to "WireGuard VPN"
    )

    val QUICK_PORTS = intArrayOf(
        80, 443, 22, 445, 139, 3389, 5000, 5001, 8291, 8000, 554, 9100, 161, 135
    )

    val TOP_WAN_PORTS = intArrayOf(
        21, 22, 23, 25, 53, 80, 81, 110, 135, 139, 143, 443, 445, 465, 554, 587, 993, 995,
        1194, 1433, 1521, 1723, 3306, 3389, 5000, 5001, 5060, 5432, 5900, 6379, 8000, 8080,
        8081, 8291, 8443, 8888, 8899, 9000, 9100, 9200, 10000, 27017, 32400, 37777, 50000, 51820
    )

    val FULL_PORTS: IntArray = SERVICE_NAMES.keys.sorted().toIntArray()

    val HTTP_PROBE_PORTS: List<Pair<Int, String>> = listOf(
        80 to "http",
        8080 to "http",
        8000 to "http",
        443 to "https",
        5001 to "https",
        8443 to "https"
    )

    val HTTPS_WAN_PORTS = setOf(443, 5001, 8443, 9443)
    val HTTP_WAN_PORTS = setOf(80, 5000, 8080, 8000, 8081, 8888)

    val MAC_PREFIX_DB: Map<String, String> = mapOf(
        "04:D9:F5" to "ASUS", "18:31:BF" to "ASUS", "24:4B:FE" to "ASUS", "50:46:5D" to "ASUS", "A8:5E:45" to "ASUS",
        "4C:5E:0C" to "MikroTik", "6C:3B:6B" to "MikroTik", "D4:CA:6D" to "MikroTik", "E4:8D:8C" to "MikroTik",
        "10:D4:7A" to "Hikvision", "A4:14:37" to "Hikvision",
        "3C:EF:8C" to "Dahua", "4C:11:BF" to "Dahua", "90:02:A9" to "Dahua",
        "00:1D:0F" to "TP-Link", "50:C7:BF" to "TP-Link", "B0:4E:26" to "TP-Link", "F4:F2:6D" to "TP-Link",
        "00:17:61" to "ZKTeco", "00:11:32" to "Synology",
        "DC:A6:32" to "Raspberry Pi", "B8:27:EB" to "Raspberry Pi", "E4:5F:01" to "Raspberry Pi",
        "00:50:56" to "VMware", "00:0C:29" to "VMware", "00:05:69" to "VMware",
        "52:54:00" to "QEMU/KVM",
        "00:03:93" to "Apple", "3C:07:54" to "Apple", "A4:5E:60" to "Apple", "F0:18:98" to "Apple",
        "00:0D:93" to "Apple", "AC:87:A3" to "Apple",
        "00:16:6C" to "Samsung", "8C:79:F5" to "Samsung", "D0:22:BE" to "Samsung",
        "24:A4:3C" to "Ubiquiti", "F0:9F:C2" to "Ubiquiti", "78:8A:20" to "Ubiquiti",
        "00:E0:4C" to "Realtek NIC"
    )

    val MOBILE_VENDOR_HINTS = listOf(
        "xiaomi", "samsung", "oppo", "vivo", "realme", "huawei", "honor",
        "oneplus", "nokia", "meizu", "infinix", "tecno", "transsion", "vsmart"
    )

    val ISP_COMMONLY_BLOCKED_PORTS = setOf(445, 139, 137, 138, 25, 23, 1433, 3389)

    val SCAN_MODES: Map<String, ScanMode> = mapOf(
        "fast" to ScanMode("fast", "Nhanh", "Fast", true, true, true, QUICK_PORTS),
        "deep" to ScanMode("deep", "Sâu", "Deep", true, true, true, FULL_PORTS)
    )
}
