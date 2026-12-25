package com.hachihi.networkscanner.core

import com.hachihi.networkscanner.model.BaselineEntry
import com.hachihi.networkscanner.model.DeviceInfo
import com.hachihi.networkscanner.model.RogueFinding
import com.hachihi.networkscanner.model.RogueKind
import com.hachihi.networkscanner.model.nowDateMinute

object DeviceBaseline {
    fun networkKey(gatewayIp: String, arp: Map<String, String>, subnetText: String): String {
        val gwMac = arp[gatewayIp]
        if (gatewayIp.isNotBlank() && !gwMac.isNullOrBlank()) {
            return "gw:${gwMac.uppercase()}"
        }
        if (gatewayIp.isNotBlank()) return "gwip:$gatewayIp"
        return "net:${subnetText.trim()}"
    }

    fun forNetwork(all: List<BaselineEntry>, netKey: String): List<BaselineEntry> =
        all.filter { it.netKey.equals(netKey, ignoreCase = true) }

    fun approve(
        all: List<BaselineEntry>,
        netKey: String,
        devices: List<DeviceInfo>,
        gatewayIp: String
    ): List<BaselineEntry> {
        val mutable = all.toMutableList()
        val now = nowDateMinute()
        for (d in devices) {
            val key = d.deviceKey
            val idx = mutable.indexOfFirst { it.netKey == netKey && it.devKey == key }
            val entry = BaselineEntry(
                netKey = netKey,
                devKey = key,
                ip = d.ipAddress,
                brand = d.brand,
                label = d.note.ifBlank { d.hostname },
                isGateway = gatewayIp.isNotBlank() && d.ipAddress == gatewayIp,
                approved = now
            )
            if (idx >= 0) mutable[idx] = entry else mutable.add(entry)
        }
        return mutable
    }

    fun clear(all: List<BaselineEntry>, netKey: String): List<BaselineEntry> =
        all.filterNot { it.netKey.equals(netKey, ignoreCase = true) }

    fun evaluate(
        baseline: List<BaselineEntry>,
        current: List<DeviceInfo>,
        gatewayIp: String,
        isEnglish: Boolean = false
    ): List<RogueFinding> {
        if (baseline.isEmpty() || current.isEmpty()) return emptyList()
        val knownKeys = baseline.map { it.devKey.lowercase() }.toSet()
        val byIp = baseline.filter { it.ip.isNotBlank() }.associateBy { it.ip }

        val findings = mutableListOf<RogueFinding>()
        for (d in current) {
            if (!d.isOnline) continue
            if (d.deviceKey.lowercase() in knownKeys) continue

            val atIp = byIp[d.ipAddress]
            if (atIp != null && atIp.isGateway && d.ipAddress == gatewayIp) {
                findings.add(
                    RogueFinding(
                        device = d,
                        kind = RogueKind.GATEWAY_CHANGED,
                        severity = "CRITICAL",
                        message = if (isEnglish) {
                            "Gateway ${d.ipAddress} now has MAC ${d.macAddress} (approved: ${atIp.devKey.removePrefix("mac:")}). Router replaced or ARP spoofing suspected."
                        } else {
                            "Gateway ${d.ipAddress} nay có MAC ${d.macAddress} (đã duyệt: ${atIp.devKey.removePrefix("mac:")}). Router bị thay hoặc giả mạo ARP — cần kiểm tra ngay."
                        }
                    )
                )
                continue
            }

            val randomMac = d.macAddress.length >= 17 && NetworkUtils.isLocallyAdministeredMac(d.macAddress)
            if (randomMac) {
                findings.add(
                    RogueFinding(
                        device = d,
                        kind = RogueKind.UNKNOWN_RANDOM_MAC,
                        severity = "INFO",
                        message = if (isEnglish) {
                            "Unapproved random MAC device (likely guest phone): ${d.ipAddress}"
                        } else {
                            "Thiết bị dùng MAC ngẫu nhiên chưa duyệt (thường là điện thoại khách): ${d.ipAddress}"
                        }
                    )
                )
            } else {
                findings.add(
                    RogueFinding(
                        device = d,
                        kind = RogueKind.UNKNOWN_DEVICE,
                        severity = "WARNING",
                        message = if (isEnglish) {
                            "Unknown device not in baseline: ${d.ipAddress} (${d.macAddress}, ${d.brand})"
                        } else {
                            "Thiết bị lạ chưa có trong danh sách chuẩn: ${d.ipAddress} (${d.macAddress}, ${d.brand})"
                        }
                    )
                )
            }
        }
        return findings
    }
}
