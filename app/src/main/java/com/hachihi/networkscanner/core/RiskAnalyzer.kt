package com.hachihi.networkscanner.core

import com.hachihi.networkscanner.model.DeviceInfo
import com.hachihi.networkscanner.model.RiskItem

object RiskAnalyzer {
    private val portRegex = Regex("""\d{1,5}""")

    fun analyze(devices: List<DeviceInfo>, isEnglish: Boolean = false): List<RiskItem> {
        val list = mutableListOf<RiskItem>()
        for (d in devices) {
            val ports = portRegex.findAll(d.openPorts)
                .mapNotNull { it.value.toIntOrNull() }
                .filter { it in 1..65535 }
                .toSet()
            val txt = d.openPorts.lowercase()
            val who = d.ipAddress + if (d.brand.isBlank() || d.brand == "Không rõ") "" else " (${d.brand})"

            if (23 in ports || "telnet" in txt) {
                list.add(
                    RiskItem(
                        severity = "CRITICAL",
                        ip = d.ipAddress,
                        host = who,
                        port = "23",
                        title = if (isEnglish) "Telnet open (unencrypted plaintext)" else "Mở Telnet (truyền văn bản không mã hóa)",
                        recommendation = if (isEnglish) "Disable Telnet and switch to SSH (port 22)." else "Tắt Telnet, chuyển sang SSH (cổng 22)."
                    )
                )
            }
            if (445 in ports || "smb" in txt) {
                list.add(
                    RiskItem(
                        severity = "WARNING",
                        ip = d.ipAddress,
                        host = who,
                        port = "445",
                        title = if (isEnglish) "SMB file sharing open (ransomware exposure)" else "Mở chia sẻ tệp SMB (nguy cơ ransomware)",
                        recommendation = if (isEnglish) "Block port 445 from Internet, patch OS, enforce SMBv3." else "Chặn cổng 445 ra Internet, cập nhật bản vá, dùng SMBv3."
                    )
                )
            }
            if (3389 in ports || "rdp" in txt) {
                list.add(
                    RiskItem(
                        severity = "WARNING",
                        ip = d.ipAddress,
                        host = who,
                        port = "3389",
                        title = if (isEnglish) "Remote Desktop (RDP) exposed" else "Mở Remote Desktop (RDP)",
                        recommendation = if (isEnglish) "Enable NLA, strong passwords, and access via VPN." else "Bật NLA, mật khẩu mạnh, truy cập từ xa qua VPN."
                    )
                )
            }
            if (21 in ports || "ftp" in txt) {
                list.add(
                    RiskItem(
                        severity = "WARNING",
                        ip = d.ipAddress,
                        host = who,
                        port = "21",
                        title = if (isEnglish) "FTP open (unencrypted)" else "Mở FTP (không mã hóa)",
                        recommendation = if (isEnglish) "Switch to SFTP or FTPS." else "Chuyển sang SFTP/FTPS."
                    )
                )
            }
            if (5900 in ports || "vnc" in txt) {
                list.add(
                    RiskItem(
                        severity = "WARNING",
                        ip = d.ipAddress,
                        host = who,
                        port = "5900",
                        title = if (isEnglish) "VNC remote control open" else "Mở VNC điều khiển từ xa",
                        recommendation = if (isEnglish) "Use strong password, restrict IPs, or tunnel over VPN." else "Đặt mật khẩu mạnh, giới hạn IP hoặc dùng VPN."
                    )
                )
            }
            if (3306 in ports || 1433 in ports) {
                val p = if (3306 in ports) "3306" else "1433"
                list.add(
                    RiskItem(
                        severity = "WARNING",
                        ip = d.ipAddress,
                        host = who,
                        port = p,
                        title = if (isEnglish) "Database port open on LAN" else "Cổng cơ sở dữ liệu mở trong mạng",
                        recommendation = if (isEnglish) "Restrict access to app servers only; never expose to Internet." else "Chỉ cho phép máy ứng dụng truy cập, không mở ra Internet."
                    )
                )
            }
            if ((80 in ports || 8080 in ports) && 443 !in ports) {
                list.add(
                    RiskItem(
                        severity = "LOW",
                        ip = d.ipAddress,
                        host = who,
                        port = if (80 in ports) "80" else "8080",
                        title = if (isEnglish) "HTTP admin page without HTTPS" else "Trang quản trị HTTP chưa có HTTPS",
                        recommendation = if (isEnglish) "Enable HTTPS with a valid TLS certificate." else "Bật HTTPS và cài chứng chỉ SSL/TLS."
                    )
                )
            }
        }
        return list.sortedBy {
            when (it.severity) {
                "CRITICAL" -> 0
                "WARNING" -> 1
                else -> 2
            }
        }
    }

    fun critical(risks: List<RiskItem>): Int = risks.count { it.severity == "CRITICAL" }
    fun warning(risks: List<RiskItem>): Int = risks.count { it.severity == "WARNING" }
    fun low(risks: List<RiskItem>): Int = risks.count { it.severity == "LOW" }

    fun score(risks: List<RiskItem>): Int {
        val raw = 100 - 20 * critical(risks) - 8 * warning(risks) - minOf(10, low(risks))
        return raw.coerceIn(0, 100)
    }
}
