package com.webisso.webideck.ui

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
import androidx.compose.foundation.layout.offset
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.size
import androidx.compose.foundation.layout.width
import androidx.compose.foundation.pager.VerticalPager
import androidx.compose.foundation.pager.rememberPagerState
import androidx.compose.foundation.rememberScrollState
import androidx.compose.foundation.shape.CircleShape
import androidx.compose.foundation.verticalScroll
import androidx.compose.material.icons.Icons
import androidx.compose.material.icons.rounded.Dashboard
import androidx.compose.material3.Icon
import androidx.compose.runtime.Composable
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.runtime.derivedStateOf
import androidx.compose.runtime.getValue
import androidx.compose.runtime.key
import androidx.compose.runtime.remember
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.draw.clip
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.unit.Dp
import androidx.compose.ui.unit.dp
import com.webisso.webideck.data.LayoutPage
import com.webisso.webideck.data.Slide
import com.webisso.webideck.data.Widget
import com.webisso.webideck.data.fmtUptime
import com.webisso.webideck.net.DeckClient

private val Gap = 12.dp

/**
 * PC'de düzenlenen widget sayfası. Yatayda widget'lar sütun×satır ızgarasına aynen yerleşir ve
 * birden çok slayt varsa slaytlar arasında dikey kaydırılır (yatay kaydırma sayfa değiştirmeye kalır).
 * Dikeyde ızgara sığmadığı için widget'lar okuma sırasıyla iki sütuna akar, slaytlar alt alta dizilir.
 */
@Composable
fun WidgetPage(page: LayoutPage, nav: NavTarget?, onConnection: () -> Unit) {
    val needsPc = remember(page) { page.slides.any { s -> s.widgets.any { it.needsPc } } }
    // Her saniye gelen ölçümler sayfanın tamamını yeniden çizdirmesin.
    val ready by remember { derivedStateOf { DeckClient.connected && DeckClient.stats != null } }
    if (needsPc && !ready) { NotConnected(onConnection); return }
    if (page.slides.all { it.widgets.isEmpty() }) { EmptyPage(); return }

    BoxWithConstraints(Modifier.fillMaxSize()) {
        if (maxWidth > maxHeight) Landscape(page, nav) else Portrait(page)
    }
}

@Composable
private fun EmptyPage() {
    Box(Modifier.fillMaxSize(), Alignment.Center) {
        Column(horizontalAlignment = Alignment.CenterHorizontally) {
            Icon(Icons.Rounded.Dashboard, null, Modifier.size(44.dp), C.Label3)
            Spacer(Modifier.height(12.dp))
            T("Bu sayfa boş", 20, weight = FontWeight.SemiBold)
            Spacer(Modifier.height(6.dp))
            T("PC'deki Düzen sayfasından widget ekleyin", 14, color = C.Label2, maxLines = 2)
        }
    }
}

// --------------------------------------------------------------- yatay: ızgara + dikey slaytlar

@Composable
private fun Landscape(page: LayoutPage, nav: NavTarget?) {
    val slides = page.slides
    if (slides.size == 1) { SlideGrid(page, slides[0], Modifier.fillMaxSize()); return }

    val state = rememberPagerState { slides.size }
    LaunchedEffect(nav) {
        if (nav != null && nav.pageId == page.id) state.animateScrollToPage(nav.slide.coerceIn(0, slides.size - 1))
    }
    LaunchedEffect(slides.size) {
        if (state.currentPage >= slides.size) state.scrollToPage(slides.size - 1)
    }
    Row(Modifier.fillMaxSize()) {
        VerticalPager(
            state, Modifier.weight(1f).fillMaxHeight(), pageSpacing = Gap, beyondViewportPageCount = 0,
            key = { slides.getOrNull(it)?.id ?: it },
        ) { i ->
            slides.getOrNull(i)?.let { SlideGrid(page, it, Modifier.fillMaxSize()) }
        }
        // Slayt noktaları
        Column(
            Modifier.width(14.dp).fillMaxHeight(), Arrangement.spacedBy(6.dp, Alignment.CenterVertically), Alignment.End,
        ) {
            repeat(slides.size) { i ->
                val on = state.currentPage == i
                Box(Modifier.size(if (on) 6.dp else 5.dp).clip(CircleShape).background(if (on) Color.White else C.Label3))
            }
        }
    }
}

@Composable
private fun SlideGrid(page: LayoutPage, slide: Slide, modifier: Modifier) {
    BoxWithConstraints(modifier) {
        val cw = (maxWidth - Gap * (page.cols - 1)) / page.cols
        val ch = (maxHeight - Gap * (page.rows - 1)) / page.rows
        slide.widgets.forEach { w ->
            key(w.id) {
                WidgetView(
                    w,
                    Modifier
                        .offset((cw + Gap) * w.x, (ch + Gap) * w.y)
                        .size(cw * w.w + Gap * (w.w - 1), ch * w.h + Gap * (w.h - 1)),
                )
            }
        }
    }
}

// --------------------------------------------------------------- dikey: iki sütunlu akış

@Composable
private fun Portrait(page: LayoutPage) {
    Column(Modifier.fillMaxSize().verticalScroll(rememberScrollState()), verticalArrangement = Arrangement.spacedBy(Gap)) {
        Row(Modifier.padding(start = 6.dp, top = 6.dp, end = 6.dp), verticalAlignment = Alignment.Bottom) {
            T(page.name.ifBlank { "Sayfa" }, 32, Modifier.weight(1f), FontWeight.Bold)
            HostLine()
        }
        page.slides.forEach { slide ->
            key(slide.id) {
                val rows = remember(slide, page.cols) { flow(slide, page.cols) }
                rows.forEach { row ->
                    Row(horizontalArrangement = Arrangement.spacedBy(Gap)) {
                        val h = rowHeight(row)
                        row.forEach { w -> key(w.id) { WidgetView(w, Modifier.weight(1f).height(h)) } }
                    }
                }
            }
        }
    }
}

@Composable
private fun HostLine() {
    val s = DeckClient.stats ?: return
    if (DeckClient.connected) T("${s.host} · ${fmtUptime(s.uptime)}", 13, color = C.Label2)
}

/** Okuma sırasıyla satırlar: geniş widget tek başına, dar olanlar ikişer ikişer; eşi olmayan dar widget satırı doldurur. */
private fun flow(slide: Slide, cols: Int): List<List<Widget>> {
    val rows = ArrayList<List<Widget>>()
    var pending: Widget? = null
    for (w in slide.widgets.sortedWith(compareBy({ it.y }, { it.x }))) {
        val full = w.w * 2 >= cols
        if (full) {
            pending?.let { rows += listOf(it) }
            pending = null
            rows += listOf(w)
        } else if (pending != null) {
            rows += listOf(pending, w)
            pending = null
        } else pending = w
    }
    pending?.let { rows += listOf(it) }
    return rows
}

private fun rowHeight(row: List<Widget>): Dp {
    val h = row.maxOf { it.h } * 44
    return if (row.size == 1) h.coerceIn(96, 320).dp else h.coerceIn(132, 280).dp
}
