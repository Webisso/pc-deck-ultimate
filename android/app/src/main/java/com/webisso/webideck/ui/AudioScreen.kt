package com.webisso.webideck.ui

import android.os.SystemClock
import androidx.compose.foundation.Image
import androidx.compose.foundation.background
import androidx.compose.foundation.clickable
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
import androidx.compose.foundation.shape.CircleShape
import androidx.compose.foundation.shape.RoundedCornerShape
import androidx.compose.foundation.verticalScroll
import androidx.compose.material.icons.Icons
import androidx.compose.material.icons.rounded.Check
import androidx.compose.material.icons.rounded.Headphones
import androidx.compose.material.icons.rounded.Mic
import androidx.compose.material.icons.rounded.MicOff
import androidx.compose.material.icons.rounded.MusicNote
import androidx.compose.material.icons.rounded.NotificationsActive
import androidx.compose.material.icons.rounded.Pause
import androidx.compose.material.icons.rounded.PlayArrow
import androidx.compose.material.icons.rounded.SkipNext
import androidx.compose.material.icons.rounded.SkipPrevious
import androidx.compose.material.icons.rounded.UnfoldMore
import androidx.compose.material.icons.rounded.VolumeOff
import androidx.compose.material.icons.rounded.VolumeUp
import androidx.compose.material3.Icon
import androidx.compose.runtime.Composable
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.produceState
import androidx.compose.runtime.remember
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.draw.alpha
import androidx.compose.ui.draw.blur
import androidx.compose.ui.draw.clip
import androidx.compose.ui.graphics.Brush
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.graphics.vector.ImageVector
import androidx.compose.ui.layout.ContentScale
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.unit.Dp
import androidx.compose.ui.unit.dp
import com.webisso.webideck.data.AudioState
import com.webisso.webideck.data.Endpoint
import com.webisso.webideck.data.MediaState
import com.webisso.webideck.data.Session
import com.webisso.webideck.data.fmtTime
import com.webisso.webideck.net.DeckClient
import kotlinx.coroutines.delay
import org.json.JSONObject
import kotlin.math.roundToInt

internal fun sendVol(target: String, id: String, v: Float) {
    DeckClient.send(JSONObject().put("t", "vol").put("target", target).put("id", id).put("v", v.toDouble()))
}

internal fun sendMute(target: String, id: String, m: Boolean) {
    DeckClient.send(JSONObject().put("t", "mute").put("target", target).put("id", id).put("m", m))
}

internal fun sendMedia(cmd: String) {
    DeckClient.send(JSONObject().put("t", "media").put("cmd", cmd))
}

@Composable
fun AudioScreen(onConnection: () -> Unit) {
    val audio = DeckClient.audio
    if (audio == null || !DeckClient.connected) { NotConnected(onConnection); return }

    BoxWithConstraints(Modifier.fillMaxSize()) {
        val gap = 12.dp
        if (maxWidth > maxHeight) {
            Row(Modifier.fillMaxSize(), horizontalArrangement = Arrangement.spacedBy(gap)) {
                NowPlaying(Modifier.weight(0.82f).fillMaxHeight())
                Column(
                    Modifier.weight(1.18f).fillMaxHeight().clip(CardShape).verticalScroll(rememberScrollState()),
                    verticalArrangement = Arrangement.spacedBy(gap),
                ) { Mixer(audio) }
            }
        } else {
            Column(Modifier.fillMaxSize().verticalScroll(rememberScrollState()), verticalArrangement = Arrangement.spacedBy(gap)) {
                T("Ses", 32, Modifier.padding(start = 6.dp, top = 6.dp), FontWeight.Bold)
                NowPlaying(Modifier.fillMaxWidth().height(236.dp))
                Mixer(audio)
            }
        }
    }
}

// --------------------------------------------------------------- şu an çalan

@Composable
private fun NowPlaying(modifier: Modifier) {
    val m = DeckClient.media
    val art = DeckClient.art.takeIf { m?.has == true }
    Box(modifier.clip(CardShape).background(Color(0xFF1C1C1E))) {
        if (art != null) {
            Image(art, null, Modifier.matchParentSize().blur(48.dp).alpha(0.6f), contentScale = ContentScale.Crop)
        }
        Box(Modifier.matchParentSize().background(Brush.verticalGradient(listOf(Color(0x40000000), Color(0xB3000000)))))

        BoxWithConstraints(Modifier.fillMaxSize().padding(18.dp)) {
            val tall = maxHeight > 300.dp
            val artSize = (maxHeight - 196.dp).coerceIn(72.dp, 240.dp).coerceAtMost(maxWidth)
            val maxHeight = maxHeight
            Column(Modifier.fillMaxSize()) {
                if (tall) {
                    Box(Modifier.fillMaxWidth().weight(1f), Alignment.Center) { Artwork(art, artSize) }
                    Spacer(Modifier.height(12.dp))
                    TrackInfo(m)
                } else {
                    Row(verticalAlignment = Alignment.CenterVertically) {
                        Artwork(art, (maxHeight - 150.dp).coerceIn(84.dp, 140.dp))
                        Spacer(Modifier.width(14.dp))
                        TrackInfo(m)
                    }
                    Spacer(Modifier.weight(1f))
                }
                Spacer(Modifier.height(10.dp))
                Timeline(m)
                Spacer(Modifier.height(6.dp))
                Row(Modifier.fillMaxWidth(), Arrangement.SpaceEvenly, Alignment.CenterVertically) {
                    MediaButton(Icons.Rounded.SkipPrevious, 40.dp) { sendMedia("prev") }
                    MediaButton(if (m?.playing == true) Icons.Rounded.Pause else Icons.Rounded.PlayArrow, 54.dp) { sendMedia("toggle") }
                    MediaButton(Icons.Rounded.SkipNext, 40.dp) { sendMedia("next") }
                }
            }
        }
    }
}

@Composable
private fun Artwork(art: androidx.compose.ui.graphics.ImageBitmap?, size: Dp) {
    val shape = RoundedCornerShape(size * 0.14f)
    if (art != null) Image(art, null, Modifier.size(size).clip(shape), contentScale = ContentScale.Crop)
    else Box(Modifier.size(size).clip(shape).background(C.Fill), Alignment.Center) {
        Icon(Icons.Rounded.MusicNote, null, Modifier.size(size * 0.45f), C.Label3)
    }
}

@Composable
private fun TrackInfo(m: MediaState?) {
    Column {
        if (m?.has == true) {
            T(m.title.ifBlank { "Bilinmeyen parça" }, 19, weight = FontWeight.SemiBold, maxLines = 2)
            T(m.artist.ifBlank { m.app }, 15, color = C.Label2)
            if (m.artist.isNotBlank() && m.app.isNotBlank()) T(m.app, 12, color = C.Label3)
        } else {
            T("Çalan bir şey yok", 19, weight = FontWeight.SemiBold)
            T("PC'de bir medya başlatın", 15, color = C.Label2)
        }
    }
}

@Composable
private fun Timeline(m: MediaState?) {
    val now by produceState(0L, m) {
        while (true) { value = SystemClock.elapsedRealtime(); delay(500) }
    }
    val has = m?.has == true && m.dur > 0
    val pos = if (has) { now; m!!.positionNow() } else 0.0
    val dur = if (has) m!!.dur else 0.0
    Column {
        Box(Modifier.fillMaxWidth().height(5.dp).clip(CircleShape).background(Color(0x40FFFFFF))) {
            if (has) Box(Modifier.fillMaxHeight().fillMaxWidth((pos / dur).toFloat().coerceIn(0f, 1f)).background(Color.White))
        }
        Spacer(Modifier.height(4.dp))
        Row {
            T(if (has) fmtTime(pos) else "–:––", 11, Modifier.weight(1f), color = C.Label2)
            T(if (has) "-" + fmtTime(dur - pos) else "–:––", 11, color = C.Label2)
        }
    }
}

@Composable
private fun MediaButton(icon: ImageVector, size: Dp, onClick: () -> Unit) {
    Box(Modifier.size(size + 8.dp).clip(CircleShape).bounceClick(onClick = onClick), Alignment.Center) {
        Icon(icon, null, Modifier.size(size), Color.White)
    }
}

// --------------------------------------------------------------- mikser

@Composable
private fun Mixer(audio: AudioState) {
    EndpointCard("Çıkış", Icons.Rounded.Headphones, C.Blue, audio.out, "master", Icons.Rounded.VolumeUp, Icons.Rounded.VolumeOff)
    EndpointCard("Giriş", Icons.Rounded.Mic, C.Orange, audio.inp, "mic", Icons.Rounded.Mic, Icons.Rounded.MicOff)
    if (audio.sessions.isNotEmpty()) {
        GlassCard(Modifier.fillMaxWidth()) {
            Column(verticalArrangement = Arrangement.spacedBy(14.dp)) {
                SectionLabel("Uygulamalar")
                audio.sessions.forEach { s -> androidx.compose.runtime.key(s.id) { SessionRow(s) } }
            }
        }
    }
}

@Composable
private fun EndpointCard(
    title: String, badge: ImageVector, color: Color, ep: Endpoint, target: String, onIcon: ImageVector, offIcon: ImageVector,
) {
    var picking by remember { mutableStateOf(false) }
    GlassCard(Modifier.fillMaxWidth()) {
        Column {
            Row(
                Modifier.fillMaxWidth().clip(RoundedCornerShape(12.dp)).clickable { picking = true },
                verticalAlignment = Alignment.CenterVertically,
            ) {
                IconBadge(badge, color, 34.dp)
                Spacer(Modifier.width(10.dp))
                Column(Modifier.weight(1f)) {
                    SectionLabel(title)
                    T(ep.current?.name ?: "Aygıt yok", 15, weight = FontWeight.Medium)
                }
                Icon(Icons.Rounded.UnfoldMore, null, Modifier.size(22.dp), C.Label2)
            }
            Spacer(Modifier.height(12.dp))
            Row(verticalAlignment = Alignment.CenterVertically) {
                SyncedSlider(ep.vol, { sendVol(target, "", it) }, Modifier.weight(1f), icon = if (ep.mute) offIcon else onIcon, dimmed = ep.mute)
                Spacer(Modifier.width(10.dp))
                MuteButton(ep.mute, onIcon, offIcon, 44.dp) { sendMute(target, "", !ep.mute) }
            }
        }
    }
    if (picking) {
        Sheet({ picking = false }, "$title aygıtı", trailing = { TextAction("Kapat") { picking = false } }) {
            if (ep.devices.isEmpty()) T("Etkin aygıt bulunamadı", 15, color = C.Label2)
            ep.devices.forEachIndexed { i, d ->
                if (i > 0) Box(Modifier.fillMaxWidth().height(0.5.dp).background(C.Separator))
                Row(
                    Modifier.fillMaxWidth().clickable {
                        DeckClient.send(JSONObject().put("t", "setDevice").put("id", d.id))
                        picking = false
                    }.padding(vertical = 14.dp),
                    verticalAlignment = Alignment.CenterVertically,
                ) {
                    T(d.name, 16, Modifier.weight(1f), maxLines = 2)
                    if (d.def) Icon(Icons.Rounded.Check, null, Modifier.size(22.dp), C.Blue)
                }
            }
        }
    }
}

@Composable
internal fun MuteButton(muted: Boolean, onIcon: ImageVector, offIcon: ImageVector, size: Dp, onClick: () -> Unit) {
    Box(
        Modifier.size(size).clip(RoundedCornerShape(size * 0.32f)).background(if (muted) C.Red else C.Fill).bounceClick(onClick = onClick),
        Alignment.Center,
    ) { Icon(if (muted) offIcon else onIcon, null, Modifier.size(size * 0.5f), Color.White) }
}

@Composable
private fun SessionRow(s: Session) {
    Row(verticalAlignment = Alignment.CenterVertically) {
        if (s.icon.isBlank()) IconBadge(Icons.Rounded.NotificationsActive, C.Gray, 38.dp)
        else PcIcon(s.icon, Modifier.size(38.dp))
        Spacer(Modifier.width(12.dp))
        Column(Modifier.weight(1f)) {
            Row(verticalAlignment = Alignment.CenterVertically) {
                T(s.name, 14, Modifier.weight(1f), FontWeight.Medium)
                if (s.active) Box(Modifier.padding(end = 6.dp).size(6.dp).clip(CircleShape).background(C.Green))
                T("${(s.vol * 100).roundToInt()}%", 12, color = C.Label2)
            }
            Spacer(Modifier.height(6.dp))
            SyncedSlider(s.vol, { sendVol("session", s.id, it) }, Modifier.fillMaxWidth(), height = 26.dp, dimmed = s.mute)
        }
        Spacer(Modifier.width(10.dp))
        MuteButton(s.mute, Icons.Rounded.VolumeUp, Icons.Rounded.VolumeOff, 38.dp) { sendMute("session", s.id, !s.mute) }
    }
}
