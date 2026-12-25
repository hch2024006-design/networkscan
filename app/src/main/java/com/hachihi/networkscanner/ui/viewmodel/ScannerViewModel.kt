package com.hachihi.networkscanner.ui.viewmodel

import android.app.Application
import androidx.lifecycle.AndroidViewModel
import androidx.lifecycle.viewModelScope
import com.hachihi.networkscanner.core.ChannelAdvisor
import com.hachihi.networkscanner.core.DeviceBaseline
import com.hachihi.networkscanner.core.DeviceClassifier
import com.hachihi.networkscanner.core.NetworkConstants
import com.hachihi.networkscanner.core.NetworkUtils
import com.hachihi.networkscanner.core.NotificationSender
import com.hachihi.networkscanner.core.ReportExporter
import com.hachihi.networkscanner.core.RiskAnalyzer
import com.hachihi.networkscanner.core.SecretStore
import com.hachihi.networkscanner.core.SnapshotComparer
import com.hachihi.networkscanner.data.AppStorage
import com.hachihi.networkscanner.engine.ConnectedWifiInfo
import com.hachihi.networkscanner.engine.LanScanEngine
import com.hachihi.networkscanner.engine.ProbeHelper
import com.hachihi.networkscanner.engine.SpeedTestEngine
import com.hachihi.networkscanner.engine.SpeedTestProgress
import com.hachihi.networkscanner.engine.WanScanEngine
import com.hachihi.networkscanner.engine.WifiProReader
import com.hachihi.networkscanner.service.MonitorForegroundService
import com.hachihi.networkscanner.model.AlertLevel
import com.hachihi.networkscanner.model.AppAlert
import com.hachihi.networkscanner.model.AppSettingsData
import com.hachihi.networkscanner.model.AssetInfo
import com.hachihi.networkscanner.model.BaselineEntry
import com.hachihi.networkscanner.model.ChannelAdvice
import com.hachihi.networkscanner.model.DeviceInfo
import com.hachihi.networkscanner.model.GeoIpResult
import com.hachihi.networkscanner.model.MonitorTickReport
import com.hachihi.networkscanner.model.RiskItem
import com.hachihi.networkscanner.model.RogueFinding
import com.hachihi.networkscanner.model.ScanSnapshot
import com.hachihi.networkscanner.model.SnapshotComparison
import com.hachihi.networkscanner.model.SpeedResult
import com.hachihi.networkscanner.model.SslCertInfo
import com.hachihi.networkscanner.model.WanPortResult
import com.hachihi.networkscanner.model.WifiAp
import com.hachihi.networkscanner.model.WifiLocationSample
import com.hachihi.networkscanner.model.nowTimestamp
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.Job
import kotlinx.coroutines.delay
import kotlinx.coroutines.flow.MutableStateFlow
import kotlinx.coroutines.flow.StateFlow
import kotlinx.coroutines.flow.asStateFlow
import kotlinx.coroutines.flow.update
import kotlinx.coroutines.isActive
import kotlinx.coroutines.launch

data class MainUiState(
    val settings: AppSettingsData = AppSettingsData(),
    val localIp: String = "",
    val gatewayIp: String = "",
    val subnetInput: String = "192.168.1.0/24",
    val publicWanIp: String = "",
    val connectionType: String = "none",
    val ouiCount: Int = 0,

    // Live probes
    val internetMs: Double = -1.0,
    val gatewayMs: Double = -1.0,
    val internetHistory: List<Double> = emptyList(),
    val gatewayHistory: List<Double> = emptyList(),

    // LAN Scan
    val scanMode: String = "deep",
    val isScanningLan: Boolean = false,
    val lanScanned: Int = 0,
    val lanTotal: Int = 0,
    val devices: List<DeviceInfo> = emptyList(),
    val lastScanTime: String = "",
    val lanSearchQuery: String = "",
    val lanFilter: String = "all", // all, online, camera, unknown, risk

    // Security & Baseline
    val risks: List<RiskItem> = emptyList(),
    val securityScore: Int = 100,
    val baseline: List<BaselineEntry> = emptyList(),
    val currentNetKey: String = "",
    val rogueFindings: List<RogueFinding> = emptyList(),

    // Assets
    val assets: Map<String, AssetInfo> = emptyMap(),

    // History & Compare
    val history: List<ScanSnapshot> = emptyList(),
    val compareOldId: String = "",
    val compareNewId: String = "",
    val comparison: SnapshotComparison? = null,

    // WAN / Port Check
    val wanTarget: String = "",
    val wanPortsInput: String = "",
    val isScanningWan: Boolean = false,
    val wanDone: Int = 0,
    val wanTotal: Int = 0,
    val wanResults: List<WanPortResult> = emptyList(),
    val geoIpResult: GeoIpResult? = null,
    val isLoadingGeo: Boolean = false,
    val sslInfo: SslCertInfo? = null,
    val isLoadingSsl: Boolean = false,

    // Monitor
    val monitorTarget: String = "1.1.1.1",
    val monitorIntervalSec: Int = 2,
    val isMonitoring: Boolean = false,
    val monitorReport: MonitorTickReport? = null,

    // WiFi Meter
    val wifiInfo: ConnectedWifiInfo = ConnectedWifiInfo(),
    val wifiRssiHistory: List<Int> = emptyList(),
    val nearbyAps: List<WifiAp> = emptyList(),
    val channelAdvice: ChannelAdvice = ChannelAdvice(),
    val wifiSamples: List<WifiLocationSample> = emptyList(),
    val isScanningWifi: Boolean = false,
    val wifiScanTimestamps: List<Long> = emptyList(),
    val wifiFloorplanUri: String = "",

    // Topology
    val topologyLayout: String = "radial", // radial, vertical, horizontal
    val topologyPositions: Map<String, Pair<Float, Float>> = emptyMap(),

    // Camera-only scan & OUI updater
    val isScanningCameras: Boolean = false,
    val isUpdatingOui: Boolean = false,

    // Encrypted Alert Integrations (loaded from Android Keystore)
    val telegramToken: String = "",
    val telegramChatId: String = "",
    val webhookUrl: String = "",
    val slackToken: String = "",
    val slackChannelId: String = "",
    val isSendingAlertTest: Boolean = false,

    // Speed Test
    val isRunningSpeed: Boolean = false,
    val speedProgress: SpeedTestProgress = SpeedTestProgress("idle"),
    val speedHistory: List<SpeedResult> = emptyList(),
    val speedError: String? = null,

    // Alerts & Toast
    val alerts: List<AppAlert> = emptyList(),
    val toastMessage: String? = null,
    val selectedDevice: DeviceInfo? = null
) {
    val isEn: Boolean get() = settings.language == "en"
    val latestSpeed: SpeedResult? get() = speedHistory.lastOrNull()
}

class ScannerViewModel(application: Application) : AndroidViewModel(application) {
    private val storage = AppStorage(application)
    private val secretStore = SecretStore(application)
    private val lanEngine = LanScanEngine()
    private val wanEngine = WanScanEngine()
    private val speedEngine = SpeedTestEngine()

    private val _uiState = MutableStateFlow(MainUiState())
    val uiState: StateFlow<MainUiState> = _uiState.asStateFlow()

    private var lanJob: Job? = null
    private var wanJob: Job? = null
    private var speedJob: Job? = null

    init {
        val ctx = getApplication<Application>()
        val savedSettings = storage.loadSettings()
        val localIp = NetworkUtils.getLocalIpAddress(ctx)
        val gw = NetworkUtils.getDefaultGateway(ctx)
        val subnet = NetworkUtils.getLocalSubnetCidr(ctx)
        val history = storage.loadHistory()
        val assets = storage.loadAssets()
        val baseline = storage.loadBaseline()
        val speedHistory = storage.loadSpeedHistory()
        val wifiSamples = storage.loadWifiSamples()
        val latestDevices = history.lastOrNull()?.devices ?: emptyList()
        val netKey = DeviceBaseline.networkKey(gw, emptyMap(), subnet)
        val netBaseline = DeviceBaseline.forNetwork(baseline, netKey)
        val risks = RiskAnalyzer.analyze(latestDevices, savedSettings.language == "en")

        val savedTopo = storage.loadTopoPositions().mapNotNull { (k, v) ->
            if (v.size >= 2) k to (v[0] to v[1]) else null
        }.toMap()
        val floorplanUri = storage.loadFloorplanUri()

        _uiState.update {
            it.copy(
                settings = savedSettings,
                scanMode = savedSettings.defaultScanMode,
                localIp = localIp,
                gatewayIp = gw,
                subnetInput = subnet,
                connectionType = NetworkUtils.getConnectionType(ctx),
                devices = latestDevices,
                lastScanTime = history.lastOrNull()?.timestamp ?: "",
                risks = risks,
                securityScore = if (latestDevices.isEmpty()) 100 else RiskAnalyzer.score(risks),
                baseline = baseline,
                currentNetKey = netKey,
                rogueFindings = DeviceBaseline.evaluate(netBaseline, latestDevices, gw, savedSettings.language == "en"),
                assets = assets,
                history = history,
                compareOldId = if (history.size >= 2) history[history.size - 2].id else "",
                compareNewId = history.lastOrNull()?.id ?: "",
                wanTarget = "",
                monitorTarget = gw.ifBlank { "1.1.1.1" },
                wifiInfo = WifiProReader.readConnected(ctx),
                speedHistory = speedHistory,
                wifiSamples = wifiSamples,
                wifiFloorplanUri = floorplanUri,
                topologyPositions = savedTopo,
                telegramToken = secretStore.get(SecretStore.KEY_TELEGRAM_TOKEN),
                telegramChatId = secretStore.get(SecretStore.KEY_TELEGRAM_CHAT_ID),
                webhookUrl = secretStore.get(SecretStore.KEY_WEBHOOK_URL),
                slackToken = secretStore.get(SecretStore.KEY_SLACK_TOKEN),
                slackChannelId = secretStore.get(SecretStore.KEY_SLACK_CHANNEL)
            )
        }

        // Observe background MonitorForegroundService state
        viewModelScope.launch {
            MonitorForegroundService.isRunning.collect { running ->
                _uiState.update { it.copy(isMonitoring = running) }
            }
        }
        viewModelScope.launch {
            MonitorForegroundService.activeTarget.collect { target ->
                if (target.isNotBlank()) {
                    _uiState.update { it.copy(monitorTarget = target) }
                }
            }
        }
        viewModelScope.launch {
            var prevAlerted = false
            MonitorForegroundService.latestReport.collect { rep ->
                if (rep != null) {
                    _uiState.update { it.copy(monitorReport = rep) }
                    val s = _uiState.value
                    val tail = rep.rttHistory.takeLast(3)
                    val downNow = tail.size >= 3 && tail.all { it < 0 }
                    if (s.settings.alertMonitor && downNow && !prevAlerted) {
                        prevAlerted = true
                        val title = if (s.isEn) "Host unreachable: ${s.monitorTarget}" else "Mất kết nối ${s.monitorTarget}"
                        val msg = if (s.isEn) "3 consecutive probes failed" else "Không phản hồi 3 lần liên tiếp"
                        raiseAlert(AlertLevel.CRITICAL, title, msg, "monitor")
                        dispatchExternalAlert(title, msg)
                    } else if (rep.isAlive && prevAlerted) {
                        prevAlerted = false
                        val title = if (s.isEn) "Host recovered: ${s.monitorTarget}" else "Khôi phục kết nối ${s.monitorTarget}"
                        val msg = if (s.isEn) "Downtime: ${rep.totalDowntimeSeconds}s" else "Tổng gián đoạn: ${rep.totalDowntimeSeconds}s"
                        raiseAlert(AlertLevel.SUCCESS, title, msg, "monitor")
                        dispatchExternalAlert(title, msg)
                    }
                }
            }
        }

        // Preload IEEE OUI database off main thread
        viewModelScope.launch(Dispatchers.IO) {
            DeviceClassifier.ensureLoaded(ctx)
            _uiState.update { it.copy(ouiCount = DeviceClassifier.entryCount()) }
        }

        // Fetch public WAN IP once
        viewModelScope.launch {
            val pub = wanEngine.lookupMyPublicIp()
            if (pub.isNotBlank()) {
                _uiState.update {
                    it.copy(
                        publicWanIp = pub,
                        wanTarget = it.wanTarget.ifBlank { pub }
                    )
                }
            }
        }

        // Start background live probe loop (every 3.5s)
        startLiveProbes()
    }

    private fun startLiveProbes() {
        viewModelScope.launch {
            while (isActive) {
                val ctx = getApplication<Application>()
                val localIp = NetworkUtils.getLocalIpAddress(ctx)
                val gw = NetworkUtils.getDefaultGateway(ctx)
                val connType = NetworkUtils.getConnectionType(ctx)
                val wifi = WifiProReader.readConnected(ctx)

                val inetMs = ProbeHelper.tcpOrReachableRtt("1.1.1.1", 1200)
                val gwMs = if (gw.isNotBlank()) ProbeHelper.tcpOrReachableRtt(gw, 900) else -1.0

                _uiState.update { s ->
                    val newInetHist = (s.internetHistory + inetMs).takeLast(40)
                    val newGwHist = (s.gatewayHistory + gwMs).takeLast(40)
                    val newRssiHist = if (wifi.rssi < 0) (s.wifiRssiHistory + wifi.rssi).takeLast(40) else s.wifiRssiHistory
                    s.copy(
                        localIp = localIp,
                        gatewayIp = gw,
                        connectionType = connType,
                        wifiInfo = wifi,
                        wifiRssiHistory = newRssiHist,
                        internetMs = inetMs,
                        gatewayMs = gwMs,
                        internetHistory = newInetHist,
                        gatewayHistory = newGwHist
                    )
                }
                delay(3500)
            }
        }
    }

    fun raiseAlert(level: AlertLevel, title: String, message: String, source: String = "") {
        val alert = AppAlert(level = level, title = title, message = message, source = source)
        _uiState.update { it.copy(alerts = (listOf(alert) + it.alerts).take(60)) }
    }

    fun showToast(msg: String) {
        _uiState.update { it.copy(toastMessage = msg) }
    }

    fun clearToast() {
        _uiState.update { it.copy(toastMessage = null) }
    }

    fun selectDevice(device: DeviceInfo?) {
        _uiState.update { it.copy(selectedDevice = device) }
    }

    fun refreshNetworkInfo() {
        val ctx = getApplication<Application>()
        val ip = NetworkUtils.getLocalIpAddress(ctx)
        val gw = NetworkUtils.getDefaultGateway(ctx)
        val subnet = NetworkUtils.getLocalSubnetCidr(ctx)
        _uiState.update {
            it.copy(
                localIp = ip,
                gatewayIp = gw,
                subnetInput = subnet,
                connectionType = NetworkUtils.getConnectionType(ctx),
                wifiInfo = WifiProReader.readConnected(ctx)
            )
        }
    }

    // ---- LAN SCAN ----
    fun updateSubnetInput(value: String) {
        _uiState.update { it.copy(subnetInput = value) }
    }

    fun updateScanMode(mode: String) {
        _uiState.update { it.copy(scanMode = mode) }
    }

    fun updateLanSearch(q: String) {
        _uiState.update { it.copy(lanSearchQuery = q) }
    }

    fun updateLanFilter(f: String) {
        _uiState.update { it.copy(lanFilter = f) }
    }

    fun startOrStopLanScan() {
        if (_uiState.value.isScanningLan) {
            lanJob?.cancel()
            lanJob = null
            _uiState.update { it.copy(isScanningLan = false) }
            showToast(if (_uiState.value.isEn) "LAN scan stopped" else "Đã dừng quét LAN")
            return
        }

        val s = _uiState.value
        val ctx = getApplication<Application>()
        val target = s.subnetInput.trim().ifBlank { NetworkUtils.getLocalSubnetCidr(ctx) }
        val modeKey = s.scanMode

        _uiState.update {
            it.copy(
                subnetInput = target,
                isScanningLan = true,
                lanScanned = 0,
                lanTotal = 0,
                devices = emptyList()
            )
        }

        val liveMap = linkedMapOf<String, DeviceInfo>()
        lanJob = viewModelScope.launch {
            try {
                val results = lanEngine.scanSubnet(
                    context = ctx,
                    subnetInput = target,
                    modeKey = modeKey,
                    includeArpOffline = s.settings.includeArpOffline,
                    portTimeoutMs = s.settings.portTimeoutMs,
                    pingTimeoutMs = s.settings.pingTimeoutMs
                ) { prog ->
                    if (prog.device != null) {
                        synchronized(liveMap) {
                            liveMap[prog.device.ipAddress] = prog.device
                        }
                    }
                    val currentList = synchronized(liveMap) {
                        liveMap.values.sortedWith { a, b -> NetworkUtils.compareIps(a.ipAddress, b.ipAddress) }
                            .mapIndexed { i, d -> d.copy(stt = i + 1) }
                    }
                    _uiState.update {
                        it.copy(
                            lanScanned = prog.scanned,
                            lanTotal = prog.total,
                            devices = if (currentList.isNotEmpty()) currentList else it.devices
                        )
                    }
                }

                val snap = ScanSnapshot(
                    timestamp = nowTimestamp(),
                    subnet = target,
                    mode = modeKey,
                    deviceCount = results.size,
                    devices = results
                )
                val updatedHistory = (storage.loadHistory() + snap).takeLast(NetworkConstants.MAX_HISTORY_SNAPSHOTS)
                storage.saveHistory(updatedHistory)

                val gw = NetworkUtils.getDefaultGateway(ctx)
                val netKey = DeviceBaseline.networkKey(gw, emptyMap(), target)
                val netBaseline = DeviceBaseline.forNetwork(_uiState.value.baseline, netKey)
                val en = _uiState.value.isEn
                val risks = RiskAnalyzer.analyze(results, en)
                val rogues = DeviceBaseline.evaluate(netBaseline, results, gw, en)

                _uiState.update {
                    it.copy(
                        isScanningLan = false,
                        devices = results,
                        lastScanTime = snap.timestamp,
                        history = updatedHistory,
                        compareOldId = if (updatedHistory.size >= 2) updatedHistory[updatedHistory.size - 2].id else it.compareOldId,
                        compareNewId = snap.id,
                        risks = risks,
                        securityScore = if (results.isEmpty()) 100 else RiskAnalyzer.score(risks),
                        currentNetKey = netKey,
                        rogueFindings = rogues
                    )
                }

                raiseAlert(
                    AlertLevel.SUCCESS,
                    if (en) "LAN Scan Complete" else "Hoàn tất quét LAN",
                    if (en) "Found ${results.size} device(s) on $target" else "Phát hiện ${results.size} thiết bị trên $target",
                    "lan"
                )
                if (_uiState.value.settings.alertRogue) {
                    val crit = rogues.firstOrNull { it.severity == "CRITICAL" }
                    if (crit != null) {
                        raiseAlert(AlertLevel.CRITICAL, if (en) "Gateway Changed!" else "Gateway thay đổi!", crit.message, "security")
                    } else if (rogues.any { it.severity == "WARNING" }) {
                        val cnt = rogues.count { it.severity == "WARNING" }
                        raiseAlert(
                            AlertLevel.WARNING,
                            if (en) "Unknown Device(s)" else "Phát hiện thiết bị lạ",
                            if (en) "$cnt unapproved device(s) detected" else "Có $cnt thiết bị chưa duyệt trong danh sách chuẩn",
                            "security"
                        )
                    }
                }
            } catch (_: kotlinx.coroutines.CancellationException) {
                _uiState.update { it.copy(isScanningLan = false) }
            } catch (e: Exception) {
                _uiState.update { it.copy(isScanningLan = false) }
                showToast(e.message ?: "Scan error")
            }
        }
    }

    // ---- DEDICATED CAMERA SCAN (SADP / ONVIF / Dahua) ----
    fun scanCamerasOnly() {
        if (_uiState.value.isScanningCameras) return
        val ctx = getApplication<Application>()
        val en = _uiState.value.isEn
        _uiState.update { it.copy(isScanningCameras = true) }
        viewModelScope.launch {
            try {
                val cams = lanEngine.scanCamerasOnly(ctx)
                val merged = _uiState.value.devices.associateBy { it.ipAddress }.toMutableMap()
                cams.forEach { cam ->
                    val existing = merged[cam.ipAddress]
                    merged[cam.ipAddress] = if (existing != null) {
                        existing.copy(
                            macAddress = if (cam.macAddress != "Không rõ") cam.macAddress else existing.macAddress,
                            brand = if (cam.brand != "Không rõ") cam.brand else existing.brand,
                            deviceType = cam.deviceType.ifBlank { existing.deviceType },
                            note = listOf(existing.note, cam.note).filter { it.isNotBlank() }.distinct().joinToString(" · ")
                        )
                    } else cam
                }
                val sorted = merged.values
                    .sortedWith { a, b -> NetworkUtils.compareIps(a.ipAddress, b.ipAddress) }
                    .mapIndexed { i, d -> d.copy(stt = i + 1) }
                val risks = RiskAnalyzer.analyze(sorted, en)
                _uiState.update {
                    it.copy(
                        isScanningCameras = false,
                        devices = sorted,
                        risks = risks,
                        securityScore = if (sorted.isEmpty()) 100 else RiskAnalyzer.score(risks)
                    )
                }
                showToast(
                    if (en) "Found ${cams.size} camera(s) via SADP/ONVIF/Dahua"
                    else "Phát hiện ${cams.size} camera qua SADP/ONVIF/Dahua"
                )
            } catch (e: Exception) {
                _uiState.update { it.copy(isScanningCameras = false) }
                showToast(e.message ?: "Camera scan failed")
            }
        }
    }

    // ---- BASELINE ----
    fun approveAllDevicesAsBaseline() {
        val s = _uiState.value
        if (s.devices.isEmpty()) {
            showToast(if (s.isEn) "Scan LAN first" else "Hãy quét mạng LAN trước")
            return
        }
        val netKey = DeviceBaseline.networkKey(s.gatewayIp, emptyMap(), s.subnetInput)
        val updated = DeviceBaseline.approve(s.baseline, netKey, s.devices, s.gatewayIp)
        storage.saveBaseline(updated)
        _uiState.update {
            it.copy(
                baseline = updated,
                currentNetKey = netKey,
                rogueFindings = emptyList()
            )
        }
        raiseAlert(
            AlertLevel.SUCCESS,
            if (s.isEn) "Baseline Saved" else "Đã lưu danh sách chuẩn",
            if (s.isEn) "${s.devices.size} device(s) approved" else "Đã duyệt ${s.devices.size} thiết bị",
            "security"
        )
        showToast(if (s.isEn) "Baseline updated (${s.devices.size})" else "Đã đặt ${s.devices.size} thiết bị làm chuẩn")
    }

    fun approveSingleDevice(device: DeviceInfo) {
        val s = _uiState.value
        val netKey = DeviceBaseline.networkKey(s.gatewayIp, emptyMap(), s.subnetInput)
        val updated = DeviceBaseline.approve(s.baseline, netKey, listOf(device), s.gatewayIp)
        storage.saveBaseline(updated)
        val netBase = DeviceBaseline.forNetwork(updated, netKey)
        _uiState.update {
            it.copy(
                baseline = updated,
                currentNetKey = netKey,
                rogueFindings = DeviceBaseline.evaluate(netBase, s.devices, s.gatewayIp, s.isEn)
            )
        }
        showToast(if (s.isEn) "Approved ${device.ipAddress}" else "Đã duyệt ${device.ipAddress}")
    }

    fun clearNetworkBaseline() {
        val s = _uiState.value
        val netKey = DeviceBaseline.networkKey(s.gatewayIp, emptyMap(), s.subnetInput)
        val updated = DeviceBaseline.clear(s.baseline, netKey)
        storage.saveBaseline(updated)
        _uiState.update { it.copy(baseline = updated, rogueFindings = emptyList()) }
        showToast(if (s.isEn) "Baseline cleared" else "Đã xóa danh sách thiết bị chuẩn")
    }

    // ---- ASSETS ----
    fun saveAsset(asset: AssetInfo) {
        val updated = _uiState.value.assets.toMutableMap().apply { put(asset.deviceKey, asset) }
        storage.saveAssets(updated)
        _uiState.update { it.copy(assets = updated) }
        showToast(if (_uiState.value.isEn) "Asset info saved" else "Đã lưu thông tin tài sản")
    }

    // ---- WAKE ON LAN ----
    fun sendWakeOnLan(device: DeviceInfo) {
        viewModelScope.launch {
            val en = _uiState.value.isEn
            val res = NetworkUtils.sendWakeOnLan(device.macAddress)
            if (res.isSuccess) {
                raiseAlert(AlertLevel.SUCCESS, "Wake-on-LAN", "${device.ipAddress} (${device.macAddress})", "lan")
                showToast(if (en) "Magic packet sent to ${device.macAddress}" else "Đã gửi gói WOL tới ${device.macAddress}")
            } else {
                showToast(if (en) "Valid MAC address required for WOL" else "Cần địa chỉ MAC hợp lệ để gửi WOL")
            }
        }
    }

    // ---- COMPARE SCANS ----
    fun selectComparePair(oldId: String, newId: String) {
        _uiState.update { it.copy(compareOldId = oldId, compareNewId = newId) }
        runComparison()
    }

    fun runComparison() {
        val s = _uiState.value
        val oldSnap = s.history.firstOrNull { it.id == s.compareOldId }
        val newSnap = s.history.firstOrNull { it.id == s.compareNewId }
        if (oldSnap == null || newSnap == null || oldSnap.id == newSnap.id) {
            _uiState.update { it.copy(comparison = null) }
            return
        }
        val result = SnapshotComparer.compare(oldSnap, newSnap, s.isEn)
        _uiState.update { it.copy(comparison = result) }
    }

    fun deleteSnapshot(id: String) {
        val updated = _uiState.value.history.filterNot { it.id == id }
        storage.saveHistory(updated)
        _uiState.update {
            it.copy(
                history = updated,
                comparison = null,
                compareOldId = if (it.compareOldId == id) "" else it.compareOldId,
                compareNewId = if (it.compareNewId == id) "" else it.compareNewId
            )
        }
    }

    // ---- WAN / PORT CHECK ----
    fun updateWanTarget(value: String) {
        _uiState.update { it.copy(wanTarget = value) }
    }

    fun updateWanPortsInput(value: String) {
        _uiState.update { it.copy(wanPortsInput = value) }
    }

    fun startOrStopWanScan() {
        if (_uiState.value.isScanningWan) {
            wanJob?.cancel()
            wanJob = null
            _uiState.update { it.copy(isScanningWan = false) }
            return
        }
        val s = _uiState.value
        val target = s.wanTarget.trim()
        if (target.isBlank()) {
            showToast(if (s.isEn) "Enter a domain or IP" else "Nhập tên miền hoặc IP")
            return
        }
        val customPorts = s.wanPortsInput.split(',', ' ', ';')
            .mapNotNull { it.trim().toIntOrNull() }
            .filter { it in 1..65535 }
            .distinct()
        val ports = customPorts.ifEmpty { NetworkConstants.TOP_WAN_PORTS.toList() }

        _uiState.update { it.copy(isScanningWan = true, wanDone = 0, wanTotal = ports.size, wanResults = emptyList()) }
        val collected = mutableListOf<WanPortResult>()
        wanJob = viewModelScope.launch {
            try {
                val results = wanEngine.scanPorts(target, ports, NetworkConstants.WAN_PORT_TIMEOUT_MS) { res, done, total ->
                    synchronized(collected) { collected.add(res) }
                    val sorted = synchronized(collected) { collected.sortedWith(compareByDescending<WanPortResult> { it.isOpen }.thenBy { it.port }) }
                    _uiState.update { it.copy(wanDone = done, wanTotal = total, wanResults = sorted) }
                }
                val finalSorted = results.sortedWith(compareByDescending<WanPortResult> { it.isOpen }.thenBy { it.port })
                _uiState.update { it.copy(isScanningWan = false, wanResults = finalSorted) }
                showToast(
                    if (s.isEn) "${finalSorted.count { it.isOpen }} open port(s) found"
                    else "Tìm thấy ${finalSorted.count { it.isOpen }} cổng đang mở"
                )
            } catch (_: kotlinx.coroutines.CancellationException) {
                _uiState.update { it.copy(isScanningWan = false) }
            }
        }
    }

    fun lookupGeoIp() {
        val target = _uiState.value.wanTarget.trim()
        if (target.isBlank()) return
        _uiState.update { it.copy(isLoadingGeo = true) }
        viewModelScope.launch {
            val res = wanEngine.lookupGeoIp(target)
            _uiState.update { it.copy(isLoadingGeo = false, geoIpResult = res) }
        }
    }

    fun inspectSsl() {
        val target = _uiState.value.wanTarget.trim()
        if (target.isBlank()) return
        _uiState.update { it.copy(isLoadingSsl = true) }
        viewModelScope.launch {
            val res = wanEngine.inspectSsl(target, 443)
            _uiState.update { it.copy(isLoadingSsl = false, sslInfo = res) }
        }
    }

    // ---- MONITOR ----
    fun updateMonitorTarget(value: String) {
        _uiState.update { it.copy(monitorTarget = value) }
    }

    fun updateMonitorInterval(sec: Int) {
        _uiState.update { it.copy(monitorIntervalSec = sec.coerceIn(1, 30)) }
    }

    fun startOrStopMonitor() {
        val ctx = getApplication<Application>()
        if (_uiState.value.isMonitoring) {
            MonitorForegroundService.stop(ctx)
            _uiState.update { it.copy(isMonitoring = false) }
            showToast(if (_uiState.value.isEn) "Monitor stopped" else "Đã dừng giám sát IP")
            return
        }
        val target = _uiState.value.monitorTarget.trim()
        if (target.isBlank()) {
            showToast(if (_uiState.value.isEn) "Enter target IP or domain" else "Nhập IP hoặc tên miền")
            return
        }
        val interval = _uiState.value.monitorIntervalSec
        _uiState.update { it.copy(isMonitoring = true, monitorReport = null) }
        MonitorForegroundService.start(ctx, target, interval)
    }

    // ---- WIFI METER & FLOORPLAN HEATMAP ----
    fun refreshWifiScan() {
        val ctx = getApplication<Application>()
        val now = System.currentTimeMillis()
        val recent = _uiState.value.wifiScanTimestamps.filter { now - it < 120_000L }
        val updatedStamps = (recent + now).takeLast(4)
        _uiState.update { it.copy(isScanningWifi = true, wifiScanTimestamps = updatedStamps) }
        viewModelScope.launch(Dispatchers.IO) {
            val conn = WifiProReader.readConnected(ctx)
            val aps = WifiProReader.scanNearby(ctx, conn.bssid)
            val advice = ChannelAdvisor.analyze(aps, _uiState.value.isEn)
            _uiState.update {
                it.copy(
                    wifiInfo = conn,
                    nearbyAps = aps,
                    channelAdvice = advice,
                    isScanningWifi = false
                )
            }
        }
    }

    fun updateWifiFloorplanUri(uri: String) {
        storage.saveFloorplanUri(uri)
        _uiState.update { it.copy(wifiFloorplanUri = uri) }
    }

    fun recordWifiSample(label: String, x: Float = -1f, y: Float = -1f) {
        val info = _uiState.value.wifiInfo
        if (!info.connected || info.rssi >= 0) {
            showToast(if (_uiState.value.isEn) "Connect to Wi-Fi first" else "Hãy kết nối Wi-Fi trước")
            return
        }
        val sample = WifiLocationSample(
            label = label.ifBlank { "Zone #${_uiState.value.wifiSamples.size + 1}" },
            rssi = info.rssi,
            channel = info.channel,
            band = info.band,
            ssid = info.ssid,
            x = x,
            y = y
        )
        val updated = (_uiState.value.wifiSamples + sample).takeLast(60)
        storage.saveWifiSamples(updated)
        _uiState.update { it.copy(wifiSamples = updated) }
        showToast(if (_uiState.value.isEn) "Logged ${sample.label}: ${sample.rssi} dBm" else "Đã lưu ${sample.label}: ${sample.rssi} dBm")
    }

    fun clearWifiSamples() {
        storage.saveWifiSamples(emptyList())
        _uiState.update { it.copy(wifiSamples = emptyList()) }
    }

    // ---- TOPOLOGY ----
    fun updateTopologyLayout(layout: String) {
        _uiState.update { it.copy(topologyLayout = layout) }
    }

    fun updateTopologyNodePosition(ip: String, normX: Float, normY: Float) {
        val clamped = normX.coerceIn(0.06f, 0.94f) to normY.coerceIn(0.08f, 0.92f)
        val updated = _uiState.value.topologyPositions.toMutableMap().apply { put(ip, clamped) }
        _uiState.update { it.copy(topologyPositions = updated) }
        storage.saveTopoPositions(updated.mapValues { listOf(it.value.first, it.value.second) })
    }

    fun resetTopologyLayout() {
        storage.saveTopoPositions(emptyMap())
        _uiState.update { it.copy(topologyPositions = emptyMap()) }
        showToast(if (_uiState.value.isEn) "Topology layout reset" else "Đã đặt lại bố cục sơ đồ")
    }

    // ---- SPEED TEST ----
    fun startOrStopSpeedTest() {
        if (_uiState.value.isRunningSpeed) {
            speedJob?.cancel()
            speedJob = null
            _uiState.update { it.copy(isRunningSpeed = false, speedProgress = SpeedTestProgress("idle")) }
            return
        }
        val wifi = _uiState.value.wifiInfo
        _uiState.update { it.copy(isRunningSpeed = true, speedError = null, speedProgress = SpeedTestProgress("ping")) }
        speedJob = viewModelScope.launch {
            try {
                val res = speedEngine.runSpeedTest(
                    ssid = wifi.ssid,
                    band = wifi.band,
                    rssi = wifi.rssi,
                    channel = wifi.channel
                ) { prog ->
                    _uiState.update { it.copy(speedProgress = prog) }
                }
                val updated = (_uiState.value.speedHistory + res).takeLast(NetworkConstants.MAX_SPEED_HISTORY)
                storage.saveSpeedHistory(updated)
                _uiState.update { it.copy(isRunningSpeed = false, speedHistory = updated) }
                raiseAlert(
                    AlertLevel.INFO,
                    if (_uiState.value.isEn) "Speed Test Done" else "Hoàn tất đo tốc độ",
                    "↓ %.1f · ↑ %.1f Mbps · %s".format(res.downMbps, res.upMbps, res.grade),
                    "speed"
                )
            } catch (_: kotlinx.coroutines.CancellationException) {
                _uiState.update { it.copy(isRunningSpeed = false) }
            } catch (e: Exception) {
                _uiState.update { it.copy(isRunningSpeed = false, speedError = e.message ?: "Speed test failed") }
            }
        }
    }

    // ---- EXPORT ----
    fun exportHtmlReport() {
        val s = _uiState.value
        val ctx = getApplication<Application>()
        val html = ReportExporter.buildHtmlReport(s.devices, s.assets, s.latestSpeed, s.wifiInfo.ssid, s.wifiInfo.rssi, s.isEn)
        ReportExporter.shareFile(
            ctx,
            "Hachihi_Report_${ReportExporter.timestampSuffix()}.html",
            html,
            "text/html",
            if (s.isEn) "Share HTML Report" else "Chia sẻ báo cáo HTML"
        )
    }

    fun exportCsvReport() {
        val s = _uiState.value
        val ctx = getApplication<Application>()
        val csv = ReportExporter.buildCsv(s.devices, s.assets)
        ReportExporter.shareFile(
            ctx,
            "Hachihi_Devices_${ReportExporter.timestampSuffix()}.csv",
            csv,
            "text/csv",
            if (s.isEn) "Share CSV Export" else "Chia sẻ file CSV"
        )
    }

    fun exportPdfReport() {
        val s = _uiState.value
        val ctx = getApplication<Application>()
        viewModelScope.launch(Dispatchers.IO) {
            runCatching {
                ReportExporter.exportPdfReport(ctx, s.devices, s.assets, s.isEn)
            }.onSuccess { file ->
                ReportExporter.shareExistingFile(
                    ctx,
                    file,
                    "application/pdf",
                    if (s.isEn) "Share PDF Report" else "Chia sẻ báo cáo PDF"
                )
            }.onFailure { err ->
                showToast(err.message ?: "PDF export failed")
            }
        }
    }

    fun exportWanCsv() {
        val s = _uiState.value
        if (s.wanResults.isEmpty()) return
        val ctx = getApplication<Application>()
        val csv = ReportExporter.buildWanCsv(s.wanTarget.ifBlank { "wan" }, s.wanResults)
        ReportExporter.shareFile(
            ctx,
            "Hachihi_WAN_${ReportExporter.timestampSuffix()}.csv",
            csv,
            "text/csv",
            if (s.isEn) "Share WAN CSV" else "Chia sẻ CSV kiểm tra WAN"
        )
    }

    fun exportCompareCsv() {
        val cmp = _uiState.value.comparison ?: return
        val ctx = getApplication<Application>()
        val csv = ReportExporter.buildCompareCsv(cmp)
        ReportExporter.shareFile(
            ctx,
            "Hachihi_Compare_${ReportExporter.timestampSuffix()}.csv",
            csv,
            "text/csv",
            if (_uiState.value.isEn) "Share Comparison CSV" else "Chia sẻ CSV so sánh"
        )
    }

    fun exportCompareHtml() {
        val cmp = _uiState.value.comparison ?: return
        val ctx = getApplication<Application>()
        val html = ReportExporter.buildCompareHtml(cmp, _uiState.value.isEn)
        ReportExporter.shareFile(
            ctx,
            "Hachihi_Compare_${ReportExporter.timestampSuffix()}.html",
            html,
            "text/html",
            if (_uiState.value.isEn) "Share Comparison HTML" else "Chia sẻ HTML so sánh"
        )
    }

    // ---- OUI UPDATER ----
    fun updateOuiFromGitHub() {
        if (_uiState.value.isUpdatingOui) return
        val ctx = getApplication<Application>()
        val en = _uiState.value.isEn
        _uiState.update { it.copy(isUpdatingOui = true) }
        viewModelScope.launch {
            DeviceClassifier.updateOuiFromGitHub(ctx)
                .onSuccess { count ->
                    _uiState.update { it.copy(isUpdatingOui = false, ouiCount = count) }
                    showToast(if (en) "OUI updated: $count vendors" else "Đã cập nhật OUI: $count mã hãng")
                }
                .onFailure { err ->
                    _uiState.update { it.copy(isUpdatingOui = false) }
                    showToast((if (en) "OUI update failed: " else "Lỗi cập nhật OUI: ") + (err.message ?: "error"))
                }
        }
    }

    // ---- ENCRYPTED ALERT SECRETS & OUTBOUND SENDERS ----
    fun saveAlertSecrets(
        telegramToken: String,
        telegramChatId: String,
        webhookUrl: String,
        slackToken: String,
        slackChannelId: String
    ) {
        secretStore.put(SecretStore.KEY_TELEGRAM_TOKEN, telegramToken.trim())
        secretStore.put(SecretStore.KEY_TELEGRAM_CHAT_ID, telegramChatId.trim())
        secretStore.put(SecretStore.KEY_WEBHOOK_URL, webhookUrl.trim())
        secretStore.put(SecretStore.KEY_SLACK_TOKEN, slackToken.trim())
        secretStore.put(SecretStore.KEY_SLACK_CHANNEL, slackChannelId.trim())
        _uiState.update {
            it.copy(
                telegramToken = telegramToken.trim(),
                telegramChatId = telegramChatId.trim(),
                webhookUrl = webhookUrl.trim(),
                slackToken = slackToken.trim(),
                slackChannelId = slackChannelId.trim()
            )
        }
        showToast(if (_uiState.value.isEn) "Encrypted credentials saved" else "Đã lưu mã hóa bằng Android Keystore")
    }

    private fun dispatchExternalAlert(title: String, message: String) {
        val s = _uiState.value
        viewModelScope.launch {
            if (s.telegramToken.isNotBlank() && s.telegramChatId.isNotBlank()) {
                NotificationSender.sendTelegram(s.telegramToken, s.telegramChatId, "$title\n$message")
            }
            if (s.webhookUrl.isNotBlank()) {
                NotificationSender.sendWebhook(s.webhookUrl, title, message)
            }
        }
    }

    fun testTelegram() {
        val s = _uiState.value
        _uiState.update { it.copy(isSendingAlertTest = true) }
        viewModelScope.launch {
            NotificationSender.sendTelegram(
                s.telegramToken,
                s.telegramChatId,
                "Hachihi Network Scanner: Test alert OK (${nowTimestamp()})"
            ).onSuccess { msg ->
                _uiState.update { it.copy(isSendingAlertTest = false) }
                showToast(msg)
            }.onFailure { err ->
                _uiState.update { it.copy(isSendingAlertTest = false) }
                showToast(err.message ?: "Telegram failed")
            }
        }
    }

    fun testWebhook() {
        val s = _uiState.value
        _uiState.update { it.copy(isSendingAlertTest = true) }
        viewModelScope.launch {
            NotificationSender.sendWebhook(
                s.webhookUrl,
                "Hachihi Network Scanner",
                "Test webhook alert OK (${nowTimestamp()})"
            ).onSuccess { msg ->
                _uiState.update { it.copy(isSendingAlertTest = false) }
                showToast(msg)
            }.onFailure { err ->
                _uiState.update { it.copy(isSendingAlertTest = false) }
                showToast(err.message ?: "Webhook failed")
            }
        }
    }

    fun sendSlackCsvReport() {
        val s = _uiState.value
        if (s.devices.isEmpty()) {
            showToast(if (s.isEn) "Scan LAN first" else "Hãy quét LAN trước")
            return
        }
        val csv = ReportExporter.buildCsv(s.devices, s.assets)
        val fileName = "Hachihi_Devices_${ReportExporter.timestampSuffix()}.csv"
        _uiState.update { it.copy(isSendingAlertTest = true) }
        viewModelScope.launch {
            NotificationSender.sendSlackCsv(
                s.slackToken,
                s.slackChannelId,
                fileName,
                csv,
                "Hachihi Network Scanner report: ${s.devices.size} devices (${s.subnetInput})"
            ).onSuccess { msg ->
                _uiState.update { it.copy(isSendingAlertTest = false) }
                showToast(msg)
            }.onFailure { err ->
                _uiState.update { it.copy(isSendingAlertTest = false) }
                showToast(err.message ?: "Slack upload failed")
            }
        }
    }

    // ---- SETTINGS ----
    fun updateSettings(transform: (AppSettingsData) -> AppSettingsData) {
        val updated = transform(_uiState.value.settings)
        storage.saveSettings(updated)
        val en = updated.language == "en"
        val risks = RiskAnalyzer.analyze(_uiState.value.devices, en)
        _uiState.update {
            it.copy(
                settings = updated,
                scanMode = updated.defaultScanMode,
                risks = risks,
                securityScore = if (it.devices.isEmpty()) 100 else RiskAnalyzer.score(risks)
            )
        }
    }

    fun toggleLanguage() {
        updateSettings { it.copy(language = if (it.language == "vi") "en" else "vi") }
    }

    override fun onCleared() {
        super.onCleared()
        lanJob?.cancel()
        wanJob?.cancel()
        speedJob?.cancel()
    }
}
