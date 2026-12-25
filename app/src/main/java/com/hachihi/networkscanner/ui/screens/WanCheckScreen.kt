package com.hachihi.networkscanner.ui.screens

import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.PaddingValues
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.Spacer
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.height
import androidx.compose.foundation.layout.width
import androidx.compose.foundation.lazy.LazyColumn
import androidx.compose.foundation.lazy.items
import androidx.compose.foundation.layout.ExperimentalLayoutApi
import androidx.compose.foundation.layout.FlowRow
import androidx.compose.material.icons.Icons
import androidx.compose.material.icons.outlined.Lock
import androidx.compose.material.icons.outlined.PlayArrow
import androidx.compose.material.icons.outlined.Public
import androidx.compose.material.icons.outlined.Stop
import androidx.compose.material.icons.outlined.TableChart
import androidx.compose.material3.Button
import androidx.compose.material3.ButtonDefaults
import androidx.compose.material3.CircularProgressIndicator
import androidx.compose.material3.FilterChip
import androidx.compose.material3.Icon
import androidx.compose.material3.LinearProgressIndicator
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.OutlinedButton
import androidx.compose.material3.OutlinedTextField
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.platform.testTag
import androidx.compose.ui.unit.dp
import com.hachihi.networkscanner.ui.components.PanelCard
import com.hachihi.networkscanner.ui.components.SectionHeader
import com.hachihi.networkscanner.ui.components.StatusPill
import com.hachihi.networkscanner.ui.theme.AppColors
import com.hachihi.networkscanner.ui.theme.JetBrainsMonoFamily
import com.hachihi.networkscanner.ui.viewmodel.MainUiState

@OptIn(ExperimentalLayoutApi::class)
@Composable
fun WanCheckScreen(
    state: MainUiState,
    onTargetChange: (String) -> Unit,
    onPortsChange: (String) -> Unit,
    onToggleScan: () -> Unit,
    onLookupGeo: () -> Unit,
    onInspectSsl: () -> Unit,
    onExportCsv: () -> Unit
) {
    val en = state.isEn
    LazyColumn(
        modifier = Modifier.fillMaxSize(),
        contentPadding = PaddingValues(16.dp),
        verticalArrangement = Arrangement.spacedBy(10.dp)
    ) {
        item {
            PanelCard(modifier = Modifier.fillMaxWidth()) {
                Column(verticalArrangement = Arrangement.spacedBy(10.dp)) {
                    OutlinedTextField(
                        value = state.wanTarget,
                        onValueChange = onTargetChange,
                        label = { Text(if (en) "Domain or Public IP" else "Tên miền hoặc IP WAN") },
                        placeholder = { Text("example.com") },
                        singleLine = true,
                        modifier = Modifier.fillMaxWidth().testTag("wan_target_input"),
                        textStyle = MaterialTheme.typography.bodyMedium.copy(fontFamily = JetBrainsMonoFamily)
                    )
                    OutlinedTextField(
                        value = state.wanPortsInput,
                        onValueChange = onPortsChange,
                        label = { Text(if (en) "Ports (blank = Top 46)" else "Cổng (trống = 46 cổng phổ biến)") },
                        placeholder = { Text("80, 443, 22, 5000, 3389") },
                        singleLine = true,
                        modifier = Modifier.fillMaxWidth(),
                        textStyle = MaterialTheme.typography.bodyMedium.copy(fontFamily = JetBrainsMonoFamily)
                    )
                    FlowRow(
                        horizontalArrangement = Arrangement.spacedBy(8.dp),
                        verticalArrangement = Arrangement.spacedBy(4.dp)
                    ) {
                        FilterChip(
                            selected = state.wanPortsInput.isBlank(),
                            onClick = { onPortsChange("") },
                            label = { Text("Top 46") }
                        )
                        FilterChip(
                            selected = state.wanPortsInput == "22, 80, 443, 3389, 5000, 5001, 8080, 8291, 8443",
                            onClick = { onPortsChange("22, 80, 443, 3389, 5000, 5001, 8080, 8291, 8443") },
                            label = { Text(if (en) "Web & Admin" else "Web & Quản trị") }
                        )
                        FilterChip(
                            selected = state.wanPortsInput == "80, 554, 8000, 8899, 37777, 8080",
                            onClick = { onPortsChange("80, 554, 8000, 8899, 37777, 8080") },
                            label = { Text("Camera") }
                        )
                    }
                    Button(
                        onClick = onToggleScan,
                        colors = ButtonDefaults.buttonColors(
                            containerColor = if (state.isScanningWan) AppColors.Bad else AppColors.Blue,
                            contentColor = AppColors.TextBright
                        ),
                        modifier = Modifier.fillMaxWidth().height(48.dp).testTag("wan_scan_button")
                    ) {
                        Icon(if (state.isScanningWan) Icons.Outlined.Stop else Icons.Outlined.PlayArrow, contentDescription = null)
                        Spacer(Modifier.width(8.dp))
                        Text(
                            if (state.isScanningWan) {
                                if (en) "Stop Port Check" else "Dừng kiểm tra"
                            } else {
                                if (en) "Check WAN Ports" else "Kiểm tra cổng WAN"
                            }
                        )
                    }
                    Row(modifier = Modifier.fillMaxWidth(), horizontalArrangement = Arrangement.spacedBy(8.dp)) {
                        OutlinedButton(onClick = onLookupGeo, modifier = Modifier.weight(1f).height(48.dp)) {
                            Icon(Icons.Outlined.Public, contentDescription = null)
                            Spacer(Modifier.width(6.dp))
                            Text("GeoIP")
                        }
                        OutlinedButton(onClick = onInspectSsl, modifier = Modifier.weight(1f).height(48.dp)) {
                            Icon(Icons.Outlined.Lock, contentDescription = null)
                            Spacer(Modifier.width(6.dp))
                            Text("SSL / TLS")
                        }
                    }
                    if (state.isScanningWan || state.wanTotal > 0) {
                        val frac = if (state.wanTotal > 0) state.wanDone.toFloat() / state.wanTotal else 0f
                        LinearProgressIndicator(
                            progress = { frac.coerceIn(0f, 1f) },
                            color = AppColors.Accent,
                            trackColor = AppColors.Border,
                            modifier = Modifier.fillMaxWidth()
                        )
                        Text(
                            "${state.wanDone}/${state.wanTotal} · ${state.wanResults.count { it.isOpen }} OPEN",
                            style = MaterialTheme.typography.labelSmall.copy(fontFamily = JetBrainsMonoFamily),
                            color = AppColors.Muted
                        )
                    }
                }
            }
        }

        // GeoIP card
        if (state.isLoadingGeo || state.geoIpResult != null) {
            item {
                PanelCard(modifier = Modifier.fillMaxWidth()) {
                    if (state.isLoadingGeo) {
                        Row(verticalAlignment = Alignment.CenterVertically, horizontalArrangement = Arrangement.spacedBy(10.dp)) {
                            CircularProgressIndicator(color = AppColors.Accent, strokeWidth = 2.dp, modifier = Modifier.height(20.dp).width(20.dp))
                            Text(if (en) "Looking up GeoIP..." else "Đang tra cứu GeoIP...", color = AppColors.Muted)
                        }
                    } else {
                        val g = state.geoIpResult!!
                        Column(verticalArrangement = Arrangement.spacedBy(4.dp)) {
                            Row(modifier = Modifier.fillMaxWidth(), horizontalArrangement = Arrangement.SpaceBetween) {
                                Text("GeoIP · ${g.ipAddress}", style = MaterialTheme.typography.titleSmall.copy(fontFamily = JetBrainsMonoFamily), color = AppColors.TextBright)
                                StatusPill(g.cachedSource.ifBlank { "API" }, AppColors.Accent)
                            }
                            Text("${g.country} ${if (g.city.isNotBlank()) "· ${g.city}" else ""}", style = MaterialTheme.typography.bodySmall, color = AppColors.Text)
                            Text("ISP: ${g.isp.ifBlank { "-" }} ${if (g.asNumber.isNotBlank()) "(${g.asNumber})" else ""}", style = MaterialTheme.typography.bodySmall, color = AppColors.Muted)
                            val flags = buildList {
                                if (g.isVpn) add("VPN")
                                if (g.isProxy) add("Proxy")
                                if (g.isTor) add("Tor")
                                if (g.isDatacenter) add("Datacenter")
                            }
                            if (flags.isNotEmpty()) {
                                Row(horizontalArrangement = Arrangement.spacedBy(6.dp)) {
                                    flags.forEach { StatusPill(it, AppColors.Amber) }
                                }
                            }
                        }
                    }
                }
            }
        }

        // SSL card
        if (state.isLoadingSsl || state.sslInfo != null) {
            item {
                PanelCard(modifier = Modifier.fillMaxWidth()) {
                    if (state.isLoadingSsl) {
                        Row(verticalAlignment = Alignment.CenterVertically, horizontalArrangement = Arrangement.spacedBy(10.dp)) {
                            CircularProgressIndicator(color = AppColors.Good, strokeWidth = 2.dp, modifier = Modifier.height(20.dp).width(20.dp))
                            Text(if (en) "Inspecting TLS certificate..." else "Đang kiểm tra chứng chỉ TLS...", color = AppColors.Muted)
                        }
                    } else {
                        val ssl = state.sslInfo!!
                        Column(verticalArrangement = Arrangement.spacedBy(4.dp)) {
                            Row(modifier = Modifier.fillMaxWidth(), horizontalArrangement = Arrangement.SpaceBetween) {
                                Text("SSL / TLS Certificate", style = MaterialTheme.typography.titleSmall, color = AppColors.TextBright)
                                StatusPill(
                                    if (ssl.success) "${ssl.daysRemaining}d left" else "FAIL",
                                    when {
                                        !ssl.success -> AppColors.Bad
                                        ssl.daysRemaining < 14 -> AppColors.Amber
                                        else -> AppColors.Good
                                    }
                                )
                            }
                            if (ssl.success) {
                                Text("${ssl.tlsVersion} · ${ssl.cipher}", style = MaterialTheme.typography.labelSmall.copy(fontFamily = JetBrainsMonoFamily), color = AppColors.Accent)
                                Text("Issuer: ${ssl.issuer}", style = MaterialTheme.typography.bodySmall, color = AppColors.Muted)
                                Text("Valid: ${ssl.validFrom} → ${ssl.validTo}", style = MaterialTheme.typography.bodySmall, color = AppColors.Text)
                                if (ssl.subjectAltNames.isNotBlank()) {
                                    Text("SAN: ${ssl.subjectAltNames}", style = MaterialTheme.typography.labelSmall, color = AppColors.Dim)
                                }
                            } else {
                                Text(ssl.error, style = MaterialTheme.typography.bodySmall, color = AppColors.Bad)
                            }
                        }
                    }
                }
            }
        }

        if (state.wanResults.isNotEmpty()) {
            item {
                Row(
                    modifier = Modifier.fillMaxWidth(),
                    horizontalArrangement = Arrangement.SpaceBetween,
                    verticalAlignment = Alignment.CenterVertically
                ) {
                    SectionHeader(title = if (en) "Port Results (${state.wanResults.size})" else "Kết quả kiểm tra cổng (${state.wanResults.size})")
                    OutlinedButton(
                        onClick = onExportCsv,
                        modifier = Modifier.height(48.dp).testTag("wan_export_csv_button")
                    ) {
                        Icon(Icons.Outlined.TableChart, contentDescription = null)
                        Spacer(Modifier.width(6.dp))
                        Text("CSV")
                    }
                }
            }
            items(state.wanResults, key = { it.port }) { res ->
                val color = when (res.state) {
                    "OPEN" -> AppColors.Good
                    "TIMEOUT" -> AppColors.Amber
                    else -> AppColors.Dim
                }
                PanelCard(modifier = Modifier.fillMaxWidth()) {
                    Column(verticalArrangement = Arrangement.spacedBy(3.dp)) {
                        Row(
                            modifier = Modifier.fillMaxWidth(),
                            horizontalArrangement = Arrangement.SpaceBetween,
                            verticalAlignment = Alignment.CenterVertically
                        ) {
                            Text(
                                "${res.port} · ${res.serviceName}",
                                style = MaterialTheme.typography.titleSmall.copy(fontFamily = JetBrainsMonoFamily),
                                color = AppColors.TextBright
                            )
                            StatusPill(res.state, color)
                        }
                        Text(
                            if (res.isOpen) String.format("%.1f ms · %s", res.latencyMs, res.banner.ifBlank { "TCP Open" })
                            else res.statusReason,
                            style = MaterialTheme.typography.bodySmall,
                            color = AppColors.Muted
                        )
                    }
                }
            }
        }
        item { Spacer(Modifier.height(16.dp)) }
    }
}
