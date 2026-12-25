package com.hachihi.networkscanner.engine

import com.hachihi.networkscanner.core.AppInfo
import com.hachihi.networkscanner.core.DeviceClassifier
import com.hachihi.networkscanner.core.NetworkConstants
import com.hachihi.networkscanner.core.NetworkUtils
import com.hachihi.networkscanner.model.GeoIpResult
import com.hachihi.networkscanner.model.SslCertInfo
import com.hachihi.networkscanner.model.WanPortResult
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.async
import kotlinx.coroutines.awaitAll
import kotlinx.coroutines.coroutineScope
import kotlinx.coroutines.sync.Semaphore
import kotlinx.coroutines.sync.withPermit
import kotlinx.coroutines.withContext
import org.json.JSONObject
import java.io.BufferedReader
import java.io.InputStreamReader
import java.net.HttpURLConnection
import java.net.InetAddress
import java.net.InetSocketAddress
import java.net.Socket
import java.net.URL
import java.security.cert.X509Certificate
import java.text.SimpleDateFormat
import java.util.Date
import java.util.Locale
import java.util.concurrent.ConcurrentHashMap
import java.util.concurrent.TimeUnit
import javax.net.ssl.SNIHostName
import javax.net.ssl.SSLSocket
import javax.net.ssl.SSLSocketFactory

class WanScanEngine {
    private data class CacheEntry(val result: GeoIpResult, val timestampMs: Long)
    private val geoCache = ConcurrentHashMap<String, CacheEntry>()
    private val cacheTtlMs = 6L * 60L * 60L * 1000L

    suspend fun scanPorts(
        target: String,
        ports: List<Int>,
        timeoutMs: Int = NetworkConstants.WAN_PORT_TIMEOUT_MS,
        onPortDone: (WanPortResult, Int, Int) -> Unit
    ): List<WanPortResult> = withContext(Dispatchers.IO) {
        val clean = NetworkUtils.cleanTargetHost(target)
        val resolvedIp = runCatching { InetAddress.getByName(clean).hostAddress }.getOrNull() ?: clean
        val sem = Semaphore(minOf(20, maxOf(4, ports.size)))
        var done = 0
        val lock = Any()

        coroutineScope {
            ports.map { port ->
                async {
                    sem.withPermit {
                        val res = checkWanPort(resolvedIp, port, timeoutMs)
                        val count = synchronized(lock) { ++done }
                        onPortDone(res, count, ports.size)
                        res
                    }
                }
            }.awaitAll()
        }.sortedBy { it.port }
    }

    private fun checkWanPort(ip: String, port: Int, timeoutMs: Int): WanPortResult {
        val svc = DeviceClassifier.getServiceName(port)
        val start = System.nanoTime()
        return try {
            Socket().use { socket ->
                socket.connect(InetSocketAddress(ip, port), timeoutMs)
                val latency = (System.nanoTime() - start) / 1_000_000.0
                val banner = grabBanner(socket, port)
                WanPortResult(port, true, "OPEN", svc, latency, banner, "TCP Connect OK")
            }
        } catch (e: java.net.SocketTimeoutException) {
            WanPortResult(port, false, "TIMEOUT", svc, statusReason = "Timed out / Filtered")
        } catch (e: java.net.ConnectException) {
            WanPortResult(port, false, "CLOSED", svc, statusReason = "Connection refused")
        } catch (e: Exception) {
            WanPortResult(port, false, "FILTERED", svc, statusReason = e.message ?: "Unreachable")
        }
    }

    private fun grabBanner(socket: Socket, port: Int): String {
        return runCatching {
            socket.soTimeout = 700
            if (port in NetworkConstants.HTTP_WAN_PORTS) {
                socket.getOutputStream().write("HEAD / HTTP/1.0\r\nHost: localhost\r\n\r\n".toByteArray())
            }
            val buf = ByteArray(256)
            val n = socket.getInputStream().read(buf)
            if (n > 0) String(buf, 0, n, Charsets.UTF_8).replace(Regex("[\\r\\n]+"), " ").trim().take(80)
            else ""
        }.getOrDefault("")
    }

    suspend fun lookupMyPublicIp(): String = withContext(Dispatchers.IO) {
        val endpoints = listOf("https://api.ipify.org", "https://icanhazip.com", "https://ifconfig.me/ip")
        for (url in endpoints) {
            val ip = runCatching { httpGet(url, 3000).trim() }.getOrNull()
            if (!ip.isNullOrBlank() && ip.length <= 45) return@withContext ip
        }
        ""
    }

    suspend fun lookupGeoIp(ipOrTarget: String): GeoIpResult = withContext(Dispatchers.IO) {
        val clean = NetworkUtils.cleanTargetHost(ipOrTarget)
        if (clean.isBlank()) return@withContext GeoIpResult()
        val ip = runCatching { InetAddress.getByName(clean).hostAddress }.getOrNull() ?: clean

        if (NetworkUtils.isPrivateOrBogonIp(ip)) {
            return@withContext GeoIpResult(
                ipAddress = ip,
                country = "Private LAN / Localhost",
                countryCode = "LAN",
                city = "Local Network",
                isp = "Gateway Router / Internal",
                organization = "RFC 1918 Private IP",
                asNumber = "N/A",
                ipType = "Private IP",
                cachedSource = "Local detection"
            )
        }

        geoCache[ip]?.let { entry ->
            if (System.currentTimeMillis() - entry.timestampMs < cacheTtlMs) {
                return@withContext entry.result.copy(cachedSource = "Memory Cache")
            }
        }

        // Tier 1: ipapi.is
        val tier1 = runCatching {
            val raw = httpGet("https://api.ipapi.is/?q=$ip", 3500)
            val j = JSONObject(raw)
            val loc = j.optJSONObject("location")
            val asn = j.optJSONObject("asn")
            val comp = j.optJSONObject("company")
            GeoIpResult(
                ipAddress = ip,
                country = loc?.optString("country", "") ?: "",
                countryCode = loc?.optString("country_code", "") ?: "",
                city = loc?.optString("city", "") ?: "",
                region = loc?.optString("state", "") ?: "",
                asNumber = asn?.optInt("asn", 0)?.takeIf { it > 0 }?.let { "AS$it" } ?: "",
                asName = asn?.optString("org", "") ?: "",
                organization = comp?.optString("name", "") ?: "",
                isp = comp?.optString("name", "")?.ifBlank { asn?.optString("org", "") ?: "" } ?: "",
                ipType = comp?.optString("type", "") ?: "",
                isVpn = j.optBoolean("is_vpn", false),
                isProxy = j.optBoolean("is_proxy", false),
                isTor = j.optBoolean("is_tor", false),
                isDatacenter = j.optBoolean("is_datacenter", false),
                timezone = loc?.optString("timezone", "") ?: "",
                cachedSource = "ipapi.is"
            )
        }.getOrNull()

        if (tier1 != null && (tier1.country.isNotBlank() || tier1.isp.isNotBlank())) {
            geoCache[ip] = CacheEntry(tier1, System.currentTimeMillis())
            return@withContext tier1
        }

        // Tier 2: ipinfo.io
        val tier2 = runCatching {
            val raw = httpGet("https://ipinfo.io/$ip/json", 3500)
            val j = JSONObject(raw)
            val org = j.optString("org", "")
            val asNum = if (org.startsWith("AS")) org.substringBefore(' ') else ""
            val isp = if (org.startsWith("AS") && org.contains(' ')) org.substringAfter(' ') else org
            GeoIpResult(
                ipAddress = ip,
                country = j.optString("country", ""),
                countryCode = j.optString("country", ""),
                city = j.optString("city", ""),
                region = j.optString("region", ""),
                asNumber = asNum,
                isp = isp,
                organization = isp,
                timezone = j.optString("timezone", ""),
                cachedSource = "ipinfo.io"
            )
        }.getOrNull()

        if (tier2 != null && (tier2.country.isNotBlank() || tier2.isp.isNotBlank())) {
            geoCache[ip] = CacheEntry(tier2, System.currentTimeMillis())
            return@withContext tier2
        }

        // Tier 3: ipwho.is
        val tier3 = runCatching {
            val raw = httpGet("https://ipwho.is/$ip", 3500)
            val j = JSONObject(raw)
            val conn = j.optJSONObject("connection")
            GeoIpResult(
                ipAddress = ip,
                country = j.optString("country", ""),
                countryCode = j.optString("country_code", ""),
                city = j.optString("city", ""),
                region = j.optString("region", ""),
                isp = conn?.optString("isp", "") ?: "",
                organization = conn?.optString("org", "") ?: "",
                asNumber = conn?.optInt("asn", 0)?.takeIf { it > 0 }?.let { "AS$it" } ?: "",
                cachedSource = "ipwho.is"
            )
        }.getOrNull()

        if (tier3 != null) {
            geoCache[ip] = CacheEntry(tier3, System.currentTimeMillis())
            return@withContext tier3
        }
        GeoIpResult(ipAddress = ip, cachedSource = "Unavailable")
    }

    suspend fun inspectSsl(target: String, port: Int = 443): SslCertInfo = withContext(Dispatchers.IO) {
        val clean = NetworkUtils.cleanTargetHost(target)
        val df = SimpleDateFormat("yyyy-MM-dd", Locale.US)
        try {
            val factory = SSLSocketFactory.getDefault() as SSLSocketFactory
            Socket().use { raw ->
                raw.connect(InetSocketAddress(clean, port), 4000)
                (factory.createSocket(raw, clean, port, true) as SSLSocket).use { ssl ->
                    ssl.soTimeout = 4000
                    runCatching {
                        val params = ssl.sslParameters
                        params.serverNames = listOf(SNIHostName(clean))
                        ssl.sslParameters = params
                    }
                    ssl.startHandshake()
                    val session = ssl.session
                    val cert = session.peerCertificates.firstOrNull() as? X509Certificate
                        ?: return@withContext SslCertInfo(hasSsl = true, success = false, error = "No X.509 certificate")
                    val daysLeft = TimeUnit.MILLISECONDS.toDays(cert.notAfter.time - Date().time).toInt()
                    val sans = runCatching {
                        cert.subjectAlternativeNames?.mapNotNull { it.getOrNull(1)?.toString() }?.take(6)?.joinToString(", ")
                    }.getOrNull() ?: ""
                    SslCertInfo(
                        hasSsl = true,
                        success = true,
                        tlsVersion = session.protocol,
                        cipher = session.cipherSuite,
                        subject = cert.subjectX500Principal.name,
                        issuer = cert.issuerX500Principal.name,
                        validFrom = df.format(cert.notBefore),
                        validTo = df.format(cert.notAfter),
                        daysRemaining = daysLeft,
                        serialNumber = cert.serialNumber.toString(16).uppercase(Locale.US),
                        subjectAltNames = sans
                    )
                }
            }
        } catch (e: Exception) {
            SslCertInfo(hasSsl = false, success = false, error = e.message ?: "TLS handshake failed")
        }
    }

    private fun httpGet(urlStr: String, timeoutMs: Int): String {
        val conn = (URL(urlStr).openConnection() as HttpURLConnection).apply {
            requestMethod = "GET"
            connectTimeout = timeoutMs
            readTimeout = timeoutMs
            setRequestProperty("User-Agent", AppInfo.USER_AGENT)
        }
        return try {
            BufferedReader(InputStreamReader(conn.inputStream, Charsets.UTF_8)).use { it.readText() }
        } finally {
            conn.disconnect()
        }
    }
}
