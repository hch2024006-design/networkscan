package com.hachihi.networkscanner.data

import android.content.Context
import com.hachihi.networkscanner.core.NetworkConstants
import com.hachihi.networkscanner.model.AppSettingsData
import com.hachihi.networkscanner.model.AssetInfo
import com.hachihi.networkscanner.model.BaselineEntry
import com.hachihi.networkscanner.model.ScanSnapshot
import com.hachihi.networkscanner.model.SpeedResult
import com.hachihi.networkscanner.model.WifiLocationSample
import kotlinx.serialization.encodeToString
import kotlinx.serialization.json.Json
import java.io.File

class AppStorage(context: Context) {
    private val dir = File(context.filesDir, "hachihi_data").apply { mkdirs() }
    private val json = Json {
        ignoreUnknownKeys = true
        prettyPrint = false
        encodeDefaults = true
    }

    private fun readText(name: String): String? =
        runCatching { File(dir, name).takeIf { it.exists() }?.readText(Charsets.UTF_8) }.getOrNull()

    private fun writeText(name: String, content: String) {
        runCatching { File(dir, name).writeText(content, Charsets.UTF_8) }
    }

    fun loadHistory(): List<ScanSnapshot> =
        readText("scan_history.json")?.let {
            runCatching { json.decodeFromString<List<ScanSnapshot>>(it) }.getOrNull()
        } ?: emptyList()

    fun saveHistory(list: List<ScanSnapshot>) {
        writeText("scan_history.json", json.encodeToString(list.takeLast(NetworkConstants.MAX_HISTORY_SNAPSHOTS)))
    }

    fun loadAssets(): Map<String, AssetInfo> =
        readText("assets.json")?.let {
            runCatching { json.decodeFromString<Map<String, AssetInfo>>(it) }.getOrNull()
        } ?: emptyMap()

    fun saveAssets(map: Map<String, AssetInfo>) {
        writeText("assets.json", json.encodeToString(map))
    }

    fun loadBaseline(): List<BaselineEntry> =
        readText("baseline.json")?.let {
            runCatching { json.decodeFromString<List<BaselineEntry>>(it) }.getOrNull()
        } ?: emptyList()

    fun saveBaseline(list: List<BaselineEntry>) {
        writeText("baseline.json", json.encodeToString(list))
    }

    fun loadSpeedHistory(): List<SpeedResult> =
        readText("speed_history.json")?.let {
            runCatching { json.decodeFromString<List<SpeedResult>>(it) }.getOrNull()
        } ?: emptyList()

    fun saveSpeedHistory(list: List<SpeedResult>) {
        writeText("speed_history.json", json.encodeToString(list.takeLast(NetworkConstants.MAX_SPEED_HISTORY)))
    }

    fun loadWifiSamples(): List<WifiLocationSample> =
        readText("wifi_samples.json")?.let {
            runCatching { json.decodeFromString<List<WifiLocationSample>>(it) }.getOrNull()
        } ?: emptyList()

    fun saveWifiSamples(list: List<WifiLocationSample>) {
        writeText("wifi_samples.json", json.encodeToString(list.takeLast(60)))
    }

    fun loadSettings(): AppSettingsData =
        readText("settings.json")?.let {
            runCatching { json.decodeFromString<AppSettingsData>(it) }.getOrNull()
        } ?: AppSettingsData()

    fun saveSettings(settings: AppSettingsData) {
        writeText("settings.json", json.encodeToString(settings))
    }

    fun loadTopoPositions(): Map<String, List<Float>> =
        readText("topo_positions.json")?.let {
            runCatching { json.decodeFromString<Map<String, List<Float>>>(it) }.getOrNull()
        } ?: emptyMap()

    fun saveTopoPositions(positions: Map<String, List<Float>>) {
        writeText("topo_positions.json", json.encodeToString(positions))
    }

    fun loadFloorplanUri(): String = readText("floorplan_uri.txt") ?: ""

    fun saveFloorplanUri(uri: String) {
        writeText("floorplan_uri.txt", uri)
    }
}
