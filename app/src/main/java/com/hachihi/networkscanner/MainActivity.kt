package com.hachihi.networkscanner

import android.os.Bundle
import androidx.activity.ComponentActivity
import androidx.activity.compose.BackHandler
import androidx.activity.compose.setContent
import androidx.activity.enableEdgeToEdge
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.BoxWithConstraints
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.WindowInsets
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.safeDrawing
import androidx.compose.material.icons.Icons
import androidx.compose.material.icons.automirrored.outlined.ArrowBack
import androidx.compose.material.icons.filled.Dashboard
import androidx.compose.material.icons.filled.Devices
import androidx.compose.material.icons.filled.GridView
import androidx.compose.material.icons.filled.MonitorHeart
import androidx.compose.material.icons.filled.Shield
import androidx.compose.material.icons.outlined.Dashboard
import androidx.compose.material.icons.outlined.Devices
import androidx.compose.material.icons.outlined.GridView
import androidx.compose.material.icons.outlined.MonitorHeart
import androidx.compose.material.icons.outlined.Shield
import androidx.compose.material.icons.outlined.Translate
import androidx.compose.material3.ExperimentalMaterial3Api
import androidx.compose.material3.Icon
import androidx.compose.material3.IconButton
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.NavigationBar
import androidx.compose.material3.NavigationBarItem
import androidx.compose.material3.NavigationBarItemDefaults
import androidx.compose.material3.NavigationRail
import androidx.compose.material3.NavigationRailItem
import androidx.compose.material3.Scaffold
import androidx.compose.material3.SnackbarHost
import androidx.compose.material3.SnackbarHostState
import androidx.compose.material3.Text
import androidx.compose.material3.TopAppBar
import androidx.compose.material3.TopAppBarDefaults
import androidx.compose.runtime.Composable
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.saveable.rememberSaveable
import androidx.compose.runtime.setValue
import androidx.compose.ui.Modifier
import androidx.compose.ui.graphics.vector.ImageVector
import androidx.compose.ui.platform.testTag
import androidx.compose.ui.unit.dp
import androidx.lifecycle.compose.collectAsStateWithLifecycle
import androidx.lifecycle.viewmodel.compose.viewModel
import com.hachihi.networkscanner.ui.components.DeviceDetailSheet
import com.hachihi.networkscanner.ui.screens.AboutScreen
import com.hachihi.networkscanner.ui.screens.AssetsScreen
import com.hachihi.networkscanner.ui.screens.CamerasScreen
import com.hachihi.networkscanner.ui.screens.CompareScansScreen
import com.hachihi.networkscanner.ui.screens.LanDevicesScreen
import com.hachihi.networkscanner.ui.screens.MonitorScreen
import com.hachihi.networkscanner.ui.screens.MoreHubScreen
import com.hachihi.networkscanner.ui.screens.OverviewScreen
import com.hachihi.networkscanner.ui.screens.SecurityAuditScreen
import com.hachihi.networkscanner.ui.screens.SettingsScreen
import com.hachihi.networkscanner.ui.screens.SpeedTestScreen
import com.hachihi.networkscanner.ui.screens.TopologyScreen
import com.hachihi.networkscanner.ui.screens.WanCheckScreen
import com.hachihi.networkscanner.ui.screens.WifiMeterScreen
import com.hachihi.networkscanner.ui.theme.AppColors
import com.hachihi.networkscanner.ui.theme.HachihiTheme
import com.hachihi.networkscanner.ui.viewmodel.ScannerViewModel

private data class NavTab(
    val route: String,
    val labelVi: String,
    val labelEn: String,
    val iconOutlined: ImageVector,
    val iconFilled: ImageVector
)

private val primaryTabs = listOf(
    NavTab("overview", "Tổng quan", "Overview", Icons.Outlined.Dashboard, Icons.Filled.Dashboard),
    NavTab("devices", "Thiết bị", "Devices", Icons.Outlined.Devices, Icons.Filled.Devices),
    NavTab("security", "Bảo mật", "Security", Icons.Outlined.Shield, Icons.Filled.Shield),
    NavTab("monitor", "Giám sát", "Monitor", Icons.Outlined.MonitorHeart, Icons.Filled.MonitorHeart),
    NavTab("more", "Thêm", "More", Icons.Outlined.GridView, Icons.Filled.GridView)
)

private val primaryRoutes = primaryTabs.map { it.route }.toSet()

class MainActivity : ComponentActivity() {
    override fun onCreate(savedInstanceState: Bundle?) {
        enableEdgeToEdge()
        super.onCreate(savedInstanceState)
        setContent {
            HachihiTheme {
                HachihiScannerApp()
            }
        }
    }
}

@OptIn(ExperimentalMaterial3Api::class)
@Composable
fun HachihiScannerApp(vm: ScannerViewModel = viewModel()) {
    val state by vm.uiState.collectAsStateWithLifecycle()
    val en = state.isEn
    var currentRoute by rememberSaveable { mutableStateOf("overview") }
    val snackbarHostState = remember { SnackbarHostState() }

    LaunchedEffect(state.toastMessage) {
        state.toastMessage?.let { msg ->
            snackbarHostState.showSnackbar(msg)
            vm.clearToast()
        }
    }

    val isSubScreen = currentRoute !in primaryRoutes
    BackHandler(enabled = currentRoute != "overview") {
        currentRoute = if (isSubScreen) "more" else "overview"
    }

    val topTitle = when (currentRoute) {
        "overview" -> "Hachihi Scanner"
        "devices" -> if (en) "LAN Devices" else "Thiết bị LAN"
        "security" -> if (en) "Security Audit" else "Đánh giá an ninh"
        "monitor" -> if (en) "IP Monitor" else "Giám sát IP"
        "more" -> if (en) "Network Tools" else "Công cụ mạng"
        "topology" -> if (en) "Topology Map" else "Sơ đồ mạng"
        "cameras" -> if (en) "Cameras / NVR" else "Camera an ninh"
        "assets" -> if (en) "IT Assets" else "Tài sản IT"
        "wan" -> if (en) "WAN Port Check" else "Check Port WAN"
        "compare" -> if (en) "Compare Scans" else "So sánh lần quét"
        "wifi" -> "WiFi Meter"
        "speed" -> "Speed Test"
        "settings" -> if (en) "Settings" else "Cài đặt"
        "about" -> if (en) "About Hachihi" else "Về Hachihi"
        else -> "Hachihi Scanner"
    }

    BoxWithConstraints(modifier = Modifier.fillMaxSize()) {
        val useRail = maxWidth >= 600.dp

        Scaffold(
            containerColor = AppColors.Bg,
            contentWindowInsets = WindowInsets.safeDrawing,
            snackbarHost = { SnackbarHost(snackbarHostState) },
            topBar = {
                TopAppBar(
                    colors = TopAppBarDefaults.topAppBarColors(
                        containerColor = AppColors.BgDeep,
                        titleContentColor = AppColors.TextBright
                    ),
                    navigationIcon = {
                        if (isSubScreen) {
                            IconButton(onClick = { currentRoute = "more" }) {
                                Icon(Icons.AutoMirrored.Outlined.ArrowBack, contentDescription = "Back", tint = AppColors.Text)
                            }
                        }
                    },
                    title = {
                        Text(topTitle, style = MaterialTheme.typography.titleLarge)
                    },
                    actions = {
                        IconButton(
                            onClick = { vm.toggleLanguage() },
                            modifier = Modifier.testTag("language_toggle_button")
                        ) {
                            Icon(Icons.Outlined.Translate, contentDescription = if (en) "Switch to Vietnamese" else "Switch to English", tint = AppColors.Accent)
                        }
                    }
                )
            },
            bottomBar = {
                if (!useRail) {
                    NavigationBar(containerColor = AppColors.BgDeep) {
                        val activeRoot = if (isSubScreen) "more" else currentRoute
                        primaryTabs.forEach { tab ->
                            val selected = activeRoot == tab.route
                            NavigationBarItem(
                                selected = selected,
                                onClick = { currentRoute = tab.route },
                                icon = {
                                    Icon(
                                        imageVector = if (selected) tab.iconFilled else tab.iconOutlined,
                                        contentDescription = if (en) tab.labelEn else tab.labelVi
                                    )
                                },
                                label = { Text(if (en) tab.labelEn else tab.labelVi) },
                                colors = NavigationBarItemDefaults.colors(
                                    selectedIconColor = AppColors.Accent,
                                    selectedTextColor = AppColors.Accent,
                                    indicatorColor = AppColors.Blue.copy(alpha = 0.25f),
                                    unselectedIconColor = AppColors.Muted,
                                    unselectedTextColor = AppColors.Muted
                                )
                            )
                        }
                    }
                }
            }
        ) { innerPadding ->
            Row(
                modifier = Modifier
                    .fillMaxSize()
                    .padding(innerPadding)
            ) {
                if (useRail) {
                    NavigationRail(containerColor = AppColors.BgDeep) {
                        val activeRoot = if (isSubScreen) "more" else currentRoute
                        primaryTabs.forEach { tab ->
                            val selected = activeRoot == tab.route
                            NavigationRailItem(
                                selected = selected,
                                onClick = { currentRoute = tab.route },
                                icon = { Icon(if (selected) tab.iconFilled else tab.iconOutlined, contentDescription = null) },
                                label = { Text(if (en) tab.labelEn else tab.labelVi) }
                            )
                        }
                    }
                }

                Box(modifier = Modifier.weight(1f).fillMaxSize()) {
                    when (currentRoute) {
                        "overview" -> OverviewScreen(
                            state = state,
                            onNavigate = { currentRoute = it },
                            onQuickScanLan = {
                                currentRoute = "devices"
                                if (!state.isScanningLan) vm.startOrStopLanScan()
                            },
                            onExportReport = { vm.exportHtmlReport() }
                        )
                        "devices" -> LanDevicesScreen(
                            state = state,
                            onSubnetChange = vm::updateSubnetInput,
                            onModeChange = vm::updateScanMode,
                            onToggleScan = vm::startOrStopLanScan,
                            onSearchChange = vm::updateLanSearch,
                            onFilterChange = vm::updateLanFilter,
                            onSelectDevice = vm::selectDevice
                        )
                        "security" -> SecurityAuditScreen(
                            state = state,
                            onApproveAllBaseline = vm::approveAllDevicesAsBaseline,
                            onClearBaseline = vm::clearNetworkBaseline,
                            onApproveDevice = vm::approveSingleDevice
                        )
                        "monitor" -> MonitorScreen(
                            state = state,
                            onTargetChange = vm::updateMonitorTarget,
                            onIntervalChange = vm::updateMonitorInterval,
                            onToggleMonitor = vm::startOrStopMonitor
                        )
                        "more" -> MoreHubScreen(
                            isEnglish = en,
                            onNavigate = { currentRoute = it },
                            onExportReport = { vm.exportHtmlReport() },
                            onExportPdf = { vm.exportPdfReport() }
                        )
                        "topology" -> TopologyScreen(
                            state = state,
                            onSelectDevice = vm::selectDevice,
                            onLayoutChange = vm::updateTopologyLayout,
                            onNodeMoved = vm::updateTopologyNodePosition,
                            onResetLayout = vm::resetTopologyLayout
                        )
                        "cameras" -> CamerasScreen(
                            state = state,
                            onSelectDevice = vm::selectDevice,
                            onScanCameras = vm::scanCamerasOnly
                        )
                        "assets" -> AssetsScreen(
                            state = state,
                            onSelectDevice = vm::selectDevice,
                            onExportCsv = vm::exportCsvReport,
                            onExportHtml = vm::exportHtmlReport
                        )
                        "wan" -> WanCheckScreen(
                            state = state,
                            onTargetChange = vm::updateWanTarget,
                            onPortsChange = vm::updateWanPortsInput,
                            onToggleScan = vm::startOrStopWanScan,
                            onLookupGeo = vm::lookupGeoIp,
                            onInspectSsl = vm::inspectSsl,
                            onExportCsv = vm::exportWanCsv
                        )
                        "compare" -> CompareScansScreen(
                            state = state,
                            onSelectPair = vm::selectComparePair,
                            onRunCompare = vm::runComparison,
                            onDeleteSnapshot = vm::deleteSnapshot,
                            onExportCsv = vm::exportCompareCsv,
                            onExportHtml = vm::exportCompareHtml
                        )
                        "wifi" -> WifiMeterScreen(
                            state = state,
                            onScanNearby = vm::refreshWifiScan,
                            onLogSample = vm::recordWifiSample,
                            onClearSamples = vm::clearWifiSamples,
                            onFloorplanSelected = vm::updateWifiFloorplanUri
                        )
                        "speed" -> SpeedTestScreen(
                            state = state,
                            onToggleTest = vm::startOrStopSpeedTest
                        )
                        "settings" -> SettingsScreen(
                            state = state,
                            onUpdateSettings = vm::updateSettings,
                            onUpdateOui = vm::updateOuiFromGitHub,
                            onSaveSecrets = vm::saveAlertSecrets,
                            onTestTelegram = vm::testTelegram,
                            onTestWebhook = vm::testWebhook,
                            onSendSlackCsv = vm::sendSlackCsvReport
                        )
                        "about" -> AboutScreen(isEnglish = en)
                    }
                }
            }
        }
    }

    state.selectedDevice?.let { device ->
        DeviceDetailSheet(
            device = device,
            existingAsset = state.assets[device.deviceKey],
            isEnglish = en,
            onDismiss = { vm.selectDevice(null) },
            onSaveAsset = vm::saveAsset,
            onApproveBaseline = vm::approveSingleDevice,
            onWakeOnLan = vm::sendWakeOnLan,
            onMonitorHost = { host ->
                vm.updateMonitorTarget(host)
                currentRoute = "monitor"
                if (!state.isMonitoring) vm.startOrStopMonitor()
            }
        )
    }
}
