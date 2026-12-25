package com.hachihi.networkscanner.engine

import android.content.Context
import android.net.wifi.WifiManager
import com.hachihi.networkscanner.core.DeviceClassifier
import com.hachihi.networkscanner.core.NetworkConstants
import com.hachihi.networkscanner.core.NetworkUtils
import com.hachihi.networkscanner.model.DeviceInfo
import com.hachihi.networkscanner.model.nowTimeShort
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.async
import kotlinx.coroutines.awaitAll
import kotlinx.coroutines.coroutineScope
import kotlinx.coroutines.currentCoroutineContext
import kotlinx.coroutines.ensureActive
import kotlinx.coroutines.sync.Semaphore
import kotlinx.coroutines.sync.withPermit
import kotlinx.coroutines.withContext
import java.io.BufferedReader
import java.io.ByteArrayOutputStream
import java.io.InputStreamReader
import java.net.DatagramPacket
import java.net.DatagramSocket
import java.net.HttpURLConnection
import java.net.InetAddress
import java.net.InetSocketAddress
import java.net.MulticastSocket
import java.net.Socket
import java.net.URL
import java.util.concurrent.ConcurrentHashMap
import java.util.concurrent.atomic.AtomicInteger

data class LanScanProgress(
    val scanned: Int,
    val total: Int,
    val device: DeviceInfo? = null,
    val isCompleted: Boolean = false
)

class LanScanEngine {

    /** Dedicated IP camera discovery: Hikvision SADP (37020), Dahua (37810), ONVIF WS-Discovery (3702). */
    suspend fun scanCamerasOnly(context: Context): List<DeviceInfo> = withContext(Dispatchers.IO) {
        val lock = acquireMulticastLock(context)
        val found = ConcurrentHashMap<String, DeviceInfo>()
        try {
            coroutineScope {
                listOf(
                    async { discoverSadp(1800, found) },
                    async { discoverOnvif(1800, found) },
                    async { discoverDahua(1500, found) }
                ).awaitAll()
            }
            found.values
                .sortedWith { a, b -> NetworkUtils.compareIps(a.ipAddress, b.ipAddress) }
                .mapIndexed { i, d -> d.copy(stt = i + 1) }
        } finally {
            runCatching { lock?.release() }
        }
    }

    suspend fun scanSubnet(
        context: Context,
        subnetInput: String,
        modeKey: String,
        includeArpOffline: Boolean,
        portTimeoutMs: Int,
        pingTimeoutMs: Int,
        onProgress: (LanScanProgress) -> Unit
    ): List<DeviceInfo> = withContext(Dispatchers.IO) {
        DeviceClassifier.ensureLoaded(context)
        val mode = NetworkConstants.SCAN_MODES[modeKey] ?: NetworkConstants.SCAN_MODES.getValue("deep")
        val targetIps = NetworkUtils.expandSubnet(subnetInput).distinct()
        if (targetIps.isEmpty()) {
            onProgress(LanScanProgress(0, 0, null, true))
            return@withContext emptyList()
        }

        val arpCache = NetworkUtils.loadArpCache().toMutableMap()
        val defaultGw = NetworkUtils.getDefaultGateway(context)
        val localIp = NetworkUtils.getLocalIpAddress(context)

        onProgress(LanScanProgress(0, targetIps.size))
        val multicastLock = acquireMulticastLock(context)

        val ssdpHints = ConcurrentHashMap<String, String>()
        val mdnsHints = ConcurrentHashMap<String, String>()
        val cameraDevices = ConcurrentHashMap<String, DeviceInfo>()

        try {
            if (mode.key == "deep") {
                coroutineScope {
                    listOf(
                        async { discoverSsdp(1500, ssdpHints) },
                        async { discoverMdns(1500, mdnsHints) },
                        async { discoverSadp(1300, cameraDevices) },
                        async { discoverOnvif(1300, cameraDevices) },
                        async { discoverDahua(1000, cameraDevices) }
                    ).awaitAll()
                }
            }

            val semHost = Semaphore(32)
            val semPort = Semaphore(96)
            val scanned = AtomicInteger(0)
            val discovered = ConcurrentHashMap<String, DeviceInfo>()

            cameraDevices.forEach { (ip, dev) ->
                discovered[ip] = dev
                onProgress(LanScanProgress(scanned.get(), targetIps.size, dev))
            }

            coroutineScope {
                targetIps.map { ip ->
                    async {
                        currentCoroutineContext().ensureActive()
                        semHost.withPermit {
                            val dev = probeHost(
                                ip = ip,
                                localIp = localIp,
                                defaultGw = defaultGw,
                                arpCache = arpCache,
                                ssdpHint = ssdpHints[ip],
                                mdnsHint = mdnsHints[ip],
                                existingCamera = cameraDevices[ip],
                                modePorts = mode.portList,
                                doPing = mode.doPing,
                                doHostname = mode.doHostname,
                                doHttp = mode.doHttp,
                                doDeepUdp = mode.key == "deep",
                                includeArpOffline = includeArpOffline,
                                portTimeoutMs = portTimeoutMs,
                                pingTimeoutMs = pingTimeoutMs,
                                semPort = semPort
                            )
                            val count = scanned.incrementAndGet()
                            if (dev != null) discovered[ip] = dev
                            onProgress(LanScanProgress(count, targetIps.size, dev))
                        }
                    }
                }.awaitAll()
            }

            if (includeArpOffline) {
                NetworkUtils.loadArpCache().forEach { (ip, mac) ->
                    if (!discovered.containsKey(ip) && !ip.startsWith("224.") && !ip.startsWith("239.") && !ip.endsWith(".255")) {
                        val prefix = if (mac.length >= 8) mac.substring(0, 8) else ""
                        val brand = DeviceClassifier.getBrand(mac)
                        val dev = DeviceInfo(
                            ipAddress = ip,
                            macAddress = mac,
                            brand = brand,
                            operatingSystem = "N/A",
                            deviceType = DeviceClassifier.refineGenericDevType(prefix, brand),
                            openPorts = "Chưa kết nối cổng",
                            hostname = "Không xác định",
                            pingMs = "--",
                            status = "Offline (ARP Cache)",
                            note = "ARP Cache",
                            timeDiscovered = nowTimeShort(),
                            isGateway = ip == defaultGw
                        )
                        discovered[ip] = dev
                        onProgress(LanScanProgress(targetIps.size, targetIps.size, dev))
                    }
                }
            }

            val sorted = discovered.values
                .sortedWith { a, b -> NetworkUtils.compareIps(a.ipAddress, b.ipAddress) }
                .mapIndexed { idx, d -> d.copy(stt = idx + 1) }

            onProgress(LanScanProgress(targetIps.size, targetIps.size, null, true))
            sorted
        } finally {
            runCatching { multicastLock?.release() }
        }
    }

    private fun acquireMulticastLock(context: Context): WifiManager.MulticastLock? = runCatching {
        val wm = context.applicationContext.getSystemService(Context.WIFI_SERVICE) as? WifiManager
        wm?.createMulticastLock("hachihi_discovery")?.apply {
            setReferenceCounted(false)
            acquire()
        }
    }.getOrNull()

    private suspend fun probeHost(
        ip: String,
        localIp: String,
        defaultGw: String,
        arpCache: Map<String, String>,
        ssdpHint: String?,
        mdnsHint: String?,
        existingCamera: DeviceInfo?,
        modePorts: IntArray,
        doPing: Boolean,
        doHostname: Boolean,
        doHttp: Boolean,
        doDeepUdp: Boolean,
        includeArpOffline: Boolean,
        portTimeoutMs: Int,
        pingTimeoutMs: Int,
        semPort: Semaphore
    ): DeviceInfo? {
        return try {
            val isSelf = ip == localIp
            val isGw = ip == defaultGw
            var pingAlive = false
            var pingMs: Double? = null

            if (isSelf) {
                pingAlive = true
                pingMs = 0.5
            } else if (doPing) {
                val start = System.nanoTime()
                pingAlive = runCatching { InetAddress.getByName(ip).isReachable(pingTimeoutMs) }.getOrDefault(false)
                if (pingAlive) pingMs = (System.nanoTime() - start) / 1_000_000.0
            }

            val openQuick = coroutineScope {
                NetworkConstants.QUICK_PORTS.map { port ->
                    async { if (semPort.withPermit { isTcpPortOpen(ip, port, portTimeoutMs) }) port else null }
                }.awaitAll().filterNotNull()
            }.toMutableSet()

            val inArp = arpCache.containsKey(ip)
            val hasDiscovery = !ssdpHint.isNullOrBlank() || !mdnsHint.isNullOrBlank() || existingCamera != null
            val isOnline = pingAlive || openQuick.isNotEmpty() || hasDiscovery || isSelf || isGw

            if (!isOnline && !(includeArpOffline && inArp)) return null

            val openPorts = openQuick.toMutableSet()
            if (isOnline && modePorts.size > NetworkConstants.QUICK_PORTS.size) {
                val remaining = modePorts.filter { it !in openQuick }
                openPorts.addAll(
                    coroutineScope {
                        remaining.map { port ->
                            async { if (semPort.withPermit { isTcpPortOpen(ip, port, portTimeoutMs) }) port else null }
                        }.awaitAll().filterNotNull()
                    }
                )
            }

            // On online hosts in deep mode, try NetBIOS (UDP 137) and SNMP (UDP 161) for hostname/sysDescr
            val nbnsPair = if (doDeepUdp && isOnline && !isSelf) queryNbns(ip) else null
            val snmpDescr = if (doDeepUdp && isOnline && !isSelf && (161 in openPorts || isGw)) querySnmpSysDescr(ip) else null

            val mac = existingCamera?.macAddress?.takeIf { it != "Không rõ" }
                ?: nbnsPair?.second
                ?: arpCache[ip]
                ?: "Không rõ"
            val macPrefix = if (mac.length >= 8 && mac != "Không rõ") mac.substring(0, 8).uppercase() else ""
            val initialBrand = existingCamera?.brand?.takeIf { it != "Không rõ" }
                ?: if (isSelf) android.os.Build.MANUFACTURER.replaceFirstChar { it.uppercase() }
                else DeviceClassifier.getBrand(mac)
            var classification = DeviceClassifier.classifyByPorts(openPorts, macPrefix, initialBrand)

            var hostname = existingCamera?.hostname?.takeIf { it != "Không xác định" } ?: "Không xác định"
            if (isSelf) {
                hostname = "${android.os.Build.MODEL} (This device)"
            } else if (hostname == "Không xác định") {
                if (!mdnsHint.isNullOrBlank()) hostname = mdnsHint.take(48)
                else if (!nbnsPair?.first.isNullOrBlank()) hostname = nbnsPair!!.first
                else if (doHostname) {
                    val resolved = runCatching {
                        val host = InetAddress.getByName(ip).canonicalHostName
                        if (host != ip && host.isNotBlank()) host else null
                    }.getOrNull()
                    if (resolved != null) hostname = resolved
                }
                if (hostname == "Không xác định" && !ssdpHint.isNullOrBlank()) hostname = ssdpHint.take(40)
            }
            classification = DeviceClassifier.refineByHostname(hostname, classification)

            var httpTitle = existingCamera?.webTitle ?: ""
            var httpServer = ""
            if (doHttp && openPorts.isNotEmpty()) {
                val info = grabHttpInfo(ip, openPorts)
                if (info.first.isNotBlank()) httpTitle = info.first
                httpServer = info.second
                val combined = "$httpTitle $httpServer ${ssdpHint ?: ""} ${snmpDescr ?: ""}".lowercase()
                when {
                    "hikvision" in combined -> classification = classification.copy(brand = "Hikvision", devType = "Camera / NVR (Web)", osOverride = "Embedded (Camera)")
                    "dahua" in combined -> classification = classification.copy(brand = "Dahua", devType = "Camera / NVR (Web)", osOverride = "Embedded (Camera)")
                    "mikrotik" in combined -> classification = classification.copy(brand = "MikroTik", devType = "Router/Gateway (Web)", osOverride = "RouterOS / Linux")
                    "synology" in combined -> classification = classification.copy(brand = "Synology", devType = "NAS (DSM Web)", osOverride = "NAS - Linux")
                }
            }

            if (classification.brand == "Không rõ" || classification.brand == "Linux Host") {
                DeviceClassifier.inferBrandFromText(hostname, httpTitle, httpServer, ssdpHint ?: "", snmpDescr ?: "")?.let { inferred ->
                    classification = classification.copy(brand = inferred)
                }
            }

            var devType = existingCamera?.deviceType ?: classification.devType
            var note = snmpDescr?.take(60) ?: ""
            if (isSelf) devType = "Điện thoại Android (Máy này)"
            else if (isGw) {
                devType = "Router/Gateway Chính"
                if (note.isBlank()) note = "Default gateway"
            } else if (devType == "Thiết bị mạng / Khác") {
                devType = DeviceClassifier.refineGenericDevType(macPrefix, classification.brand)
                if (ip.endsWith(".1")) {
                    devType = "Router/Gateway (.1)"
                    if (note.isBlank()) note = "IP .1 heuristic"
                }
            }

            val osGuess = when {
                isSelf -> "Android ${android.os.Build.VERSION.RELEASE}"
                !classification.osOverride.isNullOrBlank() -> classification.osOverride!!
                isGw -> "Router / Embedded Linux"
                pingAlive -> "Online Host"
                else -> "N/A"
            }

            val sortedPorts = openPorts.sorted()
            val portsStr = if (sortedPorts.isNotEmpty()) {
                sortedPorts.joinToString(", ") { "$it(${DeviceClassifier.getServiceName(it)})" }
            } else existingCamera?.openPorts ?: "Không có cổng mở"

            val status = when {
                isSelf -> "Online (Local)"
                pingAlive -> "Online (Ping)"
                openPorts.isNotEmpty() -> "Online (TCP)"
                existingCamera != null -> existingCamera.status
                hasDiscovery -> "Online (mDNS/SSDP)"
                isGw -> "Online (Gateway)"
                else -> "Offline (ARP)"
            }

            DeviceInfo(
                ipAddress = ip,
                macAddress = mac,
                brand = classification.brand,
                operatingSystem = osGuess,
                deviceType = devType,
                openPorts = portsStr,
                webTitle = httpTitle,
                hostname = hostname,
                pingMs = pingMs?.let { String.format("%.1f", it) } ?: "N/A",
                status = status,
                note = note,
                timeDiscovered = nowTimeShort(),
                isGateway = isGw
            )
        } catch (_: Exception) {
            null
        }
    }

    private fun isTcpPortOpen(ip: String, port: Int, timeoutMs: Int): Boolean = try {
        Socket().use { it.connect(InetSocketAddress(ip, port), timeoutMs); true }
    } catch (_: Exception) {
        false
    }

    private fun grabHttpInfo(ip: String, openPorts: Set<Int>): Pair<String, String> {
        for ((port, scheme) in NetworkConstants.HTTP_PROBE_PORTS) {
            if (port !in openPorts) continue
            try {
                val conn = (URL("$scheme://$ip:$port/").openConnection() as HttpURLConnection).apply {
                    connectTimeout = 900
                    readTimeout = 900
                    instanceFollowRedirects = false
                    requestMethod = "GET"
                    setRequestProperty("User-Agent", "HachihiScanner/3.0")
                }
                val server = conn.getHeaderField("Server") ?: ""
                val body = runCatching {
                    val stream = if (conn.responseCode in 200..399) conn.inputStream else conn.errorStream
                    stream?.let { s ->
                        BufferedReader(InputStreamReader(s, Charsets.UTF_8)).use { rd ->
                            val buf = CharArray(4096)
                            val n = rd.read(buf)
                            if (n > 0) String(buf, 0, n) else ""
                        }
                    } ?: ""
                }.getOrDefault("")
                conn.disconnect()
                val title = Regex("""<title[^>]*>(.*?)</title>""", setOf(RegexOption.IGNORE_CASE, RegexOption.DOT_MATCHES_ALL))
                    .find(body)?.groupValues?.get(1)?.replace(Regex("\\s+"), " ")?.trim()?.take(80) ?: ""
                if (title.isNotBlank() || server.isNotBlank()) return title to server
            } catch (_: Exception) {
            }
        }
        return "" to ""
    }

    private fun discoverSsdp(timeoutMs: Int, outHints: ConcurrentHashMap<String, String>) {
        runCatching {
            DatagramSocket().use { socket ->
                socket.soTimeout = 350
                val msg = ("M-SEARCH * HTTP/1.1\r\nHOST: 239.255.255.250:1900\r\nMAN: \"ssdp:discover\"\r\nMX: 1\r\nST: ssdp:all\r\n\r\n").toByteArray(Charsets.UTF_8)
                socket.send(DatagramPacket(msg, msg.size, InetAddress.getByName("239.255.255.250"), 1900))
                val deadline = System.currentTimeMillis() + timeoutMs
                val buf = ByteArray(2048)
                while (System.currentTimeMillis() < deadline) {
                    val resp = DatagramPacket(buf, buf.size)
                    try {
                        socket.receive(resp)
                        val ip = resp.address.hostAddress ?: continue
                        val text = String(resp.data, 0, resp.length, Charsets.UTF_8)
                        val server = Regex("""(?im)^SERVER:\s*(.+)$""").find(text)?.groupValues?.get(1)?.trim() ?: ""
                        if (server.isNotBlank()) outHints.putIfAbsent(ip, server)
                    } catch (_: Exception) {
                    }
                }
            }
        }
    }

    /** Multicast DNS query for _services._dns-sd._udp.local (224.0.0.251:5353). */
    private fun discoverMdns(timeoutMs: Int, outHints: ConcurrentHashMap<String, String>) {
        runCatching {
            MulticastSocket().use { socket ->
                socket.soTimeout = 350
                val group = InetAddress.getByName("224.0.0.251")
                val query = buildMdnsPtrQuery("_services._dns-sd._udp.local")
                socket.send(DatagramPacket(query, query.size, group, 5353))
                val deadline = System.currentTimeMillis() + timeoutMs
                val buf = ByteArray(1500)
                while (System.currentTimeMillis() < deadline) {
                    val resp = DatagramPacket(buf, buf.size)
                    try {
                        socket.receive(resp)
                        val ip = resp.address.hostAddress ?: continue
                        val ascii = String(resp.data, 0, resp.length, Charsets.ISO_8859_1)
                        val match = Regex("""([A-Za-z0-9][A-Za-z0-9\-_]{2,32})""").findAll(ascii)
                            .map { it.value }
                            .firstOrNull { !it.equals("local", true) && !it.startsWith("_") && it.any { c -> c.isLetter() } }
                        if (!match.isNullOrBlank()) outHints.putIfAbsent(ip, match)
                    } catch (_: Exception) {
                    }
                }
            }
        }
    }

    private fun buildMdnsPtrQuery(name: String): ByteArray {
        val out = ByteArrayOutputStream()
        out.write(byteArrayOf(0, 0, 0, 0, 0, 1, 0, 0, 0, 0, 0, 0))
        name.split('.').forEach { label ->
            val b = label.toByteArray(Charsets.UTF_8)
            out.write(b.size)
            out.write(b)
        }
        out.write(0)
        out.write(byteArrayOf(0, 12, 0, 1)) // PTR, IN
        return out.toByteArray()
    }

    /** NetBIOS Node Status request (UDP 137) returning Pair(hostname, mac). */
    private fun queryNbns(ip: String): Pair<String, String?>? = runCatching {
        val req = byteArrayOf(
            0x82.toByte(), 0x28, 0x00, 0x00, 0x00, 0x01, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00,
            0x20, 0x43, 0x4B, 0x41, 0x41, 0x41, 0x41, 0x41, 0x41, 0x41, 0x41, 0x41, 0x41, 0x41,
            0x41, 0x41, 0x41, 0x41, 0x41, 0x41, 0x41, 0x41, 0x41, 0x41, 0x41, 0x41, 0x41, 0x41,
            0x41, 0x41, 0x41, 0x41, 0x41, 0x00, 0x00, 0x21, 0x00, 0x01
        )
        DatagramSocket().use { socket ->
            socket.soTimeout = 350
            val addr = InetAddress.getByName(ip)
            socket.send(DatagramPacket(req, req.size, addr, 137))
            val buf = ByteArray(1024)
            val resp = DatagramPacket(buf, buf.size)
            socket.receive(resp)
            if (resp.length < 57) return null
            val nameCount = resp.data[56].toInt() and 0xFF
            if (nameCount <= 0 || resp.length < 57 + 18) return null
            val host = String(resp.data, 57, 15, Charsets.US_ASCII).trim()
            val macOffset = 57 + nameCount * 18
            val mac = if (resp.length >= macOffset + 6) {
                (0..5).joinToString(":") { "%02X".format(resp.data[macOffset + it]) }
                    .takeIf { it != "00:00:00:00:00:00" }
            } else null
            if (host.isNotBlank()) host to mac else null
        }
    }.getOrNull()

    /** Minimal SNMPv1 GET request for sysDescr (1.3.6.1.2.1.1.1.0) using community "public". */
    private fun querySnmpSysDescr(ip: String): String? = runCatching {
        val packet = byteArrayOf(
            0x30, 0x26,
            0x02, 0x01, 0x00, // version v1
            0x04, 0x06, 'p'.code.toByte(), 'u'.code.toByte(), 'b'.code.toByte(), 'l'.code.toByte(), 'i'.code.toByte(), 'c'.code.toByte(),
            0xA0.toByte(), 0x19,
            0x02, 0x01, 0x01, // request-id
            0x02, 0x01, 0x00, // error-status
            0x02, 0x01, 0x00, // error-index
            0x30, 0x0E, 0x30, 0x0C,
            0x06, 0x08, 0x2B, 0x06, 0x01, 0x02, 0x01, 0x01, 0x01, 0x00,
            0x05, 0x00
        )
        DatagramSocket().use { socket ->
            socket.soTimeout = 400
            socket.send(DatagramPacket(packet, packet.size, InetAddress.getByName(ip), 161))
            val buf = ByteArray(1024)
            val resp = DatagramPacket(buf, buf.size)
            socket.receive(resp)
            val text = String(resp.data, 0, resp.length, Charsets.ISO_8859_1)
            Regex("""[A-Za-z0-9][A-Za-z0-9\s\.\-\(\)/:,_]{8,80}""").findAll(text)
                .map { it.value.trim() }
                .firstOrNull { !it.equals("public", true) }
        }
    }.getOrNull()

    /** Hikvision SADP discovery (UDP multicast 239.255.255.250:37020). */
    private fun discoverSadp(timeoutMs: Int, outDevices: ConcurrentHashMap<String, DeviceInfo>) {
        runCatching {
            DatagramSocket().use { socket ->
                socket.broadcast = true
                socket.soTimeout = 350
                val probe = """<?xml version="1.0" encoding="utf-8"?><Probe><Uuid>HACHIHI-ANDROID-SADP</Uuid><Types>inquiry</Types></Probe>"""
                    .toByteArray(Charsets.UTF_8)
                socket.send(DatagramPacket(probe, probe.size, InetAddress.getByName("239.255.255.250"), 37020))
                val deadline = System.currentTimeMillis() + timeoutMs
                val buf = ByteArray(4096)
                while (System.currentTimeMillis() < deadline) {
                    val resp = DatagramPacket(buf, buf.size)
                    try {
                        socket.receive(resp)
                        val xml = String(resp.data, 0, resp.length, Charsets.UTF_8)
                        val ip = Regex("""<IPv4Address>(.*?)</IPv4Address>""").find(xml)?.groupValues?.get(1)?.trim()
                            ?: resp.address.hostAddress ?: continue
                        val mac = Regex("""<MAC>(.*?)</MAC>""").find(xml)?.groupValues?.get(1)?.trim()?.uppercase()?.replace('-', ':')
                            ?: "Không rõ"
                        val desc = Regex("""<DeviceDescription>(.*?)</DeviceDescription>""").find(xml)?.groupValues?.get(1)?.trim()
                            ?: "Hikvision Camera/NVR"
                        outDevices[ip] = DeviceInfo(
                            ipAddress = ip,
                            macAddress = mac,
                            brand = "Hikvision",
                            operatingSystem = "Embedded (Camera)",
                            deviceType = "Camera / NVR (SADP)",
                            openPorts = "8000(Hikvision SDK)",
                            webTitle = desc,
                            hostname = desc,
                            status = "Online (SADP)",
                            timeDiscovered = nowTimeShort()
                        )
                    } catch (_: Exception) {
                    }
                }
            }
        }
    }

    /** ONVIF Profile S WS-Discovery (UDP multicast 239.255.255.250:3702). */
    private fun discoverOnvif(timeoutMs: Int, outDevices: ConcurrentHashMap<String, DeviceInfo>) {
        runCatching {
            DatagramSocket().use { socket ->
                socket.soTimeout = 350
                val probe = """<?xml version="1.0" encoding="UTF-8"?><e:Envelope xmlns:e="http://www.w3.org/2003/05/soap-envelope" xmlns:w="http://schemas.xmlsoap.org/ws/2004/08/addressing" xmlns:d="http://schemas.xmlsoap.org/ws/2005/04/discovery" xmlns:dn="http://www.onvif.org/ver10/network/wsdl"><e:Header><w:MessageID>uuid:hachihi-onvif</w:MessageID><w:To>urn:schemas-xmlsoap-org:ws:2005:04:discovery</w:To><w:Action>http://schemas.xmlsoap.org/ws/2005/04/discovery/Probe</w:Action></e:Header><e:Body><d:Probe><d:Types>dn:NetworkVideoTransmitter</d:Types></d:Probe></e:Body></e:Envelope>"""
                    .toByteArray(Charsets.UTF_8)
                socket.send(DatagramPacket(probe, probe.size, InetAddress.getByName("239.255.255.250"), 3702))
                val deadline = System.currentTimeMillis() + timeoutMs
                val buf = ByteArray(4096)
                while (System.currentTimeMillis() < deadline) {
                    val resp = DatagramPacket(buf, buf.size)
                    try {
                        socket.receive(resp)
                        val ip = resp.address.hostAddress ?: continue
                        val xml = String(resp.data, 0, resp.length, Charsets.UTF_8)
                        val scopes = Regex("""<d:Scopes>(.*?)</d:Scopes>""", RegexOption.DOT_MATCHES_ALL).find(xml)?.groupValues?.get(1) ?: ""
                        val name = Regex("""name/([^ \r\n]+)""").find(scopes)?.groupValues?.get(1) ?: "ONVIF Camera"
                        outDevices.putIfAbsent(
                            ip,
                            DeviceInfo(
                                ipAddress = ip,
                                brand = DeviceClassifier.inferBrandFromText(scopes) ?: "ONVIF",
                                operatingSystem = "Embedded (Camera)",
                                deviceType = "Camera IP (ONVIF)",
                                openPorts = "8899(ONVIF Camera), 554(RTSP)",
                                webTitle = name,
                                hostname = name,
                                status = "Online (ONVIF)",
                                timeDiscovered = nowTimeShort()
                            )
                        )
                    } catch (_: Exception) {
                    }
                }
            }
        }
    }

    /** Dahua UDP discovery (239.255.255.251:37810). */
    private fun discoverDahua(timeoutMs: Int, outDevices: ConcurrentHashMap<String, DeviceInfo>) {
        runCatching {
            DatagramSocket().use { socket ->
                socket.soTimeout = 350
                val payload = """{"method":"DHDiscover.search","params":{"mac":"","uni":1}}""".toByteArray(Charsets.UTF_8)
                val header = ByteArray(32 + payload.size)
                header[0] = 0x20
                header[16] = (payload.size and 0xFF).toByte()
                header[17] = ((payload.size ushr 8) and 0xFF).toByte()
                System.arraycopy(payload, 0, header, 32, payload.size)
                socket.send(DatagramPacket(header, header.size, InetAddress.getByName("239.255.255.251"), 37810))
                val deadline = System.currentTimeMillis() + timeoutMs
                val buf = ByteArray(4096)
                while (System.currentTimeMillis() < deadline) {
                    val resp = DatagramPacket(buf, buf.size)
                    try {
                        socket.receive(resp)
                        val ip = resp.address.hostAddress ?: continue
                        val text = String(resp.data, 0, resp.length, Charsets.UTF_8)
                        val mac = Regex("""([0-9A-Fa-f]{2}[:-]){5}[0-9A-Fa-f]{2}""").find(text)?.value?.uppercase()?.replace('-', ':') ?: "Không rõ"
                        outDevices.putIfAbsent(
                            ip,
                            DeviceInfo(
                                ipAddress = ip,
                                macAddress = mac,
                                brand = "Dahua",
                                operatingSystem = "Embedded (Camera)",
                                deviceType = "Camera / NVR (Dahua)",
                                openPorts = "37777(Dahua DVR/NVR)",
                                hostname = "Dahua Camera/NVR",
                                status = "Online (Dahua)",
                                timeDiscovered = nowTimeShort()
                            )
                        )
                    } catch (_: Exception) {
                    }
                }
            }
        }
    }
}
