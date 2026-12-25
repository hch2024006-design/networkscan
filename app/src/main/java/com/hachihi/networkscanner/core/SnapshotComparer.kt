package com.hachihi.networkscanner.core

import com.hachihi.networkscanner.model.ChangeKind
import com.hachihi.networkscanner.model.DeviceComparison
import com.hachihi.networkscanner.model.DeviceInfo
import com.hachihi.networkscanner.model.FieldChange
import com.hachihi.networkscanner.model.ScanSnapshot
import com.hachihi.networkscanner.model.SnapshotComparison
import java.util.Locale

object SnapshotComparer {
    private val portRegex = Regex("""(\d{1,5})\s*\(""")
    private val unknownValues = setOf(
        "", "không rõ", "không xác định", "n/a", "--", "xem arp", "unknown", "chưa kết nối cổng"
    )

    private data class Rec(
        val d: DeviceInfo,
        val mac: String?,
        var macUnique: Boolean = false,
        val host: String?,
        var hostUnique: Boolean = false,
        val ip: String,
        var used: Boolean = false
    )

    fun normalizeMac(mac: String?): String? {
        if (mac.isNullOrBlank()) return null
        val hex = mac.replace(Regex("[^0-9A-Fa-f]"), "").uppercase(Locale.US)
        if (hex.length != 12 || hex == "000000000000" || hex == "FFFFFFFFFFFF") return null
        return hex.chunked(2).joinToString(":")
    }

    private fun isKnown(v: String?): Boolean =
        v != null && v.trim().lowercase(Locale.US) !in unknownValues

    private fun normHost(h: String?): String? {
        if (!isKnown(h)) return null
        var t = h!!.trim().lowercase(Locale.US)
        val dot = t.indexOf('.')
        if (dot > 0 && !Regex("""^\d+\.\d+\.\d+\.\d+$""").matches(t)) {
            t = t.substring(0, dot)
        }
        return t.ifBlank { null }
    }

    private fun parsePorts(openPorts: String): Set<Int> =
        portRegex.findAll(openPorts)
            .mapNotNull { it.groupValues[1].toIntOrNull() }
            .filter { it in 1..65535 }
            .toSortedSet()

    private fun hasPortData(d: DeviceInfo): Boolean =
        d.openPorts.isNotBlank() && !d.openPorts.contains("Chưa kết nối", ignoreCase = true)

    private fun sameSubnet(a: ScanSnapshot, b: ScanSnapshot): Boolean =
        a.subnet.replace(" ", "").trim().equals(b.subnet.replace(" ", "").trim(), ignoreCase = true)

    private fun index(s: ScanSnapshot): List<Rec> {
        val recs = mutableListOf<Rec>()
        val seen = mutableSetOf<String>()
        for (d in s.devices) {
            val r = Rec(d = d, mac = normalizeMac(d.macAddress), host = normHost(d.hostname), ip = d.ipAddress.trim())
            val exact = "${r.mac ?: "-"}|${r.ip}${if (r.mac == null) "|${r.host ?: ""}" else ""}"
            if (seen.add(exact)) recs.add(r)
        }
        val macCount = recs.mapNotNull { it.mac }.groupingBy { it }.eachCount()
        val hostCount = recs.mapNotNull { it.host }.groupingBy { it }.eachCount()
        for (r in recs) {
            r.macUnique = r.mac != null && macCount[r.mac] == 1
            r.hostUnique = r.host != null && hostCount[r.host] == 1
        }
        return recs
    }

    private fun identifiable(r: Rec) = r.macUnique || r.hostUnique

    private fun macConflict(o: Rec, n: Rec): Boolean =
        o.mac != null && n.mac != null && (o.mac != n.mac || !o.macUnique || !n.macUnique)

    private fun hostConflict(o: Rec, n: Rec): Boolean =
        o.host != null && n.host != null && o.host != n.host

    private fun corroborated(a: DeviceInfo, b: DeviceInfo, ipCounts: Boolean): Boolean {
        if (ipCounts && a.ipAddress.isNotBlank() && a.ipAddress.trim() == b.ipAddress.trim()) return true
        if (isKnown(a.brand) && isKnown(b.brand) && a.brand.trim().equals(b.brand.trim(), true)) return true
        if (isKnown(a.deviceType) && isKnown(b.deviceType) &&
            !a.deviceType.contains("Khác") && !b.deviceType.contains("Khác") &&
            a.deviceType.trim().equals(b.deviceType.trim(), true)
        ) return true
        return false
    }

    fun compare(oldS: ScanSnapshot, newS: ScanSnapshot, isEnglish: Boolean = false): SnapshotComparison {
        val olds = index(oldS)
        val news = index(newS)
        val warnings = mutableListOf<String>()
        val rangeDiffers = !sameSubnet(oldS, newS)
        var portsComparable = true

        if (rangeDiffers) {
            warnings.add(
                if (isEnglish) "Different subnets (${oldS.subnet} vs ${newS.subnet}). Results may not reflect the same network."
                else "Hai lần quét thuộc hai dải mạng khác nhau (${oldS.subnet} và ${newS.subnet}). Kết quả có thể không phản ánh cùng một mạng."
            )
        }
        if (oldS.mode.isNotBlank() && newS.mode.isNotBlank() && !oldS.mode.equals(newS.mode, true)) {
            portsComparable = false
            warnings.add(
                if (isEnglish) "Different scan modes (${oldS.mode} vs ${newS.mode}); open ports are excluded to avoid false positives."
                else "Hai lần quét dùng chế độ khác nhau (${oldS.mode} và ${newS.mode}) nên không so sánh danh sách cổng mở."
            )
        }

        val items = mutableListOf<DeviceComparison>()

        // Pass 1: unique MAC
        val newByMac = news.filter { it.macUnique }.associateBy { it.mac!! }
        for (o in olds) {
            if (o.macUnique) {
                val n = newByMac[o.mac!!]
                if (n != null && !n.used) {
                    o.used = true
                    n.used = true
                    items.add(pair(o, n, "MAC", portsComparable, isEnglish))
                }
            }
        }

        // Pass 2: unique hostname + corroboration
        val newByHost = news.filter { !it.used && it.hostUnique }.associateBy { it.host!! }
        for (o in olds) {
            if (o.used || !o.hostUnique) continue
            val n = newByHost[o.host!!] ?: continue
            if (n.used || macConflict(o, n) || !corroborated(o.d, n.d, true)) continue
            o.used = true
            n.used = true
            items.add(pair(o, n, if (isEnglish) "Hostname" else "Tên máy", portsComparable, isEnglish))
        }

        // Pass 3: IP + corroboration
        val newByIp = news.filter { !it.used && it.ip.isNotBlank() }.groupBy { it.ip }
        for (o in olds) {
            if (o.used || o.ip.isBlank()) continue
            val cands = newByIp[o.ip] ?: continue
            val ok = cands.filter { n ->
                !n.used && !hostConflict(o, n) &&
                    ((!macConflict(o, n) && corroborated(o.d, n.d, false)) ||
                        (o.mac != null && o.mac == n.mac && (!o.macUnique || !n.macUnique)))
            }
            if (ok.size != 1) continue
            val n = ok.first()
            o.used = true
            n.used = true
            items.add(pair(o, n, if (isEnglish) "IP (corroborated)" else "IP (có đối chiếu)", portsComparable, isEnglish))
        }

        val oldMacs = olds.mapNotNull { it.mac }.toSet()
        val newMacs = news.mapNotNull { it.mac }.toSet()

        for (n in news.filter { !it.used }) {
            val isNew = identifiable(n) && (n.mac == null || n.mac !in oldMacs)
            items.add(
                DeviceComparison(
                    kind = if (isNew) ChangeKind.NEW else ChangeKind.UNMATCHED,
                    new = n.d,
                    summary = if (isNew) {
                        if (isEnglish) "Present in the newer scan only." else "Có ở lần quét mới, không thấy ở lần quét cũ."
                    } else {
                        if (isEnglish) "Insufficient or duplicate identity info (MAC/hostname)." else "Thiếu hoặc trùng thông tin định danh (MAC/tên máy)."
                    }
                )
            )
        }

        for (o in olds.filter { !it.used }) {
            val isMissing = identifiable(o) && (o.mac == null || o.mac !in newMacs)
            items.add(
                DeviceComparison(
                    kind = if (isMissing) ChangeKind.MISSING else ChangeKind.UNMATCHED,
                    old = o.d,
                    summary = if (isMissing) {
                        if (isEnglish) "Not seen in the newer scan (may be powered off or asleep)." else "Không thấy ở lần quét mới (có thể đang tắt hoặc ngủ)."
                    } else {
                        if (isEnglish) "Insufficient or duplicate identity info (MAC/hostname)." else "Thiếu hoặc trùng thông tin định danh (MAC/tên máy)."
                    }
                )
            )
        }

        val sorted = items.sortedByDescending { severity(it) }
        val newCount = sorted.count { it.kind == ChangeKind.NEW }
        val missingCount = sorted.count { it.kind == ChangeKind.MISSING }
        val changedCount = sorted.count { it.kind == ChangeKind.CHANGED }
        val unchangedCount = sorted.count { it.kind == ChangeKind.UNCHANGED }
        val unmatchedCount = sorted.count { it.kind == ChangeKind.UNMATCHED }

        val observations = mutableListOf<String>()
        if (newCount > 0) observations.add(if (isEnglish) "New devices appeared on the network." else "Có thiết bị mới xuất hiện trong mạng.")
        if (missingCount > 0) observations.add(if (isEnglish) "Some devices are no longer detected." else "Một số thiết bị không còn được phát hiện.")
        val ipChanged = sorted.count { it.changes.any { c -> c.key == "ip" } }
        if (ipChanged > 0) observations.add(if (isEnglish) "$ipChanged device(s) changed IP address." else "$ipChanged thiết bị đã đổi địa chỉ IP.")
        val portChanged = sorted.count { it.changes.any { c -> c.key == "ports" } }
        if (portChanged > 0) observations.add(if (isEnglish) "$portChanged device(s) changed open ports." else "$portChanged thiết bị thay đổi danh sách cổng mở.")
        if (newCount + missingCount + changedCount + unmatchedCount == 0) {
            observations.add(if (isEnglish) "No notable changes detected." else "Không phát hiện thay đổi đáng chú ý.")
        }

        val conclusion = if (newCount + missingCount + changedCount + unmatchedCount == 0) {
            if (isEnglish) "No changes between scans. All $unchangedCount devices remain identical."
            else "Không phát hiện thay đổi giữa hai lần quét. Cả $unchangedCount thiết bị giữ nguyên."
        } else {
            if (isEnglish) "$newCount new, $missingCount missing, $changedCount changed, $unmatchedCount unmatched."
            else "Có $newCount thiết bị mới, $missingCount không còn thấy, $changedCount thay đổi và $unmatchedCount chưa xác định."
        }

        return SnapshotComparison(
            oldSnap = oldS,
            newSnap = newS,
            items = sorted,
            newCount = newCount,
            missingCount = missingCount,
            changedCount = changedCount,
            unchangedCount = unchangedCount,
            unmatchedCount = unmatchedCount,
            oldTotal = olds.size,
            newTotal = news.size,
            warnings = warnings,
            observations = observations,
            conclusion = conclusion,
            rangeDiffers = rangeDiffers,
            portsComparable = portsComparable
        )
    }

    private fun pair(o: Rec, n: Rec, basis: String, portsComparable: Boolean, isEnglish: Boolean): DeviceComparison {
        val a = o.d
        val b = n.d
        val changes = mutableListOf<FieldChange>()
        if (a.ipAddress.trim() != b.ipAddress.trim()) {
            changes.add(FieldChange("ip", if (isEnglish) "IP Address" else "Địa chỉ IP", a.ipAddress, b.ipAddress))
        }
        if (isKnown(a.hostname) && isKnown(b.hostname) && !a.hostname.trim().equals(b.hostname.trim(), true)) {
            changes.add(FieldChange("name", if (isEnglish) "Hostname" else "Tên máy", a.hostname, b.hostname))
        }
        if (o.mac != null && n.mac != null && o.mac != n.mac) {
            changes.add(FieldChange("mac", "MAC", o.mac, n.mac))
        }
        if (isKnown(a.brand) && isKnown(b.brand) && !a.brand.trim().equals(b.brand.trim(), true)) {
            changes.add(FieldChange("brand", if (isEnglish) "Vendor" else "Nhà sản xuất", a.brand, b.brand))
        }
        if (a.isOnline != b.isOnline) {
            changes.add(
                FieldChange(
                    "status",
                    if (isEnglish) "Status" else "Trạng thái",
                    if (a.isOnline) "Online" else "Offline",
                    if (b.isOnline) "Online" else "Offline"
                )
            )
        }
        if (portsComparable && hasPortData(a) && hasPortData(b)) {
            val pa = parsePorts(a.openPorts)
            val pb = parsePorts(b.openPorts)
            if (pa != pb) {
                changes.add(
                    FieldChange(
                        "ports",
                        if (isEnglish) "Open Ports" else "Cổng đang mở",
                        pa.joinToString(", ").ifBlank { "-" },
                        pb.joinToString(", ").ifBlank { "-" }
                    )
                )
            }
        }
        val kind = if (changes.isNotEmpty()) ChangeKind.CHANGED else ChangeKind.UNCHANGED
        val summary = if (changes.isNotEmpty()) {
            val names = changes.joinToString(", ") { it.label }
            if (isEnglish) "Matched by $basis; changed: $names." else "Khớp theo $basis; thay đổi: $names."
        } else {
            if (isEnglish) "Matched by $basis; no changes." else "Khớp theo $basis; không thay đổi."
        }
        return DeviceComparison(kind = kind, old = a, new = b, changes = changes, matchBasis = basis, summary = summary)
    }

    private fun severity(it: DeviceComparison): Int = when (it.kind) {
        ChangeKind.NEW -> 100
        ChangeKind.UNMATCHED -> 90
        ChangeKind.CHANGED -> 50 + it.changes.size * 5 + if (it.changes.any { c -> c.key == "ports" }) 10 else 0
        ChangeKind.MISSING -> 40
        ChangeKind.UNCHANGED -> 0
    }
}
