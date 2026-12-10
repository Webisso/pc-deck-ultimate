package com.webisso.webideck.ui

import android.os.SystemClock
import androidx.compose.foundation.Canvas
import androidx.compose.foundation.Image
import androidx.compose.foundation.background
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
import androidx.compose.foundation.shape.CircleShape
import androidx.compose.foundation.shape.RoundedCornerShape
import androidx.compose.material.icons.Icons
import androidx.compose.material.icons.rounded.AcUnit
import androidx.compose.material.icons.rounded.ArrowDownward
import androidx.compose.material.icons.rounded.ArrowUpward
import androidx.compose.material.icons.rounded.Bedtime
import androidx.compose.material.icons.rounded.Cloud
import androidx.compose.material.icons.rounded.DesktopWindows
import androidx.compose.material.icons.rounded.DeveloperBoard
import androidx.compose.material.icons.rounded.EditNote
import androidx.compose.material.icons.rounded.Extension
import androidx.compose.material.icons.rounded.Grain
import androidx.compose.material.icons.rounded.Lan
import androidx.compose.material.icons.rounded.LocationOff
import androidx.compose.material.icons.rounded.Memory
import androidx.compose.material.icons.rounded.MusicNote
import androidx.compose.material.icons.rounded.Pause
import androidx.compose.material.icons.rounded.PlayArrow
import androidx.compose.material.icons.rounded.SdStorage
import androidx.compose.material.icons.rounded.SkipNext
import androidx.compose.material.icons.rounded.SkipPrevious
import androidx.compose.material.icons.rounded.Storage
import androidx.compose.material.icons.rounded.Thunderstorm
import androidx.compose.material.icons.rounded.Umbrella
import androidx.compose.material.icons.rounded.ViewList
import androidx.compose.material.icons.rounded.VolumeOff
import androidx.compose.material.icons.rounded.VolumeUp
import androidx.compose.material.icons.rounded.WbCloudy
import androidx.compose.material.icons.rounded.WbSunny
import androidx.compose.material3.Icon
import androidx.compose.runtime.Composable
import androidx.compose.runtime.getValue
import androidx.compose.runtime.produceState
import androidx.compose.runtime.remember
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.draw.alpha
import androidx.compose.ui.draw.blur
import androidx.compose.ui.draw.clip
import androidx.compose.ui.geometry.Offset
import androidx.compose.ui.graphics.Brush
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.graphics.StrokeCap
import androidx.compose.ui.graphics.vector.ImageVector
import androidx.compose.ui.layout.ContentScale
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.text.style.TextAlign
import androidx.compose.ui.unit.Dp
import androidx.compose.ui.unit.dp
import androidx.compose.ui.unit.min
import com.webisso.webideck.data.ProcEntry
import com.webisso.webideck.data.Stats
import com.webisso.webideck.data.Weather
import com.webisso.webideck.data.Widget
import com.webisso.webideck.data.fmtBytes
import com.webisso.webideck.data.fmtSpeed
import com.webisso.webideck.data.fmtUptime
import com.webisso.webideck.net.DeckClient
import kotlinx.coroutines.delay
import java.text.SimpleDateFormat
import java.util.Calendar
import java.util.Date
import java.util.Locale
import kotlin.math.cos
import kotlin.math.roundToInt
import kotlin.math.sin

/** PC'den veri gerektirmeyen widget'lar bağlantı yokken de gösterilebilir. */
val Widget.needsPc: Boolean get() = type != "clock" && type != "note"

/** Düzen belgesindeki bir widget'ı türüne ve görünümüne göre çizer. Bilinmeyen tür yer tutucu olur. */
@Composable
fun WidgetView(w: Widget, modifier: Modifier) {
    when (w.type) {
        "clock" -> ClockWidget(w.style, modifier)
        "cpu", "gpu", "ram" -> MetricWidget(w.type, w.style, modifier)
        "net" -> NetWidget(w.style, modifier)
        "disk" -> DiskWidget(w.style, modifier)
        "weather" -> WeatherWidget(w.style, modifier)
        "media" -> MediaWidget(modifier)
        "volume" -> VolumeWidget(modifier)
        "procs" -> ProcsWidget(w.style, modifier)
        "sysinfo" -> SysInfoWidget(modifier)
        "note" -> NoteWidget(w.text, modifier)
        "display" -> DisplayWidget(w, modifier)
        else -> Placeholder(modifier)
    }
}

@Composable
private fun Placeholder(modifier: Modifier) {
    GlassCard(modifier, padding = 10.dp) {
        Column(Modifier.align(Alignment.Center), horizontalAlignment = Alignment.CenterHorizontally) {
            Icon(Icons.Rounded.Extension, null, Modifier.size(26.dp), C.Label3)
            T("Uygulamayı güncelleyin", 11, color = C.Label3)
        }
    }
}

/** Başlık satırı: renkli simge + ad + sağda isteğe bağlı metin. */
@Composable
private fun Header(icon: ImageVector, color: Color, title: String, trailing: String = "", small: Boolean = false) {
    Row(verticalAlignment = Alignment.CenterVertically) {
        IconBadge(icon, color, if (small) 22.dp else 26.dp)
        Spacer(Modifier.width(8.dp))
        T(title, if (small) 13 else 15, Modifier.weight(1f), FontWeight.SemiBold)
        if (trailing.isNotEmpty()) T(trailing, 12, color = C.Label2)
    }
}

// --------------------------------------------------------------- saat

@Composable
private fun ClockWidget(style: String, modifier: Modifier) {
    val now by produceState(System.currentTimeMillis()) {
        while (true) {
            value = System.currentTimeMillis()
            delay(1000 - value % 1000 + 5)
        }
    }
    val tr = remember { Locale("tr", "TR") }
    val hm = remember { SimpleDateFormat("HH:mm", Locale.US) }
    GlassCard(modifier, padding = 12.dp) {
        BoxWithConstraints(Modifier.fillMaxSize()) {
            val maxWidth = maxWidth; val maxHeight = maxHeight
            when (style) {
                "analog" -> AnalogClock(now, Modifier.align(Alignment.Center).size(min(maxWidth, maxHeight)))
                "big" -> {
                    val date = remember { SimpleDateFormat("d MMMM", tr) }
                    val day = remember { SimpleDateFormat("EEEE", tr) }
                    val showDate = maxHeight >= 84.dp
                    val size = minOf((maxHeight.value - if (showDate) 46 else 0) * 0.78f, maxWidth.value / 2.9f).coerceIn(18f, 110f)
                    Column(Modifier.align(Alignment.Center), horizontalAlignment = Alignment.CenterHorizontally) {
                        T(hm.format(Date(now)), size.toInt(), weight = FontWeight.Light)
                        if (showDate) {
                            T(day.format(Date(now)), 16, weight = FontWeight.SemiBold, color = C.Blue)
                            T(date.format(Date(now)), 14, color = C.Label2)
                        }
                    }
                }
                else -> {
                    val size = minOf(maxHeight.value * 0.7f, maxWidth.value / 2.9f).coerceIn(16f, 120f)
                    T(hm.format(Date(now)), size.toInt(), Modifier.align(Alignment.Center), FontWeight.Medium)
                }
            }
        }
    }
}

@Composable
private fun AnalogClock(now: Long, modifier: Modifier) {
    val cal = remember { Calendar.getInstance() }
    Canvas(modifier) {
        cal.timeInMillis = now
        val sec = cal.get(Calendar.SECOND)
        val minute = cal.get(Calendar.MINUTE) + sec / 60f
        val hour = cal.get(Calendar.HOUR) + minute / 60f
        val r = size.minDimension / 2
        val c = center
        fun at(angle: Float, len: Float): Offset {
            val a = Math.toRadians(angle - 90.0)
            return Offset(c.x + cos(a).toFloat() * len, c.y + sin(a).toFloat() * len)
        }
        drawCircle(Color(0x1FFFFFFF), r)
        for (i in 0 until 12) {
            val big = i % 3 == 0
            drawLine(
                if (big) Color.White else Color(0x80FFFFFF), at(i * 30f, r * (if (big) 0.8f else 0.86f)), at(i * 30f, r * 0.93f),
                r * (if (big) 0.035f else 0.02f), StrokeCap.Round,
            )
        }
        drawLine(Color.White, c, at(hour * 30f, r * 0.5f), r * 0.07f, StrokeCap.Round)
        drawLine(Color.White, c, at(minute * 6f, r * 0.74f), r * 0.045f, StrokeCap.Round)
        drawLine(C.Orange, at(sec * 6f + 180f, r * 0.12f), at(sec * 6f, r * 0.8f), r * 0.018f, StrokeCap.Round)
        drawCircle(C.Orange, r * 0.045f)
    }
}

// --------------------------------------------------------------- işlemci / ekran kartı / bellek

private class Metric(
    val title: String, val icon: ImageVector, val color: Color, val pct: Float,
    val history: List<Float>, val line1: String, val line2: String,
)

private fun metric(type: String, s: Stats?): Metric = when (type) {
    "gpu" -> {
        val g = s?.gpu
        if (g == null) Metric("Ekran Kartı", Icons.Rounded.DeveloperBoard, C.Green, 0f, emptyList(), "Veri yok", "")
        else {
            val mem = if (g.memTotal > 0) "${fmtBytes(g.memUsed)} / ${fmtBytes(g.memTotal)}" else fmtBytes(g.memUsed)
            val temp = g.temp?.let { " · ${it.roundToInt()}°C" } ?: ""
            Metric("Ekran Kartı", Icons.Rounded.DeveloperBoard, C.Green, g.usage, DeckClient.gpuHist, shortGpu(g.name), "$mem$temp")
        }
    }
    "ram" -> {
        val used = s?.ramUsed ?: 0
        val total = s?.ramTotal ?: 0
        Metric(
            "Bellek", Icons.Rounded.SdStorage, C.Purple, if (total > 0) used * 100f / total else 0f, DeckClient.ramHist,
            "${fmtBytes(used)} / ${fmtBytes(total)}", "${fmtBytes(total - used)} boş",
        )
    }
    else -> {
        val temp = s?.cpuTemp?.let { " · ${it.roundToInt()}°C" } ?: ""
        Metric(
            "İşlemci", Icons.Rounded.Memory, C.Blue, s?.cpu ?: 0f, DeckClient.cpuHist,
            shortCpu(s?.cpuName ?: ""), "${s?.threads ?: 0} iş parçacığı$temp",
        )
    }
}

@Composable
private fun MetricWidget(type: String, style: String, modifier: Modifier) {
    val m = metric(type, DeckClient.stats)
    when (style) {
        "ring" -> MetricRing(m, modifier)
        "graph" -> MetricGraph(m, modifier)
        "bar" -> MetricBar(m, modifier)
        else -> MetricCard(m, modifier)
    }
}

/** Başlık + büyük yüzde + halka + alt satırlar; arka planda geçmiş grafiği. */
@Composable
private fun MetricCard(m: Metric, modifier: Modifier) {
    GlassCard(modifier, padding = 0.dp) {
        // Metnin arkasında kaldığı için soluk çizilir.
        Sparkline(m.history, m.color, Modifier.align(Alignment.BottomCenter).fillMaxWidth().fillMaxHeight(0.42f).alpha(0.4f))
        BoxWithConstraints(Modifier.fillMaxSize().padding(14.dp)) {
            val maxWidth = maxWidth; val maxHeight = maxHeight
            val narrow = maxWidth < 170.dp
            val short = maxHeight < 112.dp
            Column(Modifier.fillMaxSize()) {
                Header(m.icon, m.color, m.title)
                Spacer(Modifier.weight(1f))
                Row(verticalAlignment = Alignment.CenterVertically) {
                    Column(Modifier.weight(1f)) {
                        Row(verticalAlignment = Alignment.Bottom) {
                            T("${m.pct.roundToInt()}", if (short) 28 else if (narrow) 36 else 42, weight = FontWeight.Light)
                            T("%", if (short) 14 else 18, Modifier.padding(bottom = if (short) 3.dp else 6.dp, start = 2.dp), FontWeight.Medium, C.Label2)
                        }
                        if (!short) {
                            T(m.line1, 12, color = C.Label2)
                            if (maxHeight >= 132.dp) T(m.line2, 12, color = C.Label3)
                        }
                    }
                    if (!narrow && !short) RingGauge(m.pct, m.color, Modifier.size(54.dp), 7.dp)
                }
            }
        }
    }
}

@Composable
private fun MetricRing(m: Metric, modifier: Modifier) {
    GlassCard(modifier, padding = 12.dp) {
        BoxWithConstraints(Modifier.fillMaxSize()) {
            val maxWidth = maxWidth; val maxHeight = maxHeight
            val label = maxHeight >= 96.dp
            val d = min(maxWidth, maxHeight - if (label) 24.dp else 0.dp).coerceAtLeast(24.dp)
            Column(Modifier.align(Alignment.Center), horizontalAlignment = Alignment.CenterHorizontally) {
                RingGauge(m.pct, m.color, Modifier.size(d), d * 0.1f) {
                    Row(verticalAlignment = Alignment.Bottom) {
                        T("${m.pct.roundToInt()}", (d.value * 0.3f).toInt().coerceAtLeast(11), weight = FontWeight.Light)
                        if (d >= 64.dp) T("%", (d.value * 0.14f).toInt().coerceAtLeast(9), Modifier.padding(bottom = d * 0.04f), color = C.Label2)
                    }
                }
                if (label) {
                    Spacer(Modifier.height(6.dp))
                    T(m.title, 13, weight = FontWeight.SemiBold, color = C.Label2)
                }
            }
        }
    }
}

@Composable
private fun MetricGraph(m: Metric, modifier: Modifier) {
    GlassCard(modifier, padding = 0.dp) {
        Sparkline(m.history, m.color, Modifier.align(Alignment.BottomCenter).fillMaxWidth().fillMaxHeight(0.72f))
        Column(Modifier.fillMaxSize().padding(14.dp)) {
            Row(verticalAlignment = Alignment.CenterVertically) {
                IconBadge(m.icon, m.color, 26.dp)
                Spacer(Modifier.width(8.dp))
                T(m.title, 15, Modifier.weight(1f), FontWeight.SemiBold)
                T("${m.pct.roundToInt()}%", 20, weight = FontWeight.Medium)
            }
        }
    }
}

@Composable
private fun MetricBar(m: Metric, modifier: Modifier) {
    GlassCard(modifier, padding = 14.dp) {
        BoxWithConstraints(Modifier.fillMaxSize()) {
            val maxWidth = maxWidth; val maxHeight = maxHeight
            Column(Modifier.fillMaxWidth().align(Alignment.Center)) {
                Row(verticalAlignment = Alignment.CenterVertically) {
                    if (maxWidth >= 150.dp) {
                        IconBadge(m.icon, m.color, 24.dp)
                        Spacer(Modifier.width(8.dp))
                    }
                    T(m.title, 14, Modifier.weight(1f), FontWeight.SemiBold)
                    T("${m.pct.roundToInt()}%", 18, weight = FontWeight.Medium)
                }
                Spacer(Modifier.height(8.dp))
                ProgressBar(m.pct / 100f, m.color, Modifier.fillMaxWidth(), 10.dp)
                if (maxHeight >= 96.dp) {
                    Spacer(Modifier.height(8.dp))
                    T(m.line1, 12, color = C.Label2)
                }
                if (maxHeight >= 120.dp && m.line2.isNotEmpty()) T(m.line2, 12, color = C.Label3)
            }
        }
    }
}

private fun shortCpu(name: String) = name
    .replace("(R)", "").replace("(TM)", "").replace("Intel Core", "Core").replace(Regex("\\s+CPU.*"), "")
    .replace(Regex("\\s+\\d+-Core Processor"), "").replace(Regex("\\s+"), " ").trim()

private fun shortGpu(name: String) = name.replace("NVIDIA GeForce ", "").replace("AMD Radeon ", "Radeon ").replace("(R)", "").replace("(TM)", "").trim()

// --------------------------------------------------------------- ağ

@Composable
private fun NetWidget(style: String, modifier: Modifier) {
    val s = DeckClient.stats
    val graph = style == "graph"
    GlassCard(modifier, padding = 0.dp) {
        Box(Modifier.align(Alignment.BottomCenter).fillMaxWidth().fillMaxHeight(if (graph) 0.72f else 0.45f).alpha(if (graph) 1f else 0.4f)) {
            Sparkline(DeckClient.downHist, C.Teal, Modifier.fillMaxSize(), max = 0f)
            Sparkline(DeckClient.upHist, C.Orange, Modifier.fillMaxSize(), max = 0f, fill = false)
        }
        BoxWithConstraints(Modifier.fillMaxSize().padding(14.dp)) {
            val maxWidth = maxWidth; val maxHeight = maxHeight
            val wide = maxWidth >= 250.dp
            Column(Modifier.fillMaxSize()) {
                if (graph) {
                    Row(verticalAlignment = Alignment.CenterVertically) {
                        IconBadge(Icons.Rounded.Lan, C.Teal, 26.dp)
                        Spacer(Modifier.width(8.dp))
                        if (wide) T("Ağ", 15, Modifier.weight(1f), FontWeight.SemiBold) else Spacer(Modifier.weight(1f))
                        Icon(Icons.Rounded.ArrowDownward, null, Modifier.size(13.dp), C.Teal)
                        T(fmtSpeed(s?.netDown ?: 0.0), 13, Modifier.padding(start = 2.dp, end = 8.dp), FontWeight.Medium)
                        Icon(Icons.Rounded.ArrowUpward, null, Modifier.size(13.dp), C.Orange)
                        T(fmtSpeed(s?.netUp ?: 0.0), 13, Modifier.padding(start = 2.dp), FontWeight.Medium)
                    }
                } else {
                    Header(
                        Icons.Rounded.Lan, C.Teal, "Ağ",
                        if (wide && s != null) listOf(s.netName, s.ip).filter { it.isNotBlank() }.joinToString(" · ") else "",
                    )
                    Spacer(Modifier.weight(1f))
                    val size = if (maxHeight < 104.dp || !wide) 18 else 24
                    Row {
                        Speed(Icons.Rounded.ArrowDownward, "İndirme", s?.netDown ?: 0.0, C.Teal, size, Modifier.weight(1f))
                        Speed(Icons.Rounded.ArrowUpward, "Yükleme", s?.netUp ?: 0.0, C.Orange, size, Modifier.weight(1f))
                    }
                    Spacer(Modifier.weight(0.6f))
                }
            }
        }
    }
}

@Composable
private fun Speed(icon: ImageVector, label: String, bps: Double, color: Color, size: Int, modifier: Modifier) {
    Column(modifier) {
        Row(verticalAlignment = Alignment.CenterVertically) {
            Icon(icon, null, Modifier.size(14.dp), color)
            Spacer(Modifier.width(4.dp))
            T(label, 12, color = C.Label2)
        }
        T(fmtSpeed(bps), size, weight = FontWeight.Medium)
    }
}

// --------------------------------------------------------------- depolama

@Composable
private fun DiskWidget(style: String, modifier: Modifier) {
    val s = DeckClient.stats
    val disks = s?.disks ?: emptyList()
    GlassCard(modifier, padding = 14.dp) {
        BoxWithConstraints(Modifier.fillMaxSize()) {
            val maxWidth = maxWidth; val maxHeight = maxHeight
            val wide = maxWidth >= 250.dp
            Column(Modifier.fillMaxSize()) {
                Header(
                    Icons.Rounded.Storage, C.Orange, "Depolama",
                    if (wide && s != null) "↓ ${fmtSpeed(s.diskRead)}  ↑ ${fmtSpeed(s.diskWrite)}" else "",
                )
                Spacer(Modifier.height(10.dp))
                val room = maxHeight - 36.dp
                if (style == "ring") {
                    // Sığdığı kadar sürücü, her biri bir halka.
                    val d = min(room - 20.dp, 92.dp).coerceAtLeast(28.dp)
                    val n = ((maxWidth + 10.dp) / (d + 10.dp)).toInt().coerceAtLeast(1)
                    Row(Modifier.fillMaxWidth().weight(1f), Arrangement.SpaceEvenly, Alignment.CenterVertically) {
                        disks.take(n).forEach { disk ->
                            val used = if (disk.total > 0) 1f - disk.free.toFloat() / disk.total else 0f
                            Column(horizontalAlignment = Alignment.CenterHorizontally) {
                                RingGauge(used * 100f, if (used > 0.9f) C.Red else C.Orange, Modifier.size(d), d * 0.1f) {
                                    T("${(used * 100).roundToInt()}%", (d.value * 0.22f).toInt().coerceAtLeast(9), weight = FontWeight.Medium)
                                }
                                Spacer(Modifier.height(4.dp))
                                T(disk.name, 12, color = C.Label2)
                            }
                        }
                    }
                } else {
                    // Kaydırma yok (slayt kaydırmasıyla çakışmasın): sığdığı kadar sürücü gösterilir.
                    val n = ((room + 10.dp) / 44.dp).toInt().coerceAtLeast(1)
                    Column(verticalArrangement = Arrangement.spacedBy(10.dp)) {
                        disks.take(n).forEach { disk ->
                            val used = if (disk.total > 0) 1f - disk.free.toFloat() / disk.total else 0f
                            Column {
                                Row {
                                    T(if (disk.label.isBlank() || !wide) disk.name else "${disk.name} ${disk.label}", 13, Modifier.weight(1f), FontWeight.Medium)
                                    T(if (wide) "${fmtBytes(disk.free)} boş / ${fmtBytes(disk.total)}" else "${fmtBytes(disk.free)} boş", 12, color = C.Label2)
                                }
                                Spacer(Modifier.height(5.dp))
                                ProgressBar(used, if (used > 0.9f) C.Red else C.Orange, Modifier.fillMaxWidth())
                            }
                        }
                    }
                }
            }
        }
    }
}

// --------------------------------------------------------------- hava durumu

/** WMO hava kodunun simgesi. */
fun weatherIcon(code: Int, night: Boolean): ImageVector = when (code) {
    0, 1 -> if (night) Icons.Rounded.Bedtime else Icons.Rounded.WbSunny
    2 -> if (night) Icons.Rounded.Cloud else Icons.Rounded.WbCloudy
    3, 45, 48 -> Icons.Rounded.Cloud
    51, 53, 55, 56, 57 -> Icons.Rounded.Grain
    61, 63, 65, 66, 67, 80, 81, 82 -> Icons.Rounded.Umbrella
    71, 73, 75, 77, 85, 86 -> Icons.Rounded.AcUnit
    95, 96, 99 -> Icons.Rounded.Thunderstorm
    else -> Icons.Rounded.Cloud
}

private fun weatherTint(code: Int, night: Boolean): Color = when (code) {
    0, 1 -> if (night) C.Indigo else C.Yellow
    61, 63, 65, 66, 67, 80, 81, 82, 51, 53, 55, 56, 57 -> C.Teal
    71, 73, 75, 77, 85, 86 -> Color.White
    95, 96, 99 -> C.Purple
    else -> C.Label2
}

/** WMO hava kodunun Türkçe karşılığı (PC'deki WeatherService.Describe ile aynı). */
fun weatherText(code: Int): String = when (code) {
    0 -> "Açık"
    1 -> "Az bulutlu"
    2 -> "Parçalı bulutlu"
    3 -> "Kapalı"
    45, 48 -> "Sisli"
    51, 53, 55 -> "Çisenti"
    56, 57 -> "Dondurucu çisenti"
    61 -> "Hafif yağmur"
    63 -> "Yağmur"
    65 -> "Kuvvetli yağmur"
    66, 67 -> "Dondurucu yağmur"
    71 -> "Hafif kar"
    73 -> "Kar"
    75 -> "Yoğun kar"
    77 -> "Kar taneleri"
    80, 81 -> "Sağanak"
    82 -> "Şiddetli sağanak"
    85, 86 -> "Kar sağanağı"
    95 -> "Gök gürültülü fırtına"
    96, 99 -> "Dolu ve fırtına"
    else -> "—"
}

@Composable
private fun WeatherWidget(style: String, modifier: Modifier) {
    val w = DeckClient.weather
    GlassCard(modifier, padding = 14.dp) {
        if (w == null || !w.ok) {
            Column(Modifier.align(Alignment.Center), horizontalAlignment = Alignment.CenterHorizontally) {
                Icon(Icons.Rounded.LocationOff, null, Modifier.size(28.dp), C.Label3)
                Spacer(Modifier.height(6.dp))
                if (w != null && w.place.isNotBlank()) T(w.place, 13, weight = FontWeight.SemiBold)
                T(
                    w?.err?.ifBlank { null } ?: if (w?.place.isNullOrBlank()) "Konumu PC'den seçin" else "Hava durumu bekleniyor…",
                    12, color = C.Label2, maxLines = 2, align = TextAlign.Center,
                )
            }
            return@GlassCard
        }
        BoxWithConstraints(Modifier.fillMaxSize()) {
            val maxWidth = maxWidth; val maxHeight = maxHeight
            val height = maxHeight
            val width = maxWidth
            when {
                style == "hourly" && height >= 136.dp && w.hourly.isNotEmpty() -> Column(Modifier.fillMaxSize()) {
                    WeatherNow(w, compact = true)
                    Spacer(Modifier.weight(1f))
                    val n = (width / 46.dp).toInt().coerceIn(1, w.hourly.size)
                    Row(Modifier.fillMaxWidth(), Arrangement.SpaceBetween) {
                        w.hourly.take(n).forEachIndexed { i, h ->
                            Column(horizontalAlignment = Alignment.CenterHorizontally) {
                                T(if (i == 0) "Şimdi" else h.h.take(2), 11, color = C.Label2)
                                Spacer(Modifier.height(4.dp))
                                Icon(weatherIcon(h.code, h.night), null, Modifier.size(20.dp), weatherTint(h.code, h.night))
                                Spacer(Modifier.height(4.dp))
                                T("${h.temp}°", 14, weight = FontWeight.Medium)
                            }
                        }
                    }
                }
                style == "daily" && height >= 136.dp && w.daily.isNotEmpty() -> Column(Modifier.fillMaxSize()) {
                    WeatherNow(w, compact = true)
                    Spacer(Modifier.height(8.dp))
                    val n = ((height - 56.dp) / 25.dp).toInt().coerceIn(1, w.daily.size)
                    Column(Modifier.weight(1f), Arrangement.SpaceEvenly) {
                        w.daily.take(n).forEach { d ->
                            Row(verticalAlignment = Alignment.CenterVertically) {
                                T(d.d, 13, Modifier.width(52.dp), FontWeight.Medium)
                                Icon(weatherIcon(d.code, false), null, Modifier.size(18.dp), weatherTint(d.code, false))
                                if (width >= 220.dp) T(if (d.pop >= 20) "%${d.pop}" else "", 11, Modifier.padding(start = 6.dp).width(34.dp), color = C.Teal)
                                Spacer(Modifier.weight(1f))
                                T("${d.lo}°", 13, color = C.Label2)
                                T("${d.hi}°", 13, Modifier.width(36.dp), FontWeight.Medium, align = TextAlign.End)
                            }
                        }
                    }
                }
                else -> Column(Modifier.fillMaxSize()) {
                    WeatherNow(w, compact = height < 150.dp, big = height >= 150.dp)
                    if (height >= 118.dp) {
                        Spacer(Modifier.weight(1f))
                        T("En yüksek ${w.hi}° · En düşük ${w.lo}°", 12, color = C.Label2)
                        if (height >= 170.dp || width >= 260.dp)
                            T("Hissedilen ${w.feels}° · Nem %${w.hum} · Rüzgâr ${w.wind} km/sa", 12, color = C.Label3)
                    }
                }
            }
        }
    }
}

@Composable
private fun WeatherNow(w: Weather, compact: Boolean, big: Boolean = false) {
    val night = !w.day
    if (big) {
        Column {
            T(w.place, 13, weight = FontWeight.SemiBold, color = C.Label2)
            Spacer(Modifier.height(6.dp))
            Row(verticalAlignment = Alignment.CenterVertically) {
                Icon(weatherIcon(w.code, night), null, Modifier.size(46.dp), weatherTint(w.code, night))
                Spacer(Modifier.width(10.dp))
                T("${w.temp}°", 46, weight = FontWeight.Light)
            }
            T(weatherText(w.code), 14, weight = FontWeight.Medium)
        }
    } else {
        Row(verticalAlignment = Alignment.CenterVertically) {
            Icon(weatherIcon(w.code, night), null, Modifier.size(if (compact) 30.dp else 38.dp), weatherTint(w.code, night))
            Spacer(Modifier.width(8.dp))
            T("${w.temp}°", if (compact) 28 else 34, weight = FontWeight.Light)
            Spacer(Modifier.width(10.dp))
            Column(Modifier.weight(1f)) {
                T(weatherText(w.code), 13, weight = FontWeight.Medium)
                T(w.place, 12, color = C.Label2)
            }
        }
    }
}

// --------------------------------------------------------------- şu an çalan

@Composable
private fun MediaWidget(modifier: Modifier) {
    val m = DeckClient.media
    val art = DeckClient.art.takeIf { m?.has == true }
    Box(modifier.clip(CardShape).background(Color(0xFF1C1C1E))) {
        if (art != null) Image(art, null, Modifier.matchParentSize().blur(40.dp).alpha(0.6f), contentScale = ContentScale.Crop)
        Box(Modifier.matchParentSize().background(Brush.verticalGradient(listOf(Color(0x40000000), Color(0xB3000000)))))
        BoxWithConstraints(Modifier.fillMaxSize().padding(12.dp)) {
            val maxWidth = maxWidth; val maxHeight = maxHeight
            val tall = maxHeight >= 150.dp
            val artSize = (if (tall) maxHeight - 64.dp else maxHeight).coerceIn(36.dp, 120.dp)
            val showArt = maxWidth >= (if (tall) 150.dp else 270.dp)
            val info: @Composable (Modifier) -> Unit = { mod ->
                Column(mod) {
                    if (m?.has == true) {
                        T(m.title.ifBlank { "Bilinmeyen parça" }, 15, weight = FontWeight.SemiBold, maxLines = if (tall) 2 else 1)
                        T(m.artist.ifBlank { m.app }, 13, color = C.Label2)
                    } else {
                        T("Çalan bir şey yok", 15, weight = FontWeight.SemiBold)
                        T("PC'de bir medya başlatın", 13, color = C.Label2)
                    }
                }
            }
            val artwork: @Composable () -> Unit = {
                val shape = RoundedCornerShape(artSize * 0.16f)
                if (art != null) Image(art, null, Modifier.size(artSize).clip(shape), contentScale = ContentScale.Crop)
                else Box(Modifier.size(artSize).clip(shape).background(C.Fill), Alignment.Center) {
                    Icon(Icons.Rounded.MusicNote, null, Modifier.size(artSize * 0.45f), C.Label3)
                }
            }
            val buttons: @Composable (Dp) -> Unit = { size ->
                MediaKey(Icons.Rounded.SkipPrevious, size * 0.78f) { sendMedia("prev") }
                MediaKey(if (m?.playing == true) Icons.Rounded.Pause else Icons.Rounded.PlayArrow, size) { sendMedia("toggle") }
                MediaKey(Icons.Rounded.SkipNext, size * 0.78f) { sendMedia("next") }
            }
            if (tall) {
                Column(Modifier.fillMaxSize()) {
                    Row(Modifier.weight(1f), verticalAlignment = Alignment.CenterVertically) {
                        if (showArt) { artwork(); Spacer(Modifier.width(12.dp)) }
                        info(Modifier.weight(1f))
                    }
                    Row(Modifier.fillMaxWidth(), Arrangement.SpaceEvenly, Alignment.CenterVertically) { buttons(40.dp) }
                }
            } else {
                Row(Modifier.fillMaxSize(), verticalAlignment = Alignment.CenterVertically) {
                    if (showArt) { artwork(); Spacer(Modifier.width(12.dp)) }
                    info(Modifier.weight(1f))
                    buttons(min(maxHeight, 38.dp))
                }
            }
        }
    }
}

@Composable
private fun MediaKey(icon: ImageVector, size: Dp, onClick: () -> Unit) {
    Box(Modifier.size(size + 6.dp).clip(CircleShape).bounceClick(onClick = onClick), Alignment.Center) {
        Icon(icon, null, Modifier.size(size), Color.White)
    }
}

// --------------------------------------------------------------- ses düzeyi

@Composable
private fun VolumeWidget(modifier: Modifier) {
    val out = DeckClient.audio?.out
    GlassCard(modifier, padding = 12.dp) {
        BoxWithConstraints(Modifier.fillMaxSize()) {
            val maxWidth = maxWidth; val maxHeight = maxHeight
            val h = min(maxHeight, 44.dp).coerceAtLeast(22.dp)
            Column(Modifier.fillMaxWidth().align(Alignment.Center)) {
                if (maxHeight >= 82.dp) {
                    Row(verticalAlignment = Alignment.CenterVertically) {
                        T(out?.current?.name ?: "Ses düzeyi", 13, Modifier.weight(1f), FontWeight.SemiBold, C.Label2)
                        T("${((out?.vol ?: 0f) * 100).roundToInt()}%", 13, color = C.Label2)
                    }
                    Spacer(Modifier.height(8.dp))
                }
                Row(verticalAlignment = Alignment.CenterVertically) {
                    val mute = out?.mute == true
                    SyncedSlider(
                        out?.vol ?: 0f, { sendVol("master", "", it) }, Modifier.weight(1f), height = h,
                        icon = if (mute) Icons.Rounded.VolumeOff else Icons.Rounded.VolumeUp, dimmed = mute,
                    )
                    Spacer(Modifier.width(10.dp))
                    MuteButton(mute, Icons.Rounded.VolumeUp, Icons.Rounded.VolumeOff, h) { sendMute("master", "", !mute) }
                }
            }
        }
    }
}

// --------------------------------------------------------------- işlemler

@Composable
private fun ProcsWidget(style: String, modifier: Modifier) {
    val p = DeckClient.procs
    val byRam = style == "ram"
    val sorted = remember(p, byRam) {
        val list = p?.list ?: emptyList()
        if (byRam) list.sortedByDescending { it.ram } else list.sortedByDescending { it.cpu }
    }
    GlassCard(modifier, padding = 14.dp) {
        BoxWithConstraints(Modifier.fillMaxSize()) {
            val maxWidth = maxWidth; val maxHeight = maxHeight
            val both = maxWidth >= 250.dp
            val n = ((maxHeight - 34.dp) / 29.dp).toInt().coerceAtLeast(1)
            Column(Modifier.fillMaxSize()) {
                Header(Icons.Rounded.ViewList, C.Purple, "İşlemler", if (byRam) "Bellek" else "İşlemci")
                Spacer(Modifier.height(8.dp))
                if (sorted.isEmpty()) T("Veri bekleniyor…", 12, color = C.Label3)
                Column(verticalArrangement = Arrangement.spacedBy(7.dp)) {
                    sorted.take(n).forEach { e -> ProcLine(e, byRam, both) }
                }
            }
        }
    }
}

@Composable
private fun ProcLine(e: ProcEntry, byRam: Boolean, both: Boolean) {
    Row(Modifier.height(22.dp), verticalAlignment = Alignment.CenterVertically) {
        if (e.icon.isBlank()) IconBadge(Icons.Rounded.DesktopWindows, C.Gray, 20.dp) else PcIcon(e.icon, Modifier.size(20.dp), Icons.Rounded.DesktopWindows)
        Spacer(Modifier.width(8.dp))
        T(e.name, 13, Modifier.weight(1f), FontWeight.Medium)
        val cpu = "%${fmtPct(e.cpu)}"
        val ram = fmtBytes(e.ram)
        if (both) T(if (byRam) cpu else ram, 12, Modifier.width(64.dp), color = C.Label2, align = TextAlign.End)
        T(if (byRam) ram else cpu, 12, Modifier.width(if (byRam) 64.dp else 46.dp), FontWeight.SemiBold, align = TextAlign.End)
    }
}

fun fmtPct(v: Float): String = if (v >= 10f) v.roundToInt().toString() else String.format(Locale.US, "%.1f", v)

// --------------------------------------------------------------- sistem bilgisi / not

@Composable
private fun SysInfoWidget(modifier: Modifier) {
    val s = DeckClient.stats
    GlassCard(modifier, padding = 14.dp) {
        BoxWithConstraints(Modifier.fillMaxSize()) {
            val maxWidth = maxWidth; val maxHeight = maxHeight
            Row(Modifier.align(Alignment.CenterStart), verticalAlignment = Alignment.CenterVertically) {
                if (maxWidth >= 170.dp) {
                    IconBadge(Icons.Rounded.DesktopWindows, C.Gray, 34.dp)
                    Spacer(Modifier.width(10.dp))
                }
                Column {
                    T(s?.host?.ifBlank { null } ?: DeckClient.pcName.ifBlank { "PC" }, 16, weight = FontWeight.SemiBold)
                    T("Açık: ${fmtUptime(s?.uptime ?: 0)}", 12, color = C.Label2)
                    if (maxHeight >= 64.dp && !s?.ip.isNullOrBlank()) {
                        T(listOf(s!!.ip, s.netName).filter { it.isNotBlank() }.joinToString(" · "), 12, color = C.Label3)
                    }
                }
            }
        }
    }
}

@Composable
private fun NoteWidget(text: String, modifier: Modifier) {
    GlassCard(modifier, padding = 14.dp) {
        BoxWithConstraints(Modifier.fillMaxSize()) {
            val maxWidth = maxWidth; val maxHeight = maxHeight
            if (text.isBlank()) {
                Icon(Icons.Rounded.EditNote, null, Modifier.align(Alignment.Center).size(28.dp), C.Label3)
            } else {
                val size = if (maxHeight < 70.dp) 14 else if (text.length <= 24 && maxWidth >= 160.dp) 22 else 16
                val lines = ((maxHeight.value) / (size * 1.25f)).toInt().coerceAtLeast(1)
                T(text, size, Modifier.align(Alignment.Center), FontWeight.Medium, maxLines = lines, align = TextAlign.Center)
            }
        }
    }
}
