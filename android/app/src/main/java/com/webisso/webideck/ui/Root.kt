package com.webisso.webideck.ui

import androidx.compose.foundation.background
import androidx.compose.foundation.border
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.BoxWithConstraints
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.Spacer
import androidx.compose.foundation.layout.WindowInsets
import androidx.compose.foundation.layout.fillMaxHeight
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.height
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.safeDrawing
import androidx.compose.foundation.layout.size
import androidx.compose.foundation.layout.width
import androidx.compose.foundation.layout.windowInsetsPadding
import androidx.compose.foundation.pager.HorizontalPager
import androidx.compose.foundation.pager.PagerState
import androidx.compose.foundation.pager.rememberPagerState
import androidx.compose.foundation.shape.CircleShape
import androidx.compose.foundation.shape.RoundedCornerShape
import androidx.compose.foundation.text.KeyboardOptions
import androidx.compose.material.icons.Icons
import androidx.compose.foundation.horizontalScroll
import androidx.compose.foundation.rememberScrollState
import androidx.compose.foundation.verticalScroll
import androidx.compose.runtime.key
import androidx.compose.ui.graphics.lerp
import androidx.compose.ui.platform.LocalDensity
import com.webisso.webideck.data.LayoutPage
import com.webisso.webideck.data.LayoutStore
import androidx.compose.material.icons.rounded.LinkOff
import androidx.compose.material.icons.rounded.Usb
import androidx.compose.material.icons.rounded.Wifi
import androidx.compose.material3.Icon
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.OutlinedTextField
import androidx.compose.material3.Text
import androidx.compose.material3.darkColorScheme
import androidx.compose.runtime.Composable
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.produceState
import androidx.compose.runtime.remember
import androidx.compose.runtime.rememberCoroutineScope
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.draw.clip
import androidx.compose.ui.graphics.Brush
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.graphics.graphicsLayer
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.text.input.KeyboardType
import androidx.compose.ui.unit.dp
import com.webisso.webideck.net.DeckClient
import kotlinx.coroutines.delay
import kotlinx.coroutines.launch
import java.text.SimpleDateFormat
import java.util.Date
import java.util.Locale

/** PC "Telefonda göster" dediğinde gidilecek sayfa ve slayt. */
data class NavTarget(val pageId: String, val slide: Int, val tick: Int)

@Composable
fun WebiDeckApp() {
    val scheme = darkColorScheme(
        primary = C.Blue, onPrimary = Color.White, background = Color.Black, surface = C.Sheet,
        onSurface = Color.White, onSurfaceVariant = C.Label2, outline = Color(0xFF48484A),
    )
    MaterialTheme(colorScheme = scheme) {
        // Sayfalar PC'de düzenlenen düzenden gelir; liste her an değişebilir.
        val pages = LayoutStore.pages
        val pager = rememberPagerState { pages.size }
        var showConnection by remember { mutableStateOf(false) }
        var nav by remember { mutableStateOf<NavTarget?>(null) }
        // Wi-Fi'de PIN istenirse pencereyi kendiliğinden aç.
        LaunchedEffect(DeckClient.needPin) { if (DeckClient.needPin) showConnection = true }
        LaunchedEffect(DeckClient.navTick) {
            if (DeckClient.navTick == 0) return@LaunchedEffect
            val list = LayoutStore.pages
            var i = list.indexOfFirst { it.id == DeckClient.navId && DeckClient.navId.isNotEmpty() }
            if (i < 0) i = list.indexOfFirst { it.type == DeckClient.navKind }
            if (i < 0) return@LaunchedEffect
            nav = NavTarget(list[i].id, DeckClient.navSlide, DeckClient.navTick)
            pager.animateScrollToPage(i)
            // Hedef sayfa slaydını ayarladıktan sonra istek unutulur; sayfa yeniden oluşunca tekrarlanmasın.
            delay(800)
            nav = null
        }
        // Sayfa silinince açık sayfa listenin dışında kalmasın.
        LaunchedEffect(pages.size) {
            if (pages.isNotEmpty() && pager.currentPage >= pages.size) pager.scrollToPage(pages.size - 1)
        }

        BoxWithConstraints(Modifier.fillMaxSize()) {
            Wallpaper()
            val wide = maxWidth > maxHeight
            val content: @Composable (Modifier) -> Unit = { m ->
                HorizontalPager(
                    pager, m, pageSpacing = 16.dp, beyondViewportPageCount = 1,
                    key = { pages.getOrNull(it)?.id ?: it },
                ) { index ->
                    val page = pages.getOrNull(index) ?: return@HorizontalPager
                    when (page.type) {
                        "audio" -> AudioScreen { showConnection = true }
                        "deck" -> DeckScreen()
                        "soundpad" -> SoundpadScreen()
                        "procs" -> ProcsScreen { showConnection = true }
                        else -> WidgetPage(page, nav) { showConnection = true }
                    }
                }
            }
            if (wide) {
                Row(Modifier.fillMaxSize().windowInsetsPadding(WindowInsets.safeDrawing).padding(12.dp)) {
                    Dock(true, pages, pager) { showConnection = true }
                    Spacer(Modifier.width(12.dp))
                    content(Modifier.weight(1f).fillMaxHeight())
                }
            } else {
                Column(Modifier.fillMaxSize().windowInsetsPadding(WindowInsets.safeDrawing).padding(12.dp)) {
                    content(Modifier.weight(1f).fillMaxWidth())
                    Spacer(Modifier.height(12.dp))
                    Dock(false, pages, pager) { showConnection = true }
                }
            }
        }
        if (showConnection) ConnectionSheet { showConnection = false }
    }
}

/** CarPlay tarzı dock: saat, sayfa simgeleri, bağlantı durumu. Yatayda solda, dikeyde altta. Simgeler sığmazsa kaydırılır. */
@Composable
private fun Dock(vertical: Boolean, pages: List<LayoutPage>, pager: PagerState, onConnection: () -> Unit) {
    val scope = rememberCoroutineScope()
    val time by produceState("") {
        val f = SimpleDateFormat("HH:mm", Locale.getDefault())
        while (true) { value = f.format(Date()); delay(5000) }
    }
    val shape = RoundedCornerShape(24.dp)
    val base = Modifier.clip(shape).background(Color(0x26FFFFFF)).border(0.5.dp, Color(0x24FFFFFF), shape)
    val scroll = rememberScrollState()
    val density = LocalDensity.current
    // Açık sayfanın simgesi görünür kalsın.
    LaunchedEffect(pager.currentPage, pages.size, scroll.maxValue) {
        if (scroll.maxValue <= 0) return@LaunchedEffect
        val step = with(density) { (if (vertical) 56.dp else 54.dp).toPx() }
        val center = pager.currentPage * step + step / 2 - (scroll.viewportSize / 2f)
        scroll.animateScrollTo(center.toInt().coerceIn(0, scroll.maxValue))
    }

    val clock: @Composable () -> Unit = { T(time, 15, weight = FontWeight.SemiBold) }
    val icons: @Composable () -> Unit = {
        pages.forEachIndexed { i, p ->
            key(p.id) {
                val selected = pager.currentPage == i
                val color = C.palette(p.color)
                Box(
                    Modifier
                        .size(46.dp)
                        .graphicsLayer { alpha = if (selected) 1f else 0.45f }
                        .clip(RoundedCornerShape(13.dp))
                        .background(Brush.verticalGradient(listOf(lerp(color, Color.White, 0.18f), lerp(color, Color.Black, 0.22f))))
                        .bounceClick { scope.launch { pager.animateScrollToPage(i) } },
                    Alignment.Center,
                ) { Icon(Symbols[p.icon], null, Modifier.size(27.dp), Color.White) }
            }
        }
    }
    val status: @Composable () -> Unit = {
        val (icon, color) = when {
            DeckClient.connected && DeckClient.viaUsb -> Icons.Rounded.Usb to C.Green
            DeckClient.connected -> Icons.Rounded.Wifi to C.Green
            DeckClient.needPin -> Icons.Rounded.LinkOff to C.Red
            else -> Icons.Rounded.LinkOff to C.Orange
        }
        Box(Modifier.size(40.dp).clip(CircleShape).background(color.copy(alpha = 0.22f)).bounceClick(onClick = onConnection), Alignment.Center) {
            Icon(icon, null, Modifier.size(21.dp), color)
        }
    }

    if (vertical) {
        Column(base.width(68.dp).fillMaxHeight().padding(vertical = 14.dp), horizontalAlignment = Alignment.CenterHorizontally) {
            clock()
            Column(
                Modifier.weight(1f).padding(vertical = 10.dp).clip(RoundedCornerShape(13.dp)).verticalScroll(scroll),
                verticalArrangement = Arrangement.spacedBy(10.dp, Alignment.CenterVertically),
            ) { icons() }
            status()
        }
    } else {
        Row(base.fillMaxWidth().height(68.dp).padding(horizontal = 12.dp), verticalAlignment = Alignment.CenterVertically) {
            Box(Modifier.width(44.dp), Alignment.Center) { clock() }
            Row(
                Modifier.weight(1f).padding(horizontal = 8.dp).clip(RoundedCornerShape(13.dp)).horizontalScroll(scroll),
                horizontalArrangement = Arrangement.spacedBy(8.dp, Alignment.CenterHorizontally),
            ) { icons() }
            Box(Modifier.width(44.dp), Alignment.Center) { status() }
        }
    }
}

@Composable
fun ConnectionSheet(onDismiss: () -> Unit) {
    var host by remember { mutableStateOf(DeckClient.host) }
    var pin by remember { mutableStateOf(DeckClient.pin) }
    Sheet(onDismiss, "Bağlantı", trailing = { TextAction("Kapat", onClick = onDismiss) }) {
        val (text, color) = when {
            DeckClient.connected ->
                "${DeckClient.pcName} · ${if (DeckClient.viaUsb) "USB" else "Wi-Fi (${DeckClient.connectedHost})"}" to C.Green
            DeckClient.needPin -> "PC bulundu ama PIN yanlış ya da girilmemiş" to C.Red
            else -> "PC aranıyor…" to C.Orange
        }
        Row(verticalAlignment = Alignment.CenterVertically) {
            Box(Modifier.size(10.dp).clip(CircleShape).background(color))
            Spacer(Modifier.width(10.dp))
            T(text, 15, color = C.Label, maxLines = 2)
        }
        Spacer(Modifier.height(16.dp))
        OutlinedTextField(
            pin, { pin = it.filter(Char::isDigit).take(6) }, Modifier.fillMaxWidth(), singleLine = true,
            label = { Text("PIN (yalnızca Wi-Fi için)") },
            keyboardOptions = KeyboardOptions(keyboardType = KeyboardType.NumberPassword),
        )
        Spacer(Modifier.height(10.dp))
        OutlinedTextField(
            host, { host = it.trim() }, Modifier.fillMaxWidth(), singleLine = true,
            label = { Text("PC IP adresi (boş = otomatik bul)") },
            keyboardOptions = KeyboardOptions(keyboardType = KeyboardType.Uri),
        )
        Spacer(Modifier.height(14.dp))
        T(
            "USB: PC'de WebiDeck açıkken telefonu kabloyla bağlayın (USB hata ayıklama açık olmalı); PIN gerekmez.\n" +
                "Wi-Fi: telefon ve PC aynı ağda olmalı. PIN, PC'deki WebiDeck penceresinde yazar.",
            13, color = C.Label2, maxLines = 8,
        )
        Spacer(Modifier.height(18.dp))
        FilledAction("Kaydet ve bağlan", Modifier.fillMaxWidth()) {
            DeckClient.updateSettings(host, pin)
            onDismiss()
        }
    }
}

/** Bağlantı yokken sayfalarda gösterilen yer tutucu. */
@Composable
fun NotConnected(onConnection: () -> Unit, modifier: Modifier = Modifier) {
    Box(modifier.fillMaxSize(), Alignment.Center) {
        Column(horizontalAlignment = Alignment.CenterHorizontally) {
            Icon(Icons.Rounded.LinkOff, null, Modifier.size(44.dp), C.Label3)
            Spacer(Modifier.height(12.dp))
            T(if (DeckClient.needPin) "PIN gerekli" else "PC'ye bağlanılıyor…", 20, weight = FontWeight.SemiBold)
            Spacer(Modifier.height(6.dp))
            T("PC'de WebiDeck uygulamasının açık olduğundan emin olun", 14, color = C.Label2, maxLines = 2)
            Spacer(Modifier.height(18.dp))
            Chip("Bağlantı ayarları", false, onClick = onConnection)
        }
    }
}
