package com.webisso.webideck.ui

import androidx.compose.foundation.background
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.BoxWithConstraints
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.PaddingValues
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.Spacer
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.height
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.size
import androidx.compose.foundation.layout.width
import androidx.compose.foundation.lazy.LazyColumn
import androidx.compose.foundation.lazy.items
import androidx.compose.foundation.shape.CircleShape
import androidx.compose.material.icons.Icons
import androidx.compose.material.icons.rounded.DesktopWindows
import androidx.compose.runtime.Composable
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.saveable.rememberSaveable
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.draw.clip
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.text.style.TextAlign
import androidx.compose.ui.unit.Dp
import androidx.compose.ui.unit.dp
import com.webisso.webideck.data.ProcEntry
import com.webisso.webideck.data.fmtBytes
import com.webisso.webideck.data.fmtSpeed
import com.webisso.webideck.net.DeckClient

/** Sıralama ölçütleri: anahtar, başlık, renk, sütun genişliği. */
private class Col(val key: String, val title: String, val color: Color, val width: Dp)

private val Cols = listOf(
    Col("cpu", "İşlemci", C.Blue, 62.dp),
    Col("ram", "Bellek", C.Purple, 76.dp),
    Col("gpu", "GPU", C.Green, 56.dp),
    Col("io", "G/Ç", C.Teal, 84.dp),
)

private fun ProcEntry.value(key: String): Double = when (key) {
    "ram" -> ram.toDouble()
    "gpu" -> gpu.toDouble()
    "io" -> io
    else -> cpu.toDouble()
}

private fun ProcEntry.text(key: String): String = when (key) {
    "ram" -> fmtBytes(ram)
    "gpu" -> if (gpu < 0.05f) "–" else "%${fmtPct(gpu)}"
    "io" -> if (io < 1024) "–" else fmtSpeed(io)
    else -> "%${fmtPct(cpu)}"
}

/** İşlemler sayfası: PC'de en çok kaynak kullanan uygulamalar; işlemci, bellek, GPU ya da G/Ç (disk + ağ) hızına göre sıralanır. */
@Composable
fun ProcsScreen(onConnection: () -> Unit) {
    val p = DeckClient.procs
    if (p == null || !DeckClient.connected) { NotConnected(onConnection); return }
    var sort by rememberSaveable { mutableStateOf("cpu") }
    val sorted = remember(p, sort) { p.list.sortedByDescending { it.value(sort) } }
    // Çubuk ölçeği: yüzdelerde 100, bellek ve G/Ç'de listedeki en büyük değer.
    val top = remember(p, sort) {
        if (sort == "cpu" || sort == "gpu") 100.0 else p.list.maxOfOrNull { it.value(sort) }?.coerceAtLeast(1.0) ?: 1.0
    }

    BoxWithConstraints(Modifier.fillMaxSize()) {
        val wide = maxWidth > maxHeight
        // Dar ekranda yalnızca sıralanan ölçüt ve bir yardımcı sütun gösterilir.
        val cols = when {
            maxWidth >= 520.dp -> Cols
            maxWidth >= 330.dp -> Cols.filter { it.key == sort || it.key == (if (sort == "cpu") "ram" else "cpu") }
            else -> Cols.filter { it.key == sort }
        }
        Column(Modifier.fillMaxSize()) {
            if (!wide) {
                Row(Modifier.padding(start = 6.dp, top = 6.dp, end = 6.dp, bottom = 10.dp), verticalAlignment = Alignment.Bottom) {
                    T("İşlemler", 32, Modifier.weight(1f), FontWeight.Bold)
                    T("${p.total} süreç", 13, color = C.Label2)
                }
            }
            Row(Modifier.fillMaxWidth().padding(bottom = 10.dp), verticalAlignment = Alignment.CenterVertically, horizontalArrangement = Arrangement.spacedBy(8.dp)) {
                if (wide) {
                    T("İşlemler", 20, weight = FontWeight.Bold, modifier = Modifier.padding(start = 6.dp, end = 4.dp))
                }
                Cols.forEach { c -> Chip(c.title, sort == c.key) { sort = c.key } }
                if (wide) {
                    Spacer(Modifier.weight(1f))
                    T("${p.total} süreç", 13, Modifier.padding(end = 6.dp), color = C.Label2)
                }
            }
            GlassCard(Modifier.fillMaxWidth().weight(1f), padding = 0.dp) {
                Column(Modifier.fillMaxSize()) {
                    Row(Modifier.padding(start = 16.dp, end = 16.dp, top = 12.dp, bottom = 6.dp)) {
                        T("UYGULAMA", 11, Modifier.weight(1f), FontWeight.SemiBold, C.Label2)
                        cols.forEach { c ->
                            T(c.title.uppercase(), 11, Modifier.width(c.width), FontWeight.SemiBold, if (c.key == sort) Color.White else C.Label2, align = TextAlign.End)
                        }
                    }
                    LazyColumn(Modifier.fillMaxSize(), contentPadding = PaddingValues(bottom = 10.dp)) {
                        items(sorted) { e -> ProcRow(e, cols, sort, (e.value(sort) / top).toFloat()) }
                    }
                }
            }
        }
    }
}

@Composable
private fun ProcRow(e: ProcEntry, cols: List<Col>, sort: String, fraction: Float) {
    Column(Modifier.fillMaxWidth().padding(horizontal = 16.dp, vertical = 6.dp)) {
        Row(verticalAlignment = Alignment.CenterVertically) {
            if (e.icon.isBlank()) IconBadge(Icons.Rounded.DesktopWindows, C.Gray, 28.dp)
            else PcIcon(e.icon, Modifier.size(28.dp), Icons.Rounded.DesktopWindows)
            Spacer(Modifier.width(10.dp))
            T(e.name, 14, Modifier.weight(1f, fill = false), FontWeight.Medium)
            if (e.count > 1) T("×${e.count}", 12, Modifier.padding(start = 6.dp), color = C.Label3)
            Spacer(Modifier.weight(1f))
            cols.forEach { c ->
                val on = c.key == sort
                T(e.text(c.key), 13, Modifier.width(c.width), if (on) FontWeight.SemiBold else FontWeight.Normal, if (on) Color.White else C.Label2, align = TextAlign.End)
            }
        }
        Spacer(Modifier.height(5.dp))
        // Sıralanan ölçütün ince çubuğu
        Box(Modifier.fillMaxWidth().height(3.dp).clip(CircleShape).background(Color(0x14FFFFFF))) {
            Box(
                Modifier.fillMaxWidth(fraction.coerceIn(0f, 1f)).height(3.dp).clip(CircleShape)
                    .background(Cols.first { it.key == sort }.color),
            )
        }
    }
}
