package com.pcdeck.app.ui

import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.BoxWithConstraints
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.Spacer
import androidx.compose.foundation.layout.fillMaxHeight
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.height
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.size
import androidx.compose.foundation.layout.width
import androidx.compose.foundation.rememberScrollState
import androidx.compose.foundation.verticalScroll
import androidx.compose.material.icons.Icons
import androidx.compose.material.icons.rounded.ArrowDownward
import androidx.compose.material.icons.rounded.ArrowUpward
import androidx.compose.material.icons.rounded.DeveloperBoard
import androidx.compose.material.icons.rounded.Lan
import androidx.compose.material.icons.rounded.Memory
import androidx.compose.material.icons.rounded.SdStorage
import androidx.compose.material.icons.rounded.Storage
import androidx.compose.material3.Icon
import androidx.compose.runtime.Composable
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.draw.alpha
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.graphics.vector.ImageVector
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.unit.dp
import com.pcdeck.app.data.Stats
import com.pcdeck.app.data.fmtBytes
import com.pcdeck.app.data.fmtSpeed
import com.pcdeck.app.data.fmtUptime
import com.pcdeck.app.net.DeckClient
import kotlin.math.roundToInt

@Composable
fun StatsScreen(onConnection: () -> Unit) {
    val s = DeckClient.stats
    if (s == null || !DeckClient.connected) { NotConnected(onConnection); return }

    BoxWithConstraints(Modifier.fillMaxSize()) {
        val wide = maxWidth > maxHeight
        val gap = 12.dp
        if (wide) {
            Column(Modifier.fillMaxSize(), verticalArrangement = Arrangement.spacedBy(gap)) {
                Row(Modifier.weight(1f), horizontalArrangement = Arrangement.spacedBy(gap)) {
                    CpuCard(s, Modifier.weight(1f).fillMaxHeight())
                    GpuCard(s, Modifier.weight(1f).fillMaxHeight())
                    RamCard(s, Modifier.weight(1f).fillMaxHeight())
                }
                Row(Modifier.weight(1f), horizontalArrangement = Arrangement.spacedBy(gap)) {
                    NetCard(s, Modifier.weight(1f).fillMaxHeight())
                    DiskCard(s, Modifier.weight(1f).fillMaxHeight(), scroll = true)
                }
            }
        } else {
            Column(Modifier.fillMaxSize().verticalScroll(rememberScrollState()), verticalArrangement = Arrangement.spacedBy(gap)) {
                Row(Modifier.padding(start = 6.dp, top = 6.dp, end = 6.dp), verticalAlignment = Alignment.Bottom) {
                    T("Sistem", 32, Modifier.weight(1f), FontWeight.Bold)
                    T("${s.host} · ${fmtUptime(s.uptime)}", 13, color = C.Label2)
                }
                CpuCard(s, Modifier.fillMaxWidth().height(168.dp))
                Row(horizontalArrangement = Arrangement.spacedBy(gap)) {
                    GpuCard(s, Modifier.weight(1f).height(176.dp))
                    RamCard(s, Modifier.weight(1f).height(176.dp))
                }
                NetCard(s, Modifier.fillMaxWidth().height(168.dp))
                DiskCard(s, Modifier.fillMaxWidth(), scroll = false)
            }
        }
    }
}

/** Başlık + büyük yüzde + halka + alt satırlar; arka planda geçmiş grafiği. */
@Composable
private fun MetricCard(
    title: String,
    icon: ImageVector,
    color: Color,
    pct: Float,
    history: List<Float>,
    line1: String,
    line2: String,
    modifier: Modifier = Modifier,
) {
    GlassCard(modifier, padding = 0.dp) {
        // Metnin arkasında kaldığı için soluk çizilir.
        Sparkline(history, color, Modifier.align(Alignment.BottomCenter).fillMaxWidth().fillMaxHeight(0.42f).alpha(0.4f))
        BoxWithConstraints(Modifier.fillMaxSize().padding(14.dp)) {
            val narrow = maxWidth < 170.dp
            Column(Modifier.fillMaxSize()) {
                Row(verticalAlignment = Alignment.CenterVertically) {
                    IconBadge(icon, color, 26.dp)
                    Spacer(Modifier.width(8.dp))
                    T(title, 15, Modifier.weight(1f), FontWeight.SemiBold)
                }
                Spacer(Modifier.weight(1f))
                Row(verticalAlignment = Alignment.CenterVertically) {
                    Column(Modifier.weight(1f)) {
                        Row(verticalAlignment = Alignment.Bottom) {
                            T("${pct.roundToInt()}", if (narrow) 36 else 42, weight = FontWeight.Light)
                            T("%", 18, Modifier.padding(bottom = 6.dp, start = 2.dp), FontWeight.Medium, C.Label2)
                        }
                        T(line1, 12, color = C.Label2)
                        T(line2, 12, color = C.Label3)
                    }
                    if (!narrow) RingGauge(pct, color, Modifier.size(54.dp), 7.dp)
                }
            }
        }
    }
}

@Composable
private fun CpuCard(s: Stats, modifier: Modifier) {
    val temp = s.cpuTemp?.let { " · ${it.roundToInt()}°C" } ?: ""
    MetricCard(
        "İşlemci", Icons.Rounded.Memory, C.Blue, s.cpu, DeckClient.cpuHist,
        shortCpu(s.cpuName), "${s.threads} iş parçacığı$temp", modifier,
    )
}

@Composable
private fun GpuCard(s: Stats, modifier: Modifier) {
    val g = s.gpu
    if (g == null) {
        MetricCard("Ekran Kartı", Icons.Rounded.DeveloperBoard, C.Green, 0f, emptyList(), "Veri yok", "", modifier)
        return
    }
    val mem = if (g.memTotal > 0) "${fmtBytes(g.memUsed)} / ${fmtBytes(g.memTotal)}" else fmtBytes(g.memUsed)
    val temp = g.temp?.let { " · ${it.roundToInt()}°C" } ?: ""
    MetricCard("Ekran Kartı", Icons.Rounded.DeveloperBoard, C.Green, g.usage, DeckClient.gpuHist, shortGpu(g.name), "$mem$temp", modifier)
}

@Composable
private fun RamCard(s: Stats, modifier: Modifier) {
    val pct = if (s.ramTotal > 0) s.ramUsed * 100f / s.ramTotal else 0f
    MetricCard(
        "Bellek", Icons.Rounded.SdStorage, C.Purple, pct, DeckClient.ramHist,
        "${fmtBytes(s.ramUsed)} / ${fmtBytes(s.ramTotal)}", "${fmtBytes(s.ramTotal - s.ramUsed)} boş", modifier,
    )
}

@Composable
private fun NetCard(s: Stats, modifier: Modifier) {
    GlassCard(modifier, padding = 0.dp) {
        Box(Modifier.align(Alignment.BottomCenter).fillMaxWidth().fillMaxHeight(0.45f).alpha(0.4f)) {
            Sparkline(DeckClient.downHist, C.Teal, Modifier.fillMaxSize(), max = 0f)
            Sparkline(DeckClient.upHist, C.Orange, Modifier.fillMaxSize(), max = 0f, fill = false)
        }
        Column(Modifier.fillMaxSize().padding(14.dp)) {
            Row(verticalAlignment = Alignment.CenterVertically) {
                IconBadge(Icons.Rounded.Lan, C.Teal, 26.dp)
                Spacer(Modifier.width(8.dp))
                T("Ağ", 15, Modifier.weight(1f), FontWeight.SemiBold)
                T(listOf(s.netName, s.ip).filter { it.isNotBlank() }.joinToString(" · "), 12, color = C.Label2)
            }
            Spacer(Modifier.weight(1f))
            Row {
                Speed(Icons.Rounded.ArrowDownward, "İndirme", s.netDown, C.Teal, Modifier.weight(1f))
                Speed(Icons.Rounded.ArrowUpward, "Yükleme", s.netUp, C.Orange, Modifier.weight(1f))
            }
            Spacer(Modifier.weight(0.6f))
        }
    }
}

@Composable
private fun Speed(icon: ImageVector, label: String, bps: Double, color: Color, modifier: Modifier) {
    Column(modifier) {
        Row(verticalAlignment = Alignment.CenterVertically) {
            Icon(icon, null, Modifier.size(14.dp), color)
            Spacer(Modifier.width(4.dp))
            T(label, 12, color = C.Label2)
        }
        T(fmtSpeed(bps), 24, weight = FontWeight.Medium)
    }
}

@Composable
private fun DiskCard(s: Stats, modifier: Modifier, scroll: Boolean) {
    GlassCard(modifier, padding = 14.dp) {
        Column(if (scroll) Modifier.fillMaxSize() else Modifier.fillMaxWidth()) {
            Row(verticalAlignment = Alignment.CenterVertically) {
                IconBadge(Icons.Rounded.Storage, C.Orange, 26.dp)
                Spacer(Modifier.width(8.dp))
                T("Depolama", 15, Modifier.weight(1f), FontWeight.SemiBold)
                T("↓ ${fmtSpeed(s.diskRead)}  ↑ ${fmtSpeed(s.diskWrite)}", 12, color = C.Label2)
            }
            Spacer(Modifier.height(10.dp))
            Column(
                if (scroll) Modifier.weight(1f).verticalScroll(rememberScrollState()) else Modifier,
                verticalArrangement = Arrangement.spacedBy(10.dp),
            ) {
                s.disks.forEach { d ->
                    val used = if (d.total > 0) 1f - d.free.toFloat() / d.total else 0f
                    Column {
                        Row {
                            T(if (d.label.isBlank()) d.name else "${d.name} ${d.label}", 13, Modifier.weight(1f), FontWeight.Medium)
                            T("${fmtBytes(d.free)} boş / ${fmtBytes(d.total)}", 12, color = C.Label2)
                        }
                        Spacer(Modifier.height(5.dp))
                        ProgressBar(used, if (used > 0.9f) C.Red else C.Orange, Modifier.fillMaxWidth())
                    }
                }
            }
        }
    }
}

private fun shortCpu(name: String) = name
    .replace("(R)", "").replace("(TM)", "").replace("Intel Core", "Core").replace(Regex("\\s+CPU.*"), "")
    .replace(Regex("\\s+\\d+-Core Processor"), "").replace(Regex("\\s+"), " ").trim()

private fun shortGpu(name: String) = name.replace("NVIDIA GeForce ", "").replace("AMD Radeon ", "Radeon ").replace("(R)", "").replace("(TM)", "").trim()
