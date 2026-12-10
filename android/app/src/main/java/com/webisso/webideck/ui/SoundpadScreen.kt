package com.webisso.webideck.ui

import androidx.compose.foundation.background
import androidx.compose.foundation.border
import androidx.compose.foundation.clickable
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.ExperimentalLayoutApi
import androidx.compose.foundation.layout.FlowRow
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.Spacer
import androidx.compose.foundation.layout.aspectRatio
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.height
import androidx.compose.foundation.layout.heightIn
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.size
import androidx.compose.foundation.layout.width
import androidx.compose.foundation.lazy.LazyColumn
import androidx.compose.foundation.lazy.grid.GridCells
import androidx.compose.foundation.lazy.grid.LazyVerticalGrid
import androidx.compose.foundation.lazy.grid.items
import androidx.compose.foundation.lazy.items
import androidx.compose.foundation.shape.CircleShape
import androidx.compose.foundation.shape.RoundedCornerShape
import androidx.compose.material.icons.Icons
import androidx.compose.material.icons.rounded.Add
import androidx.compose.material.icons.rounded.ArrowUpward
import androidx.compose.material.icons.rounded.Check
import androidx.compose.material.icons.rounded.Edit
import androidx.compose.material.icons.rounded.Folder
import androidx.compose.material.icons.rounded.GraphicEq
import androidx.compose.material.icons.rounded.MusicNote
import androidx.compose.material.icons.rounded.Stop
import androidx.compose.material.icons.rounded.Tune
import androidx.compose.material.icons.rounded.VolumeUp
import androidx.compose.material3.Icon
import androidx.compose.material3.OutlinedTextField
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableFloatStateOf
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.saveable.rememberSaveable
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.draw.clip
import androidx.compose.ui.graphics.Brush
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.graphics.lerp
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.text.style.TextAlign
import androidx.compose.ui.unit.dp
import com.webisso.webideck.data.Sound
import com.webisso.webideck.data.SoundStore
import com.webisso.webideck.net.DeckClient
import kotlin.math.roundToInt

@Composable
fun SoundpadScreen() {
    var editing by rememberSaveable { mutableStateOf(false) }
    var editSound by remember { mutableStateOf<Sound?>(null) }
    var adding by remember { mutableStateOf(false) }
    var settings by remember { mutableStateOf(false) }
    val sounds = SoundStore.sounds
    val drag = remember { DragState() }
    val dropId = drag.target

    Column(Modifier.fillMaxSize(), verticalArrangement = Arrangement.spacedBy(10.dp)) {
        Row(verticalAlignment = Alignment.CenterVertically, horizontalArrangement = Arrangement.spacedBy(8.dp)) {
            T("Soundpad", 22, Modifier.weight(1f).padding(start = 6.dp), FontWeight.Bold)
            Chip("", false, icon = Icons.Rounded.Stop) { DeckClient.stopSounds() }
            Chip("", false, icon = Icons.Rounded.Tune) { settings = true }
            Chip(if (editing) "Bitti" else "Düzenle", editing) { editing = !editing }
        }
        if (DeckClient.spError.isNotBlank()) T(DeckClient.spError, 13, Modifier.padding(horizontal = 6.dp), color = C.Red, maxLines = 2)
        else if (!DeckClient.connected) T("PC'ye bağlı değil — sesler çalınamaz", 13, Modifier.padding(horizontal = 6.dp), color = C.Orange)

        if (sounds.isEmpty() && !editing) {
            Box(Modifier.fillMaxSize(), Alignment.Center) {
                Column(horizontalAlignment = Alignment.CenterHorizontally) {
                    Icon(Icons.Rounded.GraphicEq, null, Modifier.size(44.dp), C.Label3)
                    Spacer(Modifier.height(12.dp))
                    T("Henüz ses yok", 20, weight = FontWeight.SemiBold)
                    Spacer(Modifier.height(6.dp))
                    T("PC'deki bir ses dosyasını seçerek başlayın", 14, color = C.Label2, maxLines = 2)
                    Spacer(Modifier.height(18.dp))
                    Chip("Ses ekle", true, icon = Icons.Rounded.Add) { adding = true }
                }
            }
        } else {
            LazyVerticalGrid(
                GridCells.Adaptive(104.dp), Modifier.fillMaxSize().clip(RoundedCornerShape(22.dp)),
                verticalArrangement = Arrangement.spacedBy(10.dp), horizontalArrangement = Arrangement.spacedBy(10.dp),
            ) {
                items(sounds, key = { it.id }) { s ->
                    Pad(
                        s, editing, Modifier.dragItem(drag, s.id), highlight = dropId == s.id,
                        drag = Modifier.dragHandle(drag, s.id, editing) { from, to -> SoundStore.move(from, to) },
                    ) { if (editing) editSound = s else DeckClient.playSound(s.path, s.vol) }
                }
                if (editing) item(key = "add") {
                    val shape = RoundedCornerShape(22.dp)
                    Box(
                        Modifier.aspectRatio(1.2f).clip(shape).background(Color(0x1AFFFFFF)).border(1.dp, Color(0x40FFFFFF), shape)
                            .bounceClick { adding = true },
                        Alignment.Center,
                    ) { Icon(Icons.Rounded.Add, null, Modifier.size(28.dp), C.Label2) }
                }
            }
        }
    }

    if (adding) {
        FileBrowser({ adding = false }) { path, name ->
            adding = false
            val s = Sound(name = name.substringBeforeLast('.').take(30), path = path, color = sounds.size)
            SoundStore.put(s)
            editSound = s
        }
    }
    editSound?.let { s -> SoundEditor(s) { editSound = null } }
    if (settings) SoundpadSettings { settings = false }
}

@Composable
private fun Pad(
    s: Sound, editing: Boolean, modifier: Modifier = Modifier,
    highlight: Boolean = false, drag: Modifier = Modifier, onClick: () -> Unit,
) {
    val shape = RoundedCornerShape(22.dp)
    val color = C.palette(s.color)
    Box(
        modifier.aspectRatio(1.2f).clip(shape)
            .background(Brush.verticalGradient(listOf(lerp(color, Color.White, 0.12f), lerp(color, Color.Black, 0.22f))))
            .then(if (highlight) Modifier.border(2.5.dp, Color.White, shape) else Modifier)
            .bounceClick(onClick = onClick).then(drag),
        Alignment.Center,
    ) {
        Column(Modifier.padding(8.dp), horizontalAlignment = Alignment.CenterHorizontally) {
            Icon(Icons.Rounded.GraphicEq, null, Modifier.size(30.dp), Color.White)
            Spacer(Modifier.height(6.dp))
            T(s.name, 12, weight = FontWeight.SemiBold, maxLines = 2, align = TextAlign.Center)
        }
        if (editing) {
            Box(Modifier.align(Alignment.TopEnd).padding(6.dp).size(22.dp).clip(CircleShape).background(Color(0x99000000)), Alignment.Center) {
                Icon(Icons.Rounded.Edit, null, Modifier.size(13.dp), Color.White)
            }
        }
    }
}

@OptIn(ExperimentalLayoutApi::class)
@Composable
private fun SoundEditor(initial: Sound, onClose: () -> Unit) {
    var name by remember { mutableStateOf(initial.name) }
    var path by remember { mutableStateOf(initial.path) }
    var vol by remember { mutableFloatStateOf(initial.vol) }
    var color by remember { mutableStateOf(initial.color) }
    var browsing by remember { mutableStateOf(false) }
    fun save() {
        SoundStore.put(initial.copy(name = name.trim().ifBlank { "Ses" }, path = path, vol = vol, color = color))
        onClose()
    }

    Sheet(onClose, "Ses", trailing = {
        TextAction("Vazgeç", onClick = onClose)
        TextAction("Kaydet", bold = true) { save() }
    }) {
        OutlinedTextField(name, { name = it.take(30) }, Modifier.fillMaxWidth(), singleLine = true, label = { Text("Ad") })

        Spacer(Modifier.height(18.dp))
        SectionLabel("Dosya (PC)")
        Spacer(Modifier.height(8.dp))
        Row(
            Modifier.fillMaxWidth().clip(RoundedCornerShape(14.dp)).background(C.Fill).clickable { browsing = true }.padding(14.dp),
            verticalAlignment = Alignment.CenterVertically,
        ) {
            Icon(Icons.Rounded.MusicNote, null, Modifier.size(20.dp), C.Label2)
            Spacer(Modifier.width(10.dp))
            T(path, 13, Modifier.weight(1f), color = C.Label2, maxLines = 3)
            T("Değiştir", 14, color = C.Blue)
        }

        Spacer(Modifier.height(18.dp))
        Row {
            SectionLabel("Ses düzeyi", Modifier.weight(1f))
            T("${(vol * 100).roundToInt()}%", 13, color = C.Label2)
        }
        Spacer(Modifier.height(8.dp))
        IosSlider(vol, { vol = it }, Modifier.fillMaxWidth(), icon = Icons.Rounded.VolumeUp)

        Spacer(Modifier.height(18.dp))
        SectionLabel("Renk")
        Spacer(Modifier.height(10.dp))
        FlowRow(horizontalArrangement = Arrangement.spacedBy(10.dp), verticalArrangement = Arrangement.spacedBy(10.dp)) {
            C.Palette.forEachIndexed { i, c ->
                val sel = color.mod(C.Palette.size) == i
                Box(
                    Modifier.size(38.dp).clip(CircleShape).background(c)
                        .then(if (sel) Modifier.border(3.dp, Color.White, CircleShape) else Modifier).clickable { color = i },
                    Alignment.Center,
                ) { if (sel) Icon(Icons.Rounded.Check, null, Modifier.size(18.dp), Color.White) }
            }
        }

        Spacer(Modifier.height(22.dp))
        Row(horizontalArrangement = Arrangement.spacedBy(10.dp)) {
            FilledAction("Dene", Modifier.weight(1f), C.Gray) { DeckClient.playSound(path, vol) }
            FilledAction("Sil", Modifier.weight(1f), Color(0x33FF453A)) { SoundStore.delete(initial.id); onClose() }
            FilledAction("Kaydet", Modifier.weight(1f)) { save() }
        }
    }
    if (browsing) FileBrowser({ browsing = false }) { p, _ -> path = p; browsing = false }
}

/** PC dosya gezgini: klasörlerde gezilir, bir ses dosyasına dokununca seçilir. */
@Composable
private fun FileBrowser(onDismiss: () -> Unit, onPick: (path: String, name: String) -> Unit) {
    LaunchedEffect(DeckClient.status) { DeckClient.ls(DeckClient.dir?.path ?: "") }
    val d = DeckClient.dir
    Sheet(onDismiss, "Ses dosyası seç", trailing = { TextAction("Kapat", onClick = onDismiss) }, scroll = false) {
        when {
            !DeckClient.connected -> T("Dosyalara göz atmak için PC'ye bağlı olmalısınız.", 14, Modifier.padding(vertical = 16.dp), color = C.Label2, maxLines = 2)
            d == null -> T("Yükleniyor…", 14, Modifier.padding(vertical = 16.dp), color = C.Label2)
            else -> {
                T(d.path.ifBlank { "Bu bilgisayar" }, 13, color = C.Label2, maxLines = 2)
                if (d.error.isNotBlank()) T(d.error, 13, Modifier.padding(top = 6.dp), color = C.Red, maxLines = 3)
                Spacer(Modifier.height(6.dp))
                LazyColumn(Modifier.fillMaxWidth().heightIn(max = 460.dp)) {
                    if (d.path.isNotBlank()) item(key = "..") {
                        BrowserRow(Icons.Rounded.ArrowUpward, C.Label2, "Üst klasör") { DeckClient.ls(d.parent) }
                    }
                    items(d.dirs, key = { "d" + it.path }) { e -> BrowserRow(Icons.Rounded.Folder, C.Blue, e.name) { DeckClient.ls(e.path) } }
                    items(d.files, key = { "f" + it.path }) { e -> BrowserRow(Icons.Rounded.MusicNote, C.Pink, e.name) { onPick(e.path, e.name) } }
                    if (d.path.isNotBlank() && d.dirs.isEmpty() && d.files.isEmpty() && d.error.isBlank()) item(key = "empty") {
                        T("Bu klasörde ses dosyası yok", 14, Modifier.padding(vertical = 14.dp), color = C.Label3)
                    }
                }
            }
        }
    }
}

@Composable
private fun BrowserRow(icon: androidx.compose.ui.graphics.vector.ImageVector, tint: Color, name: String, onClick: () -> Unit) {
    Row(Modifier.fillMaxWidth().clickable(onClick = onClick).padding(vertical = 12.dp), verticalAlignment = Alignment.CenterVertically) {
        Icon(icon, null, Modifier.size(24.dp), tint)
        Spacer(Modifier.width(12.dp))
        T(name, 15, Modifier.weight(1f))
    }
}

@Composable
private fun SoundpadSettings(onDismiss: () -> Unit) {
    val devices = DeckClient.audio?.out?.devices ?: emptyList()
    Sheet(onDismiss, "Soundpad ayarları", trailing = { TextAction("Kapat", onClick = onDismiss) }) {
        Row {
            SectionLabel("Genel ses düzeyi", Modifier.weight(1f))
            T("${(DeckClient.spVol * 100).roundToInt()}%", 13, color = C.Label2)
        }
        Spacer(Modifier.height(8.dp))
        SyncedSlider(DeckClient.spVol, { DeckClient.setSoundpad(vol = it) }, Modifier.fillMaxWidth(), icon = Icons.Rounded.VolumeUp)

        Spacer(Modifier.height(20.dp))
        SectionLabel("Mikrofona giden aygıt")
        Spacer(Modifier.height(4.dp))
        T(
            "Sesin mikrofondan duyulması için bir sanal kablo seçin (ör. Voicemeeter Input veya CABLE Input). " +
                "Discord/oyun tarafında mikrofon olarak o kablonun çıkışını (Voicemeeter Out / CABLE Output) kullanın.",
            13, color = C.Label2, maxLines = 6,
        )
        Spacer(Modifier.height(6.dp))
        DeviceRow("Yok (yalnızca hoparlör)", DeckClient.spDevice.isBlank()) { DeckClient.setSoundpad(device = "") }
        devices.forEach { dev ->
            Box(Modifier.fillMaxWidth().height(0.5.dp).background(C.Separator))
            DeviceRow(dev.name, DeckClient.spDevice == dev.id) { DeckClient.setSoundpad(device = dev.id) }
        }

        Spacer(Modifier.height(16.dp))
        Row(
            Modifier.fillMaxWidth().clip(RoundedCornerShape(14.dp)).background(C.Fill)
                .clickable { DeckClient.setSoundpad(monitor = !DeckClient.spMonitor) }.padding(14.dp),
            verticalAlignment = Alignment.CenterVertically,
        ) {
            Column(Modifier.weight(1f)) {
                T("Kendim de duyayım", 15, weight = FontWeight.Medium)
                T("Ses aynı anda varsayılan hoparlörden de çalar", 12, color = C.Label2, maxLines = 2)
            }
            Box(
                Modifier.size(26.dp).clip(CircleShape).background(if (DeckClient.spMonitor) C.Green else Color(0x33FFFFFF)),
                Alignment.Center,
            ) { if (DeckClient.spMonitor) Icon(Icons.Rounded.Check, null, Modifier.size(17.dp), Color.White) }
        }
    }
}

@Composable
private fun DeviceRow(name: String, selected: Boolean, onClick: () -> Unit) {
    Row(Modifier.fillMaxWidth().clickable(onClick = onClick).padding(vertical = 13.dp), verticalAlignment = Alignment.CenterVertically) {
        T(name, 15, Modifier.weight(1f), maxLines = 2)
        if (selected) Icon(Icons.Rounded.Check, null, Modifier.size(22.dp), C.Blue)
    }
}
