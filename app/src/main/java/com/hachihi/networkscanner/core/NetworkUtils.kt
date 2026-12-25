package com.hachihi.networkscanner.core

import android.content.Context
import android.net.ConnectivityManager
import android.net.LinkProperties
import android.net.NetworkCapabilities
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.withContext
import java.io.File
import java.net.DatagramPacket
import java.net.DatagramSocket
import java.net.Inet4Address
import java.net.InetAddress
import java.net.NetworkInterface
import java.util.Collections

object NetworkUtils {

    fun getLocalIpAddress(context: Context? = null): String {
        if (context != null) {
            try {
                val cm = context.getSystemService(Context.CONNECTIVITY_SERVICE) as? ConnectivityManager
                val net = cm?.activeNetwork
                val lp: LinkProperties? = net?.let { cm.getLinkProperties(it) }
                lp?.linkAddresses?.forEach { la ->
                    val addr = la.address
                    if (addr is Inet4Address && !addr.isLoopbackAddress) {
                        return addr.hostAddress ?: ""
                    }
                }
            } catch (_: Exception) {
            }
        }
        return try {
            val interfaces = Collections.list(NetworkInterface.getNetworkInterfaces())
            interfaces.firstNotNullOfOrNull { iface ->
                if (!iface.isUp || iface.isLoopback) null
                else Collections.list(iface.inetAddresses)
                    .firstOrNull { it is Inet4Address && !it.isLoopbackAddress }
                    ?.hostAddress
            } ?: ""
        } catch (_: Exception) {
            ""
        }
    }

    fun getDefaultGateway(context: Context): String {
        try {
            val cm = context.getSystemService(Context.CONNECTIVITY_SERVICE) as? ConnectivityManager
            val net = cm?.activeNetwork ?: return ""
            val lp = cm.getLinkProperties(net) ?: return ""
            lp.routes.forEach { route ->
                val gw = route.gateway
                if (route.isDefaultRoute && gw is Inet4Address && !gw.isAnyLocalAddress) {
                    return gw.hostAddress ?: ""
                }
            }
            lp.routes.forEach { route ->
                val gw = route.gateway
                if (gw is Inet4Address && !gw.isAnyLocalAddress) {
                    return gw.hostAddress ?: ""
                }
            }
        } catch (_: Exception) {
        }
        val localIp = getLocalIpAddress(context)
        return if (localIp.count { it == '.' } == 3) {
            localIp.substringBeforeLast('.') + ".1"
        } else ""
    }

    fun getLocalSubnetCidr(context: Context): String {
        val localIp = getLocalIpAddress(context)
        if (localIp.isBlank()) return "192.168.1.0/24"
        return localIp.substringBeforeLast('.') + ".0/24"
    }

    fun getConnectionType(context: Context): String {
        val cm = context.getSystemService(Context.CONNECTIVITY_SERVICE) as? ConnectivityManager ?: return "none"
        val caps = cm.getNetworkCapabilities(cm.activeNetwork) ?: return "none"
        return when {
            caps.hasTransport(NetworkCapabilities.TRANSPORT_WIFI) -> "wifi"
            caps.hasTransport(NetworkCapabilities.TRANSPORT_ETHERNET) -> "ethernet"
            caps.hasTransport(NetworkCapabilities.TRANSPORT_CELLULAR) -> "cellular"
            caps.hasTransport(NetworkCapabilities.TRANSPORT_VPN) -> "vpn"
            else -> "other"
        }
    }

    fun getLocalSubnetPrefix(ip: String): String {
        val parts = ip.split('.')
        return if (parts.size == 4) "${parts[0]}.${parts[1]}.${parts[2]}." else ""
    }

    fun expandSubnet(input: String): List<String> {
        val clean = input.trim()
        if (clean.isEmpty()) return emptyList()

        // Single IP
        val ipv4Regex = Regex("""^(\d{1,3})\.(\d{1,3})\.(\d{1,3})\.(\d{1,3})$""")
        if (ipv4Regex.matches(clean)) {
            return listOf(clean)
        }

        // Prefix like "192.168.1." or "192.168.1"
        val prefixRegex = Regex("""^(\d{1,3}\.\d{1,3}\.\d{1,3})\.?$""")
        val prefixMatch = prefixRegex.matchEntire(clean)
        if (prefixMatch != null) {
            val base = prefixMatch.groupValues[1]
            return (1..254).map { "$base.$it" }
        }

        // Range like "192.168.1.1-50"
        val rangeRegex = Regex("""^(\d{1,3}\.\d{1,3}\.\d{1,3})\.(\d{1,3})-(\d{1,3})$""")
        val rangeMatch = rangeRegex.matchEntire(clean)
        if (rangeMatch != null) {
            val base = rangeMatch.groupValues[1]
            val start = rangeMatch.groupValues[2].toIntOrNull()?.coerceIn(1, 254) ?: 1
            val end = rangeMatch.groupValues[3].toIntOrNull()?.coerceIn(start, 254) ?: 254
            return (start..end).map { "$base.$it" }
        }

        // CIDR like "192.168.1.0/24"
        if (clean.contains('/')) {
            val parts = clean.split('/')
            val ip = parts[0].trim()
            val maskBits = parts.getOrNull(1)?.trim()?.toIntOrNull() ?: 24
            val octets = ip.split('.').mapNotNull { it.toIntOrNull() }
            if (octets.size == 4 && maskBits in 16..30) {
                var ipInt = 0
                for (o in octets) {
                    if (o !in 0..255) return emptyList()
                    ipInt = (ipInt shl 8) or o
                }
                val mask = if (maskBits == 0) 0 else (-1 shl (32 - maskBits))
                val network = ipInt and mask
                val broadcast = network or mask.inv()
                val result = mutableListOf<String>()
                var current = network + 1
                while (current < broadcast && result.size < NetworkConstants.MAX_SCAN_HOSTS) {
                    val b1 = (current ushr 24) and 0xFF
                    val b2 = (current ushr 16) and 0xFF
                    val b3 = (current ushr 8) and 0xFF
                    val b4 = current and 0xFF
                    result.add("$b1.$b2.$b3.$b4")
                    current++
                }
                return result
            }
        }
        return emptyList()
    }

    fun isLocallyAdministeredMac(mac: String?): Boolean {
        if (mac.isNullOrBlank()) return false
        val hex = mac.replace(Regex("[^0-9A-Fa-f]"), "")
        if (hex.length < 2) return false
        val firstByte = hex.substring(0, 2).toIntOrNull(16) ?: return false
        return (firstByte and 0x02) != 0
    }

    fun isPrivateOrBogonIp(ip: String): Boolean {
        if (ip.isBlank()) return false
        if (ip == "127.0.0.1" || ip == "localhost" || ip == "::1") return true
        if (ip.startsWith("192.168.") || ip.startsWith("10.") || ip.startsWith("169.254.")) return true
        if (ip.startsWith("172.")) {
            val second = ip.split('.').getOrNull(1)?.toIntOrNull()
            if (second != null && second in 16..31) return true
        }
        return false
    }

    fun cleanTargetHost(raw: String): String {
        var clean = raw.trim()
        if (clean.startsWith("http://", ignoreCase = true)) clean = clean.substring(7)
        else if (clean.startsWith("https://", ignoreCase = true)) clean = clean.substring(8)
        val slashIdx = clean.indexOf('/')
        if (slashIdx >= 0) clean = clean.substring(0, slashIdx)
        val colonIdx = clean.indexOf(':')
        if (colonIdx >= 0 && !clean.contains("]")) clean = clean.substring(0, colonIdx)
        return clean.trim()
    }

    fun frequencyToChannel(freqMhz: Int): Int = when {
        freqMhz in 2412..2472 -> (freqMhz - 2407) / 5
        freqMhz == 2484 -> 14
        freqMhz in 5170..5825 -> (freqMhz - 5000) / 5
        freqMhz in 5955..7115 -> (freqMhz - 5950) / 5
        else -> 0
    }

    fun frequencyToBand(freqMhz: Int): String = when {
        freqMhz in 2400..2500 -> "2.4"
        freqMhz in 5000..5900 -> "5"
        freqMhz in 5925..7125 -> "6"
        else -> ""
    }

    /**
     * Best-effort ARP cache reader. On Android 10+ SELinux blocks /proc/net/arp,
     * so this gracefully returns an empty map when denied.
     */
    fun loadArpCache(): Map<String, String> {
        val result = mutableMapOf<String, String>()
        try {
            val arpFile = File("/proc/net/arp")
            if (arpFile.exists() && arpFile.canRead()) {
                arpFile.readLines().drop(1).forEach { line ->
                    val cols = line.trim().split(Regex("\\s+"))
                    if (cols.size >= 4) {
                        val ip = cols[0]
                        val mac = cols[3].uppercase()
                        if (mac != "00:00:00:00:00:00" && mac.length == 17) {
                            result[ip] = mac
                        }
                    }
                }
            }
        } catch (_: Exception) {
        }
        return result
    }

    suspend fun sendWakeOnLan(macAddress: String, broadcastIp: String = "255.255.255.255"): Result<Unit> =
        withContext(Dispatchers.IO) {
            runCatching {
                val hex = macAddress.replace(Regex("[^0-9A-Fa-f]"), "")
                require(hex.length == 12) { "Invalid MAC address: $macAddress" }
                val macBytes = ByteArray(6) { i -> hex.substring(i * 2, i * 2 + 2).toInt(16).toByte() }
                val packetBytes = ByteArray(6 + 16 * 6)
                for (i in 0 until 6) packetBytes[i] = 0xFF.toByte()
                for (i in 6 until packetBytes.size step 6) {
                    System.arraycopy(macBytes, 0, packetBytes, i, 6)
                }
                val address = InetAddress.getByName(broadcastIp)
                val packet = DatagramPacket(packetBytes, packetBytes.size, address, 9)
                DatagramSocket().use { socket ->
                    socket.broadcast = true
                    socket.send(packet)
                }
            }
        }

    fun compareIps(a: String, b: String): Int {
        val pa = a.split('.').mapNotNull { it.toIntOrNull() }
        val pb = b.split('.').mapNotNull { it.toIntOrNull() }
        if (pa.size != 4 || pb.size != 4) return a.compareTo(b)
        for (i in 0..3) {
            if (pa[i] != pb[i]) return pa[i].compareTo(pb[i])
        }
        return 0
    }
}
