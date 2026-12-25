package com.hachihi.networkscanner.core

import com.hachihi.networkscanner.model.ChannelAdvice
import com.hachihi.networkscanner.model.WifiAp
import kotlin.math.abs

object ChannelAdvisor {
    private fun score(aps: List<WifiAp>, ch: Int, reach: Int, skipConnected: Boolean): Double {
        var sum = 0.0
        for (a in aps) {
            if (skipConnected && a.connected) continue
            val d = abs(a.channel - ch)
            if (d >= reach) continue
            val w = 1.0 - d.toDouble() / reach
            sum += maxOf(0, a.rssi + 100) * w
        }
        return sum
    }

    fun analyze(aps: List<WifiAp>, isEnglish: Boolean = false): ChannelAdvice {
        if (aps.isEmpty()) {
            return ChannelAdvice(
                summary = if (isEnglish) "No nearby WiFi data yet to recommend a channel."
                else "Chưa có dữ liệu mạng xung quanh để gợi ý kênh."
            )
        }
        val b24 = aps.filter { it.band == "2.4" }
        val b5 = aps.filter { it.band == "5" }
        val me = aps.firstOrNull { it.connected }

        var rec24 = 0
        var detail24 = ""
        if (b24.isNotEmpty() || me == null || me.band == "2.4") {
            val cand = listOf(1, 6, 11)
            rec24 = cand.minByOrNull { score(b24, it, 5, true) } ?: 1
            detail24 = cand.joinToString("   ") { c ->
                val count = b24.count { abs(it.channel - c) < 5 && !it.connected }
                if (isEnglish) "Ch $c: $count overlap" else "Kênh $c: $count AP chồng lấn"
            }
        }

        var rec5 = 0
        var detail5 = ""
        if (b5.isNotEmpty() || (me != null && me.band == "5")) {
            val cand = listOf(36, 40, 44, 48, 149, 153, 157, 161)
            rec5 = cand.minByOrNull { score(b5, it, 4, true) } ?: 36
            val count = b5.count { abs(it.channel - rec5) < 4 && !it.connected }
            detail5 = if (isEnglish) {
                "Ch $rec5: $count overlapping APs (lowest non-DFS 20 MHz)"
            } else {
                "Kênh $rec5: $count AP chồng lấn (ít nhất trong kênh 20 MHz không DFS)"
            }
        }

        var current = ""
        if (me != null) {
            val reach = if (me.band == "2.4") 5 else 4
            val others = aps.count { !it.connected && it.band == me.band && abs(it.channel - me.channel) < reach && it.rssi > -80 }
            val rec = if (me.band == "2.4") rec24 else rec5
            current = if (others == 0) {
                if (isEnglish) "Ch ${me.channel} (${me.band} GHz) is clean with no strong overlapping APs."
                else "Kênh ${me.channel} (${me.band} GHz) đang sạch: không có AP mạnh nào chồng lấn."
            } else {
                val hint = if (rec != 0 && rec != me.channel) {
                    if (isEnglish) " → switch router to ch $rec." else " → nên đổi sang kênh $rec trên router."
                } else "."
                if (isEnglish) "Ch ${me.channel} (${me.band} GHz) has $others overlapping APs$hint"
                else "Kênh ${me.channel} (${me.band} GHz) có $others AP chồng lấn$hint"
            }
        }

        val summary = buildString {
            if (rec24 != 0) append(if (isEnglish) "2.4 GHz: use ch $rec24.  " else "2.4 GHz: nên dùng kênh $rec24.  ")
            if (rec5 != 0) append(if (isEnglish) "5 GHz: use ch $rec5.  " else "5 GHz: nên dùng kênh $rec5.  ")
            if (current.isNotBlank()) append(current)
        }.trim()

        return ChannelAdvice(rec24, rec5, detail24, detail5, current, summary)
    }
}
