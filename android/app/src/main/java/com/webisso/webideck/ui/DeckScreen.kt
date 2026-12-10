package com.webisso.webideck.ui

import androidx.compose.foundation.background
import androidx.compose.foundation.border
import androidx.compose.foundation.horizontalScroll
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
import androidx.compose.material.icons.Icons
import androidx.compose.material.icons.rounded.Add
import androidx.compose.material.icons.rounded.Delete
import androidx.compose.material.icons.rounded.Edit
import androidx.compose.material.icons.rounded.Remove
import androidx.compose.material3.Icon
import androidx.compose.material3.OutlinedTextField
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.runtime.getValue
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
import androidx.compose.ui.graphics.vector.ImageVector
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.text.style.TextAlign
import androidx.compose.ui.unit.Dp
import androidx.compose.ui.unit.TextUnit
import androidx.compose.ui.unit.TextUnitType
import androidx.compose.ui.unit.dp
import androidx.compose.ui.unit.min
import androidx.compose.ui.zIndex
import com.webisso.webideck.data.DeckButton
import com.webisso.webideck.data.DeckStore
import com.webisso.webideck.data.Profile
import com.webisso.webideck.net.DeckClient
import org.json.JSONObject

private fun run(b: DeckButton) {
    val a = b.action
    when (a.type) {
        "none" -> {}
        "profile" -> DeckStore.select(a.a)
        else -> DeckClient.send(
            JSONObject().put("t", "action").put("a", JSONObject().put("type", a.type).put("a", a.a).put("b", a.b)),
        )
    }
}

@Composable
fun DeckScreen() {
    val profile = DeckStore.current ?: return
    var editing by rememberSaveable { mutableStateOf(false) }
    var editKey by remember { mutableStateOf<String?>(null) }
    var renaming by remember { mutableStateOf(false) }
    var confirmDelete by remember { mutableStateOf(false) }

    Column(Modifier.fillMaxSize(), verticalArrangement = Arrangement.spacedBy(10.dp)) {
        Row(verticalAlignment = Alignment.CenterVertically) {
            Row(
                Modifier.weight(1f).clip(CircleShape).horizontalScroll(rememberScrollState()),
                horizontalArrangement = Arrangement.spacedBy(8.dp),
            ) {
                DeckStore.profiles.forEach { p -> Chip(p.name, p.id == profile.id) { DeckStore.select(p.id) } }
                if (editing) Chip("", false, icon = Icons.Rounded.Add) { DeckStore.add("Profil ${DeckStore.profiles.size + 1}") }
            }
            Spacer(Modifier.width(8.dp))
            Chip(if (editing) "Bitti" else "Düzenle", editing) { editing = !editing }
        }

        if (editing) {
            Row(
                Modifier.fillMaxWidth().horizontalScroll(rememberScrollState()),
                verticalAlignment = Alignment.CenterVertically, horizontalArrangement = Arrangement.spacedBy(10.dp),
            ) {
                Stepper("Satır", profile.rows, 1..6) { DeckStore.update(profile.copy(rows = it)) }
                Stepper("Sütun", profile.cols, 1..8) { DeckStore.update(profile.copy(cols = it)) }
                Chip("Yeniden adlandır", false, icon = Icons.Rounded.Edit) { renaming = true }
                if (DeckStore.profiles.size > 1) Chip("Profili sil", false, icon = Icons.Rounded.Delete) { confirmDelete = true }
            }
        }

        val gap = 10.dp
        val drag = remember { DragState() }
        val dropKey = drag.target
        Column(Modifier.weight(1f).fillMaxWidth(), verticalArrangement = Arrangement.spacedBy(gap)) {
            repeat(profile.rows) { r ->
                // Sürüklenen butonun satırı diğer satırların üstünde çizilir.
                Row(
                    Modifier.weight(1f).fillMaxWidth().zIndex(if (drag.key?.startsWith("$r,") == true) 1f else 0f),
                    horizontalArrangement = Arrangement.spacedBy(gap),
                ) {
                    repeat(profile.cols) { c ->
                        val key = "$r,$c"
                        DeckCell(
                            profile.buttons[key], editing, Modifier.weight(1f).fillMaxHeight().dragItem(drag, key),
                            highlight = dropKey == key,
                            drag = Modifier.dragHandle(drag, key, editing && profile.buttons[key] != null) { from, to ->
                                DeckStore.moveButton(profile.id, from, to)
                            },
                        ) {
                            val b = profile.buttons[key]
                            if (editing || b == null) { editing = true; editKey = key } else run(b)
                        }
                    }
                }
            }
        }
    }

    editKey?.let { key ->
        ButtonEditor(profile, key, profile.buttons[key]) { editKey = null }
    }
    if (renaming) RenameSheet(profile) { renaming = false }
    if (confirmDelete) {
        Sheet({ confirmDelete = false }, "Profili sil") {
            T("\"${profile.name}\" profili ve içindeki tüm butonlar silinecek.", 15, color = C.Label2, maxLines = 3)
            Spacer(Modifier.height(18.dp))
            Row(horizontalArrangement = Arrangement.spacedBy(10.dp)) {
                FilledAction("Vazgeç", Modifier.weight(1f), C.Gray) { confirmDelete = false }
                FilledAction("Sil", Modifier.weight(1f), C.Red) { DeckStore.delete(profile.id); confirmDelete = false }
            }
        }
    }
}

@Composable
private fun DeckCell(
    button: DeckButton?, editing: Boolean, modifier: Modifier,
    highlight: Boolean = false, drag: Modifier = Modifier, onClick: () -> Unit,
) {
    val shape = RoundedCornerShape(22.dp)
    if (button == null) {
        Box(
            modifier.clip(shape).background(Color(if (editing) 0x1AFFFFFF else 0x0DFFFFFF))
                .then(
                    if (highlight) Modifier.border(2.5.dp, Color.White, shape)
                    else if (editing) Modifier.border(1.dp, Color(0x40FFFFFF), shape) else Modifier,
                )
                .bounceClick(enabled = editing, onClick = onClick),
            Alignment.Center,
        ) { if (editing) Icon(Icons.Rounded.Add, null, Modifier.size(26.dp), C.Label2) }
        return
    }
    val color = C.palette(button.color)
    val bg = if (button.iconType == "app") Brush.verticalGradient(listOf(Color(0x3DFFFFFF), Color(0x1FFFFFFF)))
    else Brush.verticalGradient(listOf(lerp(color, Color.White, 0.12f), lerp(color, Color.Black, 0.22f)))
    BoxWithConstraints(
        modifier.clip(shape).background(bg)
            .then(if (highlight) Modifier.border(2.5.dp, Color.White, shape) else Modifier)
            .bounceClick(onClick = onClick).then(drag),
        Alignment.Center,
    ) {
        val compact = maxHeight < 76.dp
        val iconSize = (min(maxWidth, maxHeight) * if (compact) 0.5f else 0.4f).coerceIn(20.dp, 64.dp)
        Column(Modifier.padding(6.dp), horizontalAlignment = Alignment.CenterHorizontally) {
            DeckIcon(button, iconSize)
            if (button.label.isNotBlank() && !compact) {
                Spacer(Modifier.height(6.dp))
                T(button.label, 12, weight = FontWeight.SemiBold, maxLines = 2, align = TextAlign.Center)
            }
        }
        if (editing) {
            Box(
                Modifier.align(Alignment.TopEnd).padding(6.dp).size(22.dp).clip(CircleShape).background(Color(0x99000000)),
                Alignment.Center,
            ) { Icon(Icons.Rounded.Edit, null, Modifier.size(13.dp), Color.White) }
        }
    }
}

@Composable
fun DeckIcon(button: DeckButton, size: Dp) {
    when (button.iconType) {
        "app" -> PcIcon(button.icon, Modifier.size(size * 1.15f))
        "emoji" -> Text(button.icon, fontSize = TextUnit(size.value * 0.8f, TextUnitType.Sp), maxLines = 1, color = Color.White)
        else -> Icon(Symbols[button.icon], null, Modifier.size(size), Color.White)
    }
}

@Composable
private fun Stepper(label: String, value: Int, range: IntRange, onChange: (Int) -> Unit) {
    Row(
        Modifier.clip(CircleShape).background(C.Fill).padding(horizontal = 6.dp, vertical = 4.dp),
        verticalAlignment = Alignment.CenterVertically,
    ) {
        StepButton(Icons.Rounded.Remove, value > range.first) { onChange(value - 1) }
        T("$label  $value", 14, Modifier.padding(horizontal = 8.dp), FontWeight.Medium)
        StepButton(Icons.Rounded.Add, value < range.last) { onChange(value + 1) }
    }
}

@Composable
private fun StepButton(icon: ImageVector, enabled: Boolean, onClick: () -> Unit) {
    Box(Modifier.size(28.dp).clip(CircleShape).background(Color(0x33FFFFFF)).bounceClick(enabled, onClick = onClick), Alignment.Center) {
        Icon(icon, null, Modifier.size(18.dp), if (enabled) Color.White else C.Label3)
    }
}

@Composable
private fun RenameSheet(profile: Profile, onDismiss: () -> Unit) {
    var name by remember { mutableStateOf(profile.name) }
    Sheet(onDismiss, "Profil adı") {
        OutlinedTextField(name, { name = it.take(24) }, Modifier.fillMaxWidth(), singleLine = true)
        Spacer(Modifier.height(16.dp))
        FilledAction("Kaydet", Modifier.fillMaxWidth()) {
            if (name.isNotBlank()) DeckStore.update(profile.copy(name = name.trim()))
            onDismiss()
        }
    }
}
