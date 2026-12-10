package com.webisso.webideck.ui

import android.os.SystemClock
import android.view.HapticFeedbackConstants
import androidx.compose.animation.core.animateFloatAsState
import androidx.compose.animation.core.spring
import androidx.compose.animation.core.tween
import androidx.compose.foundation.Canvas
import androidx.compose.foundation.Image
import androidx.compose.foundation.background
import androidx.compose.foundation.border
import androidx.compose.foundation.clickable
import androidx.compose.foundation.gestures.detectHorizontalDragGestures
import androidx.compose.foundation.interaction.MutableInteractionSource
import androidx.compose.foundation.interaction.collectIsPressedAsState
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.BoxScope
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.ColumnScope
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.fillMaxHeight
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.height
import androidx.compose.foundation.layout.heightIn
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.size
import androidx.compose.foundation.layout.widthIn
import androidx.compose.foundation.rememberScrollState
import androidx.compose.foundation.shape.CircleShape
import androidx.compose.foundation.shape.RoundedCornerShape
import androidx.compose.foundation.verticalScroll
import androidx.compose.material3.Icon
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableFloatStateOf
import androidx.compose.runtime.mutableIntStateOf
import androidx.compose.runtime.mutableLongStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.rememberUpdatedState
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.draw.clip
import androidx.compose.ui.geometry.Offset
import androidx.compose.ui.geometry.Size
import androidx.compose.ui.graphics.Brush
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.graphics.Path
import androidx.compose.ui.graphics.StrokeCap
import androidx.compose.ui.graphics.StrokeJoin
import androidx.compose.ui.graphics.drawscope.Stroke
import androidx.compose.ui.graphics.graphicsLayer
import androidx.compose.ui.graphics.vector.ImageVector
import androidx.compose.ui.input.pointer.pointerInput
import androidx.compose.ui.layout.onSizeChanged
import androidx.compose.ui.platform.LocalView
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.text.style.TextAlign
import androidx.compose.ui.text.style.TextOverflow
import androidx.compose.ui.unit.Dp
import androidx.compose.ui.unit.dp
import androidx.compose.ui.unit.sp
import androidx.compose.foundation.gestures.detectDragGesturesAfterLongPress
import androidx.compose.runtime.DisposableEffect
import androidx.compose.runtime.mutableStateMapOf
import androidx.compose.runtime.mutableStateOf
import androidx.compose.ui.geometry.Rect
import androidx.compose.ui.layout.boundsInRoot
import androidx.compose.ui.layout.onGloballyPositioned
import androidx.compose.ui.zIndex
import androidx.compose.ui.window.Dialog
import androidx.compose.ui.window.DialogProperties
import com.webisso.webideck.net.DeckClient

/** iOS sistem renkleri (koyu tema). */
object C {
    val Blue = Color(0xFF0A84FF)
    val Green = Color(0xFF30D158)
    val Orange = Color(0xFFFF9F0A)
    val Red = Color(0xFFFF453A)
    val Purple = Color(0xFFBF5AF2)
    val Teal = Color(0xFF40C8E0)
    val Pink = Color(0xFFFF375F)
    val Yellow = Color(0xFFFFD60A)
    val Indigo = Color(0xFF5E5CE6)
    val Gray = Color(0xFF636366)

    val Label = Color.White
    val Label2 = Color(0x99EBEBF5)
    val Label3 = Color(0x4DEBEBF5)
    val Fill = Color(0x33787880)
    val Sheet = Color(0xFF1C1C1E)
    val Separator = Color(0x29FFFFFF)

    /** Deck butonlarının renk paleti (DeckButton.color bu listeye indekstir). */
    val Palette = listOf(Blue, Green, Orange, Red, Purple, Teal, Pink, Yellow, Indigo, Gray)
    fun palette(i: Int) = Palette[i.mod(Palette.size)]
}

val CardShape = RoundedCornerShape(26.dp)

@Composable
fun Wallpaper(modifier: Modifier = Modifier) {
    Canvas(modifier.fillMaxSize()) {
        drawRect(Color.Black)
        val r = size.maxDimension
        fun blob(color: Color, x: Float, y: Float, radius: Float) {
            val c = Offset(size.width * x, size.height * y)
            drawCircle(Brush.radialGradient(listOf(color, Color.Transparent), center = c, radius = r * radius), r * radius, c)
        }
        blob(Color(0x590A84FF), 0.05f, 0.0f, 0.65f)
        blob(Color(0x4DBF5AF2), 1.0f, 0.15f, 0.55f)
        blob(Color(0x3830D158), 0.75f, 1.05f, 0.5f)
        blob(Color(0x33FF375F), 0.1f, 1.0f, 0.45f)
    }
}

@Composable
fun GlassCard(modifier: Modifier = Modifier, padding: Dp = 16.dp, content: @Composable BoxScope.() -> Unit) {
    Box(
        modifier
            .clip(CardShape)
            .background(Brush.verticalGradient(listOf(Color(0x2EFFFFFF), Color(0x17FFFFFF))))
            .border(0.5.dp, Color(0x24FFFFFF), CardShape)
            .padding(padding),
        content = content,
    )
}

/** Tek satırlık, taşınca üç nokta koyan metin kısayolu. */
@Composable
fun T(
    text: String,
    size: Int,
    modifier: Modifier = Modifier,
    weight: FontWeight = FontWeight.Normal,
    color: Color = C.Label,
    maxLines: Int = 1,
    align: TextAlign? = null,
) {
    Text(
        text, modifier, color = color, fontSize = size.sp, fontWeight = weight, maxLines = maxLines,
        overflow = TextOverflow.Ellipsis, textAlign = align, lineHeight = (size * 1.22f).sp,
        letterSpacing = if (size >= 20) (-0.4).sp else 0.sp,
    )
}

@Composable
fun SectionLabel(text: String, modifier: Modifier = Modifier) {
    T(text.uppercase(), 12, modifier, FontWeight.SemiBold, C.Label2)
}

/** Basınca hafifçe küçülen, titreşimli tıklama. */
@Composable
fun Modifier.bounceClick(enabled: Boolean = true, haptic: Boolean = true, onClick: () -> Unit): Modifier {
    val source = remember { MutableInteractionSource() }
    val pressed by source.collectIsPressedAsState()
    val scale by animateFloatAsState(if (pressed) 0.93f else 1f, spring(dampingRatio = 0.55f, stiffness = 700f), label = "press")
    val view = LocalView.current
    return this
        .graphicsLayer { scaleX = scale; scaleY = scale; alpha = if (pressed) 0.85f else 1f }
        .clickable(source, indication = null, enabled = enabled) {
            if (haptic) view.performHapticFeedback(HapticFeedbackConstants.KEYBOARD_TAP)
            onClick()
        }
}

@Composable
fun IconBadge(icon: ImageVector, color: Color, size: Dp = 30.dp) {
    Box(Modifier.size(size).clip(RoundedCornerShape(size * 0.28f)).background(color), Alignment.Center) {
        Icon(icon, null, Modifier.size(size * 0.62f), Color.White)
    }
}

@Composable
fun RingGauge(pct: Float, color: Color, modifier: Modifier = Modifier, stroke: Dp = 7.dp, content: @Composable () -> Unit = {}) {
    val a by animateFloatAsState(pct.coerceIn(0f, 100f), tween(700), label = "ring")
    Box(modifier, Alignment.Center) {
        Canvas(Modifier.matchParentSize()) {
            val s = stroke.toPx()
            val tl = Offset(s / 2, s / 2)
            val sz = Size(size.width - s, size.height - s)
            drawArc(color.copy(alpha = 0.2f), 0f, 360f, false, tl, sz, style = Stroke(s))
            if (a > 0.3f) drawArc(color, -90f, 3.6f * a, false, tl, sz, style = Stroke(s, cap = StrokeCap.Round))
        }
        content()
    }
}

/** Sağa hizalı, altı dolgulu mini grafik. max <= 0 ise veriye göre ölçeklenir. */
@Composable
fun Sparkline(values: List<Float>, color: Color, modifier: Modifier = Modifier, max: Float = 100f, slots: Int = 60, fill: Boolean = true) {
    Canvas(modifier) {
        if (values.size < 2) return@Canvas
        val top = if (max > 0) max else (values.max() * 1.15f).coerceAtLeast(1f)
        val step = size.width / (slots - 1)
        val start = size.width - step * (values.size - 1)
        val pad = 2.dp.toPx()
        val line = Path()
        values.forEachIndexed { i, v ->
            val x = start + i * step
            val y = pad + (size.height - pad * 2) * (1f - (v / top).coerceIn(0f, 1f))
            if (i == 0) line.moveTo(x, y) else line.lineTo(x, y)
        }
        if (fill) {
            val area = Path().apply {
                addPath(line)
                lineTo(size.width, size.height)
                lineTo(start, size.height)
                close()
            }
            drawPath(area, Brush.verticalGradient(listOf(color.copy(alpha = 0.38f), color.copy(alpha = 0f))))
        }
        drawPath(line, color, style = Stroke(1.8.dp.toPx(), cap = StrokeCap.Round, join = StrokeJoin.Round))
    }
}

@Composable
fun ProgressBar(fraction: Float, color: Color, modifier: Modifier = Modifier, height: Dp = 6.dp) {
    val f by animateFloatAsState(fraction.coerceIn(0f, 1f), tween(500), label = "bar")
    Box(modifier.height(height).clip(CircleShape).background(C.Fill)) {
        Box(Modifier.fillMaxHeight().fillMaxWidth(f).clip(CircleShape).background(color))
    }
}

/** Kontrol Merkezi tarzı kalın kaydırıcı; parmak nereye basarsa bassın göreli sürüklenir. */
@Composable
fun IosSlider(
    value: Float,
    onChange: (Float) -> Unit,
    modifier: Modifier = Modifier,
    onDone: () -> Unit = {},
    height: Dp = 44.dp,
    icon: ImageVector? = null,
    dimmed: Boolean = false,
) {
    val current by rememberUpdatedState(value)
    val change by rememberUpdatedState(onChange)
    val done by rememberUpdatedState(onDone)
    var width by remember { mutableIntStateOf(1) }
    val shape = RoundedCornerShape(height * 0.32f)
    Box(
        modifier
            .height(height)
            .clip(shape)
            .background(C.Fill)
            .onSizeChanged { width = it.width.coerceAtLeast(1) }
            .pointerInput(Unit) {
                var v = 0f
                detectHorizontalDragGestures(
                    onDragStart = { v = current },
                    onDragEnd = { done() },
                    onDragCancel = { done() },
                ) { c, dx ->
                    c.consume()
                    v = (v + dx / width).coerceIn(0f, 1f)
                    change(v)
                }
            },
    ) {
        Box(
            Modifier.fillMaxHeight().fillMaxWidth(value.coerceIn(0f, 1f))
                .background(if (dimmed) Color(0x80FFFFFF) else Color.White),
        )
        if (icon != null) {
            Icon(
                icon, null,
                Modifier.align(Alignment.CenterStart).padding(start = height * 0.28f).size(height * 0.5f),
                if (value > 0.12f) Color(0xFF3A3A3C) else C.Label2,
            )
        }
    }
}

/**
 * PC ile eşitlenen kaydırıcı: sürüklerken yerel değer gösterilir, PC'den gelen yankı
 * parmağın altındaki değeri zıplatmaz; gönderimler ~25/sn ile sınırlanır.
 */
@Composable
fun SyncedSlider(
    remote: Float,
    onSend: (Float) -> Unit,
    modifier: Modifier = Modifier,
    height: Dp = 44.dp,
    icon: ImageVector? = null,
    dimmed: Boolean = false,
) {
    var local by remember { mutableFloatStateOf(remote) }
    var holdUntil by remember { mutableLongStateOf(0L) }
    var lastSent by remember { mutableLongStateOf(0L) }
    LaunchedEffect(remote) {
        val wait = holdUntil - SystemClock.uptimeMillis()
        if (wait > 0) kotlinx.coroutines.delay(wait)
        local = remote
    }
    IosSlider(
        local,
        onChange = {
            local = it
            val now = SystemClock.uptimeMillis()
            holdUntil = now + 900
            if (now - lastSent > 40) { lastSent = now; onSend(it) }
        },
        modifier = modifier,
        onDone = { holdUntil = SystemClock.uptimeMillis() + 900; onSend(local) },
        height = height, icon = icon, dimmed = dimmed,
    )
}

/** PC'den alınan uygulama simgesi (önbellekli). */
@Composable
fun PcIcon(path: String, modifier: Modifier = Modifier, fallback: ImageVector = Symbols.default) {
    val bmp = DeckClient.icons[path]
    LaunchedEffect(path, DeckClient.status) { DeckClient.ensureIcon(path) }
    if (bmp != null) Image(bmp, null, modifier)
    else Box(modifier.clip(RoundedCornerShape(22)).background(C.Fill), Alignment.Center) {
        Icon(fallback, null, Modifier.fillMaxSize(0.6f), C.Label2)
    }
}

@Composable
fun Chip(text: String, selected: Boolean, modifier: Modifier = Modifier, icon: ImageVector? = null, onClick: () -> Unit) {
    Row(
        modifier
            .clip(CircleShape)
            .background(if (selected) Color.White else C.Fill)
            .bounceClick(onClick = onClick)
            .padding(horizontal = 14.dp, vertical = 8.dp),
        verticalAlignment = Alignment.CenterVertically,
        horizontalArrangement = Arrangement.spacedBy(6.dp),
    ) {
        val fg = if (selected) Color.Black else C.Label
        if (icon != null) Icon(icon, null, Modifier.size(16.dp), fg)
        if (text.isNotEmpty()) T(text, 14, weight = FontWeight.Medium, color = fg)
    }
}

/** iOS sayfası görünümlü ortalanmış iletişim kutusu. */
@Composable
fun Sheet(
    onDismiss: () -> Unit,
    title: String,
    modifier: Modifier = Modifier,
    trailing: @Composable () -> Unit = {},
    scroll: Boolean = true,
    content: @Composable ColumnScope.() -> Unit,
) {
    Dialog(onDismiss, DialogProperties(usePlatformDefaultWidth = false)) {
        Column(
            modifier
                .padding(horizontal = 16.dp, vertical = 12.dp)
                .widthIn(max = 520.dp)
                .fillMaxWidth()
                .heightIn(max = 720.dp)
                .clip(RoundedCornerShape(28.dp))
                .background(C.Sheet)
                .border(0.5.dp, C.Separator, RoundedCornerShape(28.dp)),
        ) {
            Row(Modifier.fillMaxWidth().padding(start = 20.dp, end = 12.dp, top = 14.dp, bottom = 8.dp), verticalAlignment = Alignment.CenterVertically) {
                T(title, 20, Modifier.weight(1f), FontWeight.Bold)
                trailing()
            }
            Column(
                (if (scroll) Modifier.verticalScroll(rememberScrollState()) else Modifier)
                    .padding(start = 20.dp, end = 20.dp, bottom = 20.dp),
                content = content,
            )
        }
    }
}

@Composable
fun TextAction(text: String, color: Color = C.Blue, bold: Boolean = false, onClick: () -> Unit) {
    T(
        text, 16,
        Modifier.clip(CircleShape).bounceClick(onClick = onClick).padding(horizontal = 10.dp, vertical = 8.dp),
        if (bold) FontWeight.SemiBold else FontWeight.Normal, color,
    )
}

@Composable
fun FilledAction(text: String, modifier: Modifier = Modifier, color: Color = C.Blue, onClick: () -> Unit) {
    Box(
        modifier.clip(RoundedCornerShape(14.dp)).background(color).bounceClick(onClick = onClick).padding(horizontal = 18.dp, vertical = 13.dp),
        Alignment.Center,
    ) { T(text, 16, weight = FontWeight.SemiBold) }
}

/**
 * Sürükle-bırak durumu (deck butonları ve soundpad tuşları): öğelerin ekrandaki yerleri,
 * sürüklenen öğe ve parmağın o ana kadarki kayması.
 */
class DragState {
    val bounds = mutableStateMapOf<String, Rect>()
    var key by mutableStateOf<String?>(null)
    var offset by mutableStateOf(Offset.Zero)

    /** Sürüklenen öğenin merkezinin üstünde durduğu öğe. */
    val target: String?
        get() {
            val k = key ?: return null
            val center = (bounds[k] ?: return null).center + offset
            return bounds.entries.firstOrNull { it.key != k && it.value.contains(center) }?.key
        }
}

/** Öğenin dış değiştiricisi: yerini kaydeder; sürüklenirken parmağı izler ve diğerlerinin üstünde çizilir. */
@Composable
fun Modifier.dragItem(state: DragState, key: String): Modifier {
    DisposableEffect(state, key) {
        onDispose {
            state.bounds.remove(key)
            if (state.key == key) state.key = null
        }
    }
    val dragging = state.key == key
    return this
        .zIndex(if (dragging) 1f else 0f)
        .onGloballyPositioned { state.bounds[key] = it.boundsInRoot() }
        .graphicsLayer {
            if (dragging) {
                translationX = state.offset.x
                translationY = state.offset.y
                scaleX = 1.06f
                scaleY = 1.06f
                alpha = 0.92f
            }
        }
}

/**
 * Uzun basıp sürükleme. Tıklamadan sonra zincire eklenir ki kısa dokunuş tıklama olarak kalsın;
 * uzun basıştan sonraki hareket tüketildiği için sayfa kaydırması ya da tıklama tetiklenmez.
 * Bırakılan yerde başka bir öğe varsa onDrop çağrılır.
 */
@Composable
fun Modifier.dragHandle(state: DragState, key: String, enabled: Boolean, onDrop: (from: String, to: String) -> Unit): Modifier {
    if (!enabled) return this
    val drop by rememberUpdatedState(onDrop)
    val view = LocalView.current
    return pointerInput(state, key) {
        detectDragGesturesAfterLongPress(
            onDragStart = {
                state.offset = Offset.Zero
                state.key = key
                view.performHapticFeedback(HapticFeedbackConstants.LONG_PRESS)
            },
            onDragEnd = {
                val target = state.target
                state.key = null
                if (target != null) drop(key, target)
            },
            onDragCancel = { state.key = null },
        ) { change, amount ->
            change.consume()
            state.offset += amount
        }
    }
}
