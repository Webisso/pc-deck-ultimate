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
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.height
import androidx.compose.foundation.layout.heightIn
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.size
import androidx.compose.foundation.layout.width
import androidx.compose.foundation.lazy.LazyColumn
import androidx.compose.foundation.lazy.items
import androidx.compose.foundation.shape.CircleShape
import androidx.compose.foundation.shape.RoundedCornerShape
import androidx.compose.material.icons.Icons
import androidx.compose.material.icons.rounded.Apps
import androidx.compose.material.icons.rounded.Check
import androidx.compose.material3.Icon
import androidx.compose.material3.OutlinedTextField
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.draw.clip
import androidx.compose.ui.graphics.Brush
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.graphics.lerp
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.unit.dp
import com.webisso.webideck.data.AppEntry
import com.webisso.webideck.data.DeckAction
import com.webisso.webideck.data.DeckButton
import com.webisso.webideck.data.DeckStore
import com.webisso.webideck.data.Profile
import com.webisso.webideck.net.DeckClient

private val ActionTypes = listOf(
    "hotkey" to "Kısayol", "open" to "Uygulama", "web" to "Web", "media" to "Medya",
    "text" to "Metin", "system" to "Sistem", "cmd" to "Komut", "profile" to "Profil",
)
private val Modifiers = listOf("ctrl" to "Ctrl", "shift" to "Shift", "alt" to "Alt", "win" to "Win")
private val QuickKeys = listOf(
    "enter", "esc", "tab", "space", "backspace", "delete", "up", "down", "left", "right", "home", "end",
    "pageup", "pagedown", "printscreen", "f1", "f2", "f3", "f4", "f5", "f6", "f7", "f8", "f9", "f10", "f11", "f12",
)
private val MediaOps = listOf(
    "toggle" to "Oynat / Duraklat", "next" to "Sonraki", "prev" to "Önceki",
    "volup" to "Ses +", "voldown" to "Ses −", "mute" to "Sessiz",
)
private val SystemOps = listOf("lock" to "Kilitle", "sleep" to "Uyku", "monitoroff" to "Ekranı kapat")

@OptIn(ExperimentalLayoutApi::class)
@Composable
fun ButtonEditor(profile: Profile, key: String, initial: DeckButton?, onClose: () -> Unit) {
    val start = initial ?: DeckButton(action = DeckAction("hotkey"))
    var label by remember { mutableStateOf(start.label) }
    var iconType by remember { mutableStateOf(start.iconType) }
    var icon by remember { mutableStateOf(start.icon) }
    var color by remember { mutableStateOf(start.color) }
    var type by remember { mutableStateOf(start.action.type.takeIf { it != "none" } ?: "hotkey") }
    var a by remember { mutableStateOf(start.action.a) }
    var b by remember { mutableStateOf(start.action.b) }
    var pickingApp by remember { mutableStateOf(false) }

    // Web butonunda "site simgesi" seçiliyse simge adresi izler: PC o sitenin simgesini indirir.
    val shownIcon = if (type == "web" && iconType == "app") a.trim() else icon
    val current = DeckButton(label.trim(), iconType, shownIcon, color, DeckAction(type, a.trim(), b.trim()))
    fun save() {
        DeckStore.setButton(profile.id, key, current)
        onClose()
    }

    Sheet(onClose, "Buton", trailing = {
        TextAction("Vazgeç", onClick = onClose)
        TextAction("Kaydet", bold = true) { save() }
    }) {
        // Önizleme
        Box(Modifier.fillMaxWidth(), Alignment.Center) {
            val c = C.palette(color)
            val bg = if (iconType == "app") Brush.verticalGradient(listOf(Color(0x3DFFFFFF), Color(0x1FFFFFFF)))
            else Brush.verticalGradient(listOf(lerp(c, Color.White, 0.12f), lerp(c, Color.Black, 0.22f)))
            Column(
                Modifier.size(112.dp, 96.dp).clip(RoundedCornerShape(22.dp)).background(bg).padding(6.dp),
                Arrangement.Center, Alignment.CenterHorizontally,
            ) {
                DeckIcon(current, 36.dp)
                if (label.isNotBlank()) {
                    Spacer(Modifier.height(6.dp))
                    T(label, 12, weight = FontWeight.SemiBold)
                }
            }
        }
        Spacer(Modifier.height(14.dp))
        OutlinedTextField(label, { label = it.take(30) }, Modifier.fillMaxWidth(), singleLine = true, label = { Text("Etiket") })

        Header("Eylem")
        FlowRow(horizontalArrangement = Arrangement.spacedBy(8.dp), verticalArrangement = Arrangement.spacedBy(8.dp)) {
            ActionTypes.forEach { (id, name) ->
                Chip(name, type == id) {
                    if (type != id) { type = id; a = ""; b = "" }
                }
            }
        }
        Spacer(Modifier.height(12.dp))

        when (type) {
            "hotkey" -> {
                val parts = a.split('+').map { it.trim().lowercase() }.filter { it.isNotEmpty() }
                val mods = parts.filter { p -> Modifiers.any { it.first == p } }.toSet()
                val keyName = parts.lastOrNull { p -> Modifiers.none { it.first == p } } ?: ""
                fun build(m: Set<String>, k: String) {
                    a = (Modifiers.map { it.first }.filter { it in m } + listOfNotNull(k.takeIf { it.isNotBlank() })).joinToString("+")
                }
                FlowRow(horizontalArrangement = Arrangement.spacedBy(8.dp), verticalArrangement = Arrangement.spacedBy(8.dp)) {
                    Modifiers.forEach { (id, name) -> Chip(name, id in mods) { build(if (id in mods) mods - id else mods + id, keyName) } }
                }
                Spacer(Modifier.height(10.dp))
                OutlinedTextField(
                    keyName, { build(mods, it.trim().lowercase().replace("+", "plus")) }, Modifier.fillMaxWidth(), singleLine = true,
                    label = { Text("Tuş (ör. s, 5, f5, enter)") },
                )
                Spacer(Modifier.height(10.dp))
                FlowRow(horizontalArrangement = Arrangement.spacedBy(6.dp), verticalArrangement = Arrangement.spacedBy(6.dp)) {
                    QuickKeys.forEach { k -> Chip(k, keyName == k) { build(mods, k) } }
                }
                if (a.isNotBlank()) {
                    Spacer(Modifier.height(10.dp))
                    T("Gönderilecek: " + a.split('+').joinToString(" + ") { it.replaceFirstChar(Char::uppercase) }, 13, color = C.Label2, maxLines = 2)
                }
            }
            "open" -> {
                FilledAction("PC'deki uygulamalardan seç", Modifier.fillMaxWidth(), C.Gray) { pickingApp = true }
                Spacer(Modifier.height(10.dp))
                OutlinedTextField(a, { a = it }, Modifier.fillMaxWidth(), singleLine = true, label = { Text("Yol, dosya ya da program (ör. notepad.exe)") })
                Spacer(Modifier.height(10.dp))
                OutlinedTextField(b, { b = it }, Modifier.fillMaxWidth(), singleLine = true, label = { Text("Argümanlar (isteğe bağlı)") })
            }
            "web" -> OutlinedTextField(a, { a = it }, Modifier.fillMaxWidth(), singleLine = true, label = { Text("Adres (ör. youtube.com)") })
            "text" -> OutlinedTextField(a, { a = it }, Modifier.fillMaxWidth(), minLines = 2, maxLines = 5, label = { Text("Yazılacak metin") })
            "cmd" -> OutlinedTextField(a, { a = it }, Modifier.fillMaxWidth(), minLines = 2, maxLines = 5, label = { Text("Komut (cmd /c ile çalışır)") })
            "media" -> Options(MediaOps, a) { a = it }
            "system" -> Options(SystemOps, a) { a = it }
            "profile" -> Options(DeckStore.profiles.map { it.id to it.name }, a) { a = it }
        }

        Header("Simge")
        FlowRow(horizontalArrangement = Arrangement.spacedBy(8.dp), verticalArrangement = Arrangement.spacedBy(8.dp)) {
            Chip("Sembol", iconType == "sym") { if (iconType != "sym") { iconType = "sym"; icon = "bolt" } }
            Chip("Emoji / metin", iconType == "emoji") { if (iconType != "emoji") { iconType = "emoji"; icon = "🚀" } }
            if (type == "web") Chip("Site simgesi", iconType == "app") { iconType = "app"; icon = a.trim() }
            else if (iconType == "app") Chip("Uygulama simgesi", true) {}
        }
        Spacer(Modifier.height(12.dp))
        when (iconType) {
            "sym" -> FlowRow(horizontalArrangement = Arrangement.spacedBy(8.dp), verticalArrangement = Arrangement.spacedBy(8.dp)) {
                Symbols.all.forEach { (name, vec) ->
                    val sel = icon == name
                    Box(
                        Modifier.size(44.dp).clip(RoundedCornerShape(12.dp)).background(if (sel) Color.White else C.Fill).clickable { icon = name },
                        Alignment.Center,
                    ) { Icon(vec, null, Modifier.size(24.dp), if (sel) Color.Black else Color.White) }
                }
            }
            "emoji" -> OutlinedTextField(icon, { icon = it.take(4) }, Modifier.fillMaxWidth(), singleLine = true, label = { Text("Emoji ya da 1-2 harf") })
        }

        if (iconType != "app") {
            Header("Renk")
            FlowRow(horizontalArrangement = Arrangement.spacedBy(10.dp), verticalArrangement = Arrangement.spacedBy(10.dp)) {
                C.Palette.forEachIndexed { i, c ->
                    Box(
                        Modifier.size(38.dp).clip(CircleShape).background(c)
                            .then(if (color == i) Modifier.border(3.dp, Color.White, CircleShape) else Modifier)
                            .clickable { color = i },
                        Alignment.Center,
                    ) { if (color == i) Icon(Icons.Rounded.Check, null, Modifier.size(18.dp), Color.White) }
                }
            }
        }

        Spacer(Modifier.height(22.dp))
        Row(horizontalArrangement = Arrangement.spacedBy(10.dp)) {
            if (initial != null) {
                FilledAction("Butonu sil", Modifier.weight(1f), Color(0x33FF453A)) {
                    DeckStore.setButton(profile.id, key, null)
                    onClose()
                }
            }
            FilledAction("Kaydet", Modifier.weight(1f)) { save() }
        }
    }

    if (pickingApp) {
        AppPicker({ pickingApp = false }) { app ->
            a = app.path
            b = ""
            if (label.isBlank()) label = app.name.take(30)
            iconType = "app"
            icon = app.path
            pickingApp = false
        }
    }
}

@Composable
private fun Header(text: String) {
    Spacer(Modifier.height(20.dp))
    SectionLabel(text)
    Spacer(Modifier.height(10.dp))
}

@OptIn(ExperimentalLayoutApi::class)
@Composable
private fun Options(options: List<Pair<String, String>>, selected: String, onPick: (String) -> Unit) {
    FlowRow(horizontalArrangement = Arrangement.spacedBy(8.dp), verticalArrangement = Arrangement.spacedBy(8.dp)) {
        options.forEach { (id, name) -> Chip(name, selected == id) { onPick(id) } }
    }
}

@Composable
private fun AppPicker(onDismiss: () -> Unit, onPick: (AppEntry) -> Unit) {
    var query by remember { mutableStateOf("") }
    LaunchedEffect(DeckClient.status) { DeckClient.requestApps() }
    val apps = DeckClient.apps
    val filtered = remember(apps, query) {
        if (query.isBlank()) apps else apps.filter { it.name.contains(query.trim(), ignoreCase = true) }
    }
    Sheet(onDismiss, "Uygulama seç", trailing = { TextAction("Kapat", onClick = onDismiss) }, scroll = false) {
        OutlinedTextField(query, { query = it }, Modifier.fillMaxWidth(), singleLine = true, label = { Text("Ara") })
        Spacer(Modifier.height(8.dp))
        when {
            !DeckClient.connected -> T("Uygulama listesi için PC'ye bağlı olmalısınız.", 14, Modifier.padding(vertical = 16.dp), color = C.Label2, maxLines = 2)
            apps.isEmpty() -> T("Uygulamalar yükleniyor…", 14, Modifier.padding(vertical = 16.dp), color = C.Label2)
            else -> LazyColumn(Modifier.fillMaxWidth().heightIn(max = 460.dp)) {
                items(filtered, key = { it.path }) { app ->
                    Row(
                        Modifier.fillMaxWidth().clickable { onPick(app) }.padding(vertical = 9.dp),
                        verticalAlignment = Alignment.CenterVertically,
                    ) {
                        PcIcon(app.path, Modifier.size(36.dp), Icons.Rounded.Apps)
                        Spacer(Modifier.width(12.dp))
                        T(app.name, 15, Modifier.weight(1f))
                    }
                }
            }
        }
    }
}
