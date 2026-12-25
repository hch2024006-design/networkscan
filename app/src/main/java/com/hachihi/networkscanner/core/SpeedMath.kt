package com.hachihi.networkscanner.core

import kotlin.math.floor

object SpeedMath {
    fun trimmedSliceMean(
        times: List<Double>,
        counts: List<Long>,
        startSec: Double,
        sliceSec: Double,
        trim: Int
    ): Double {
        val n = times.size
        if (n < 2 || sliceSec <= 0.0) return -1.0
        val end = times[n - 1]
        val sliceCount = floor((end - startSec) / sliceSec + 1e-9).toInt()
        if (sliceCount < 2 * trim + 2) return -1.0

        val speeds = mutableListOf<Double>()
        for (i in 0 until sliceCount) {
            val a = startSec + i * sliceSec
            val b0 = bytesAt(times, counts, a)
            val b1 = bytesAt(times, counts, a + sliceSec)
            speeds.add((b1 - b0) * 8.0 / sliceSec / 1e6)
        }
        speeds.sort()
        var sum = 0.0
        var cnt = 0
        for (i in trim until speeds.size - trim) {
            sum += speeds[i]
            cnt++
        }
        return if (cnt > 0) sum / cnt else -1.0
    }

    fun bytesAt(times: List<Double>, counts: List<Long>, t: Double): Double {
        val last = times.size - 1
        if (last < 0) return 0.0
        if (t <= 0.0) return 0.0
        if (t >= times[last]) return counts[last].toDouble()
        var hi = 0
        while (hi < last && times[hi] < t) hi++
        val tl = if (hi == 0) 0.0 else times[hi - 1]
        val cl = if (hi == 0) 0.0 else counts[hi - 1].toDouble()
        val th = times[hi]
        val ch = counts[hi].toDouble()
        return if (th > tl) cl + (ch - cl) * (t - tl) / (th - tl) else ch
    }

    fun gradeOf(bloatMs: Double): String = when {
        bloatMs < 0 -> "--"
        bloatMs < 5 -> "A+"
        bloatMs < 30 -> "A"
        bloatMs < 60 -> "B"
        bloatMs < 200 -> "C"
        bloatMs < 400 -> "D"
        else -> "F"
    }
}
