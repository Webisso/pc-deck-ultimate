package com.webisso.webideck.ui

import androidx.compose.foundation.background
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.BoxWithConstraints
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.Spacer
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.height
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.size
import androidx.compose.foundation.layout.width
import androidx.compose.foundation.shape.CircleShape
import androidx.compose.foundation.shape.RoundedCornerShape
import androidx.compose.material.icons.Icons
import androidx.compose.material.icons.rounded.AspectRatio
import androidx.compose.material.icons.rounded.DesktopAccessDisabled
import androidx.compose.material.icons.rounded.Monitor
import androidx.compose.material3.Icon
import androidx.compose.runtime.Composable
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateMapOf
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.draw.alpha
import androidx.compose.ui.draw.clip
import androidx.compose.ui.graphics.Brush
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.graphics.lerp
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.text.style.TextAlign
import androidx.compose.ui.unit.dp
import com.webisso.webideck.data.Display
import com.webisso.webideck.data.DisplayMode
import com.webisso.webideck.data.Widget
import com.webisso.webideck.net.DeckClient

/** Buton görünümünde "geri dön" için: ekran kimliği -> hedefe geçmeden önceki çözünürlük (yalnızca bellekte). */
private val previousMode = mutableStateMapOf<String, DisplayMode>()

/** Adı boş ya da başka bir ekranla aynıysa "Ekran N". */
private fun displayLabel(d: Display, all: List<Display>): String {
    val name = d.name.trim()
    return if (name.isEmpty() || all.count { it.name.trim() == name } > 1) "Ekran ${all.indexOf(d) + 1}" else name
}

/**
 * PC ekranının çözünürlüğünü değiştirir. "list": ekranın desteklediği çözünürlükler dokunulabilir düğmeler olarak;
 * "button": PC'de seçilen tek bir çözünürlüğe geçen (ve yeniden dokununca öncekine dönen) büyük tuş.
 */
@Composable
fun DisplayWidget(w: Widget, modifier: Modifier) {
    val all = DeckClient.displays
    // "*": ekran widget içinde seçilir; seçim yalnızca bu oturumda hatırlanır.
    var picked by remember(w.id) { mutableStateOf("") }
    val pick = w.display == "*"
    val d = when {
        pick -> all.firstOrNull { it.id == picked } ?: all.firstOrNull { it.primary } ?: all.firstOrNull()
        w.display.isBlank() -> all.firstOrNull { it.primary } ?: all.firstOrNull()
        else -> all.firstOrNull { it.id == w.display }
    }
    if (d == null) {
        GlassCard(modifier, padding = 10.dp) {
            Column(Modifier.align(Alignment.Center), horizontalAlignment = Alignment.CenterHorizontally) {
                Icon(Icons.Rounded.DesktopAccessDisabled, null, Modifier.size(26.dp), C.Label3)
                Spacer(Modifier.height(4.dp))
                T(if (all.isEmpty()) "Ekran bilgisi bekleniyor…" else "Ekran bağlı değil", 12, color = C.Label2, maxLines = 2, align = TextAlign.Center)
            }
        }
        return
    }
    if (w.style == "button") DisplayButton(w, d, all, modifier)
    else DisplayList(d, all, pick && all.size > 1, modifier) { picked = it }
}

@Composable
private fun DisplayList(d: Display, all: List<Display>, pick: Boolean, modifier: Modifier, onPick: (String) -> Unit) {
    val err = DeckClient.displayErr
    GlassCard(modifier, padding = 14.dp) {
        BoxWithConstraints(Modifier.fillMaxSize()) {
            val maxWidth = maxWidth; val maxHeight = maxHeight
            val small = maxHeight < 110.dp
            val headH = if (small) 24.dp else 34.dp
            val pickH = if (pick) 36.dp else 0.dp
            val errH = if (err.isNotEmpty()) 18.dp else 0.dp
            val cellH = 32.dp
            val gap = 6.dp
            val cols = ((maxWidth + gap) / (98.dp + gap)).toInt().coerceIn(1, 6)
            val rows = ((maxHeight - headH - pickH - errH + gap) / (cellH + gap)).toInt().coerceAtLeast(1)
            val n = cols * rows
            // Büyükten küçüğe sığdığı kadar; geçerli çözünürlük dışarıda kalırsa sonuncunun yerine konur.
            val modes = remember(d.modes, d.w, d.h, n) {
                val list = d.modes.take(n).toMutableList()
                if (d.current !in list && d.current in d.modes && list.isNotEmpty()) list[list.size - 1] = d.current
                list
            }
            Column(Modifier.fillMaxSize()) {
                Row(Modifier.height(headH - 8.dp), verticalAlignment = Alignment.CenterVertically) {
                    IconBadge(Icons.Rounded.Monitor, C.Blue, if (small) 22.dp else 26.dp)
                    Spacer(Modifier.width(8.dp))
                    T(displayLabel(d, all), if (small) 13 else 15, Modifier.weight(1f), FontWeight.SemiBold)
                    if (maxWidth >= 200.dp) T("${d.w}×${d.h}" + if (d.hz > 0) " · ${d.hz} Hz" else "", 12, color = C.Label2)
                }
                Spacer(Modifier.height(8.dp))
                if (pick) {
                    Row(Modifier.height(pickH - 8.dp), horizontalArrangement = Arrangement.spacedBy(6.dp)) {
                        all.forEach { o ->
                            val sel = o.id == d.id
                            Box(
                                Modifier.weight(1f).fillMaxSize().clip(CircleShape).background(if (sel) Color.White else C.Fill)
                                    .bounceClick { onPick(o.id) }.padding(horizontal = 8.dp),
                                Alignment.Center,
                            ) {
                                T(displayLabel(o, all) + if (o.primary) " ★" else "", 12, weight = FontWeight.Medium, color = if (sel) Color.Black else C.Label)
                            }
                        }
                    }
                    Spacer(Modifier.height(8.dp))
                }
                Column(verticalArrangement = Arrangement.spacedBy(gap)) {
                    modes.chunked(cols).forEach { line ->
                        Row(Modifier.height(cellH), horizontalArrangement = Arrangement.spacedBy(gap)) {
                            line.forEach { m ->
                                val sel = m == d.current
                                Box(
                                    Modifier.weight(1f).fillMaxSize().clip(RoundedCornerShape(10.dp))
                                        .background(if (sel) Color.White else C.Fill)
                                        .bounceClick(enabled = !sel) { DeckClient.setDisplay(d.id, m.w, m.h) },
                                    Alignment.Center,
                                ) { T(m.label, 13, weight = if (sel) FontWeight.SemiBold else FontWeight.Medium, color = if (sel) Color.Black else C.Label) }
                            }
                            // Son satır eksikse hücreler aynı genişlikte kalsın.
                            repeat(cols - line.size) { Spacer(Modifier.weight(1f)) }
                        }
                    }
                }
                if (err.isNotEmpty()) T(err, 11, Modifier.padding(top = 4.dp), color = C.Red)
            }
        }
    }
}

@Composable
private fun DisplayButton(w: Widget, d: Display, all: List<Display>, modifier: Modifier) {
    val target = DisplayMode(w.rw, w.rh)
    val set = w.rw > 0 && w.rh > 0
    val supported = set && target in d.modes
    val active = set && d.current == target
    val back = previousMode[d.id]
    val err = DeckClient.displayErr
    val enabled = supported && (!active || back != null)
    val shape = RoundedCornerShape(26.dp)
    val bg = if (active) Brush.verticalGradient(listOf(lerp(C.Blue, Color.White, 0.12f), lerp(C.Blue, Color.Black, 0.22f)))
    else Brush.verticalGradient(listOf(Color(0x3DFFFFFF), Color(0x1FFFFFFF)))
    Box(
        modifier.clip(shape).background(bg).alpha(if (supported || !set) 1f else 0.55f)
            .bounceClick(enabled = enabled) {
                if (!active) {
                    previousMode[d.id] = d.current
                    DeckClient.setDisplay(d.id, target.w, target.h)
                } else back?.let {
                    previousMode.remove(d.id)
                    DeckClient.setDisplay(d.id, it.w, it.h)
                }
            }
            .padding(10.dp),
        Alignment.Center,
    ) {
        BoxWithConstraints(Modifier.fillMaxSize(), Alignment.Center) {
            val maxWidth = maxWidth; val maxHeight = maxHeight
            val tall = maxHeight >= 96.dp
            val big = if (maxWidth >= 150.dp && maxHeight >= 70.dp) 22 else 16
            Column(Modifier.fillMaxWidth(), horizontalAlignment = Alignment.CenterHorizontally) {
                if (tall) {
                    Icon(Icons.Rounded.AspectRatio, null, Modifier.size(26.dp), Color.White)
                    Spacer(Modifier.height(4.dp))
                }
                if (!set) {
                    T("PC'den çözünürlük seçin", 13, color = C.Label2, maxLines = 2, align = TextAlign.Center)
                } else {
                    T(target.label, big, weight = FontWeight.SemiBold, align = TextAlign.Center)
                    if (maxHeight >= 50.dp) T(displayLabel(d, all), 12, color = if (active) Color.White else C.Label2, align = TextAlign.Center)
                    if (maxHeight >= 68.dp) {
                        val state = when {
                            err.isNotEmpty() -> err
                            !supported -> "Bu ekran desteklemiyor"
                            active && back != null -> "Etkin · dokun: ${back.label}"
                            active -> "Etkin"
                            else -> "Şu an: ${d.w}×${d.h}"
                        }
                        T(state, 11, color = if (err.isNotEmpty()) C.Red else if (active) Color(0xCCFFFFFF) else C.Label3, align = TextAlign.Center)
                    }
                }
            }
        }
    }
}
