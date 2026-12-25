package com.hachihi.networkscanner.engine

import com.hachihi.networkscanner.core.AppInfo
import com.hachihi.networkscanner.core.SpeedMath
import com.hachihi.networkscanner.model.SpeedResult
import com.hachihi.networkscanner.model.nowTimestamp
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.async
import kotlinx.coroutines.awaitAll
import kotlinx.coroutines.coroutineScope
import kotlinx.coroutines.currentCoroutineContext
import kotlinx.coroutines.ensureActive
import kotlinx.coroutines.withContext
import java.net.HttpURLConnection
import java.net.URL
import java.util.concurrent.atomic.AtomicBoolean
import java.util.concurrent.atomic.AtomicLong
import kotlin.math.abs

data class SpeedTestProgress(
    val phase: String, // ping, download, upload, done
    val currentMbps: Double = 0.0,
    val pingMs: Double = 0.0,
    val jitterMs: Double = 0.0,
    val downMbps: Double = 0.0,
    val upMbps: Double = 0.0,
    val bloatMs: Double = -1.0,
    val grade: String = "--",
    val fraction: Float = 0f
)

class SpeedTestEngine {
    private val pingUrl = "https://speed.cloudflare.com/__down?bytes=0"
    private val downUrl = "https://speed.cloudflare.com/__down?bytes=15000000"
    private val upUrl = "https://speed.cloudflare.com/__up"

    suspend fun runSpeedTest(
        ssid: String,
        band: String,
        rssi: Int,
        channel: Int,
        onProgress: (SpeedTestProgress) -> Unit
    ): SpeedResult = withContext(Dispatchers.IO) {
        // 1. Ping & Jitter
        val pings = mutableListOf<Double>()
        for (i in 0 until 8) {
            currentCoroutineContext().ensureActive()
            val ms = measurePingMs()
            if (ms > 0) pings.add(ms)
            onProgress(
                SpeedTestProgress(
                    phase = "ping",
                    pingMs = if (pings.isNotEmpty()) pings.minOrNull() ?: 0.0 else 0.0,
                    jitterMs = calcJitter(pings),
                    fraction = (i + 1) / 8f * 0.15f
                )
            )
        }
        val basePing = if (pings.isNotEmpty()) pings.sorted()[pings.size / 4] else 0.0
        val jitter = calcJitter(pings)

        // 2. Download (3 parallel streams for ~5.5s + loaded ping probe for bufferbloat)
        val downBytes = AtomicLong(0L)
        val downTimes = mutableListOf<Double>()
        val downCounts = mutableListOf<Long>()
        val loadedPings = mutableListOf<Double>()
        val downloading = AtomicBoolean(true)
        val downStartNs = System.nanoTime()

        coroutineScope {
            val workers = (0 until 3).map {
                async {
                    val buf = ByteArray(32 * 1024)
                    while (downloading.get()) {
                        currentCoroutineContext().ensureActive()
                        runCatching {
                            val conn = (URL(downUrl).openConnection() as HttpURLConnection).apply {
                                connectTimeout = 4000
                                readTimeout = 6000
                                setRequestProperty("User-Agent", AppInfo.USER_AGENT)
                            }
                            try {
                                conn.inputStream.use { s ->
                                    while (downloading.get()) {
                                        val n = s.read(buf)
                                        if (n <= 0) break
                                        downBytes.addAndGet(n.toLong())
                                    }
                                }
                            } finally {
                                conn.disconnect()
                            }
                        }
                    }
                }
            }
            val sampler = async {
                val endMs = System.currentTimeMillis() + 5500
                var lastPingAt = 0L
                while (System.currentTimeMillis() < endMs) {
                    currentCoroutineContext().ensureActive()
                    kotlinx.coroutines.delay(250)
                    val elapsedSec = (System.nanoTime() - downStartNs) / 1e9
                    val totalB = downBytes.get()
                    downTimes.add(elapsedSec)
                    downCounts.add(totalB)
                    val instMbps = if (elapsedSec > 0.2) (totalB * 8.0 / elapsedSec / 1e6) else 0.0
                    if (System.currentTimeMillis() - lastPingAt > 900) {
                        lastPingAt = System.currentTimeMillis()
                        val lp = measurePingMs()
                        if (lp > 0) loadedPings.add(lp)
                    }
                    onProgress(
                        SpeedTestProgress(
                            phase = "download",
                            currentMbps = instMbps,
                            pingMs = basePing,
                            jitterMs = jitter,
                            fraction = 0.15f + (elapsedSec / 5.5).toFloat().coerceIn(0f, 1f) * 0.45f
                        )
                    )
                }
                downloading.set(false)
            }
            sampler.await()
            workers.forEach { it.cancel() }
        }

        val finalDown = SpeedMath.trimmedSliceMean(downTimes, downCounts, 0.8, 0.5, 1)
            .takeIf { it > 0 }
            ?: run {
                val t = downTimes.lastOrNull() ?: 1.0
                val c = downCounts.lastOrNull() ?: 0L
                if (t > 0) c * 8.0 / t / 1e6 else 0.0
            }

        // 3. Upload (2 parallel streams for ~4.5s)
        val upBytes = AtomicLong(0L)
        val upTimes = mutableListOf<Double>()
        val upCounts = mutableListOf<Long>()
        val uploading = AtomicBoolean(true)
        val upStartNs = System.nanoTime()
        val payload = ByteArray(256 * 1024)

        coroutineScope {
            val workers = (0 until 2).map {
                async {
                    while (uploading.get()) {
                        currentCoroutineContext().ensureActive()
                        runCatching {
                            val conn = (URL(upUrl).openConnection() as HttpURLConnection).apply {
                                requestMethod = "POST"
                                doOutput = true
                                connectTimeout = 4000
                                readTimeout = 6000
                                setFixedLengthStreamingMode(payload.size)
                                setRequestProperty("Content-Type", "application/octet-stream")
                                setRequestProperty("User-Agent", AppInfo.USER_AGENT)
                            }
                            try {
                                conn.outputStream.use { os ->
                                    os.write(payload)
                                    os.flush()
                                }
                                upBytes.addAndGet(payload.size.toLong())
                                conn.responseCode
                            } finally {
                                conn.disconnect()
                            }
                        }
                    }
                }
            }
            val sampler = async {
                val endMs = System.currentTimeMillis() + 4500
                while (System.currentTimeMillis() < endMs) {
                    currentCoroutineContext().ensureActive()
                    kotlinx.coroutines.delay(250)
                    val elapsedSec = (System.nanoTime() - upStartNs) / 1e9
                    val totalB = upBytes.get()
                    upTimes.add(elapsedSec)
                    upCounts.add(totalB)
                    val instMbps = if (elapsedSec > 0.2) (totalB * 8.0 / elapsedSec / 1e6) else 0.0
                    onProgress(
                        SpeedTestProgress(
                            phase = "upload",
                            currentMbps = instMbps,
                            pingMs = basePing,
                            jitterMs = jitter,
                            downMbps = finalDown,
                            fraction = 0.60f + (elapsedSec / 4.5).toFloat().coerceIn(0f, 1f) * 0.40f
                        )
                    )
                }
                uploading.set(false)
            }
            sampler.await()
            workers.forEach { it.cancel() }
        }

        val finalUp = SpeedMath.trimmedSliceMean(upTimes, upCounts, 0.5, 0.5, 1)
            .takeIf { it > 0 }
            ?: run {
                val t = upTimes.lastOrNull() ?: 1.0
                val c = upCounts.lastOrNull() ?: 0L
                if (t > 0) c * 8.0 / t / 1e6 else 0.0
            }

        val bloat = if (basePing > 0 && loadedPings.isNotEmpty()) {
            maxOf(0.0, loadedPings.average() - basePing)
        } else -1.0
        val grade = SpeedMath.gradeOf(bloat)

        onProgress(
            SpeedTestProgress(
                phase = "done",
                currentMbps = finalDown,
                pingMs = basePing,
                jitterMs = jitter,
                downMbps = finalDown,
                upMbps = finalUp,
                bloatMs = bloat,
                grade = grade,
                fraction = 1f
            )
        )

        SpeedResult(
            timeLabel = nowTimestamp(),
            server = "Cloudflare Edge",
            pingMs = basePing,
            jitterMs = jitter,
            downMbps = finalDown,
            upMbps = finalUp,
            bloatMs = bloat,
            grade = grade,
            ssid = ssid,
            band = band,
            rssi = rssi,
            channel = channel
        )
    }

    private fun measurePingMs(): Double = runCatching {
        val start = System.nanoTime()
        val conn = (URL(pingUrl).openConnection() as HttpURLConnection).apply {
            requestMethod = "HEAD"
            connectTimeout = 2000
            readTimeout = 2000
            setRequestProperty("User-Agent", AppInfo.USER_AGENT)
        }
        try {
            conn.responseCode
            (System.nanoTime() - start) / 1_000_000.0
        } finally {
            conn.disconnect()
        }
    }.getOrDefault(-1.0)

    private fun calcJitter(pings: List<Double>): Double {
        if (pings.size < 2) return 0.0
        var sum = 0.0
        for (i in 1 until pings.size) sum += abs(pings[i] - pings[i - 1])
        return sum / (pings.size - 1)
    }
}
