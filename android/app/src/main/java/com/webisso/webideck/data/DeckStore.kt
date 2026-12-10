package com.webisso.webideck.data

import android.content.Context
import android.content.SharedPreferences
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.setValue
import com.webisso.webideck.net.DeckClient
import org.json.JSONArray
import org.json.JSONObject
import java.io.File
import java.util.UUID
import java.util.concurrent.Executors

/**
 * Eylem türleri: hotkey (a = "ctrl+shift+s"), open (a = yol / shell:AppsFolder\.., b = argümanlar),
 * web (a = url), text (a = metin), cmd (a = komut), media (a = toggle|next|prev|volup|voldown|mute),
 * system (a = lock|sleep|monitoroff), profile (a = profil kimliği; telefonda çalışır), none.
 */
data class DeckAction(val type: String = "none", val a: String = "", val b: String = "")

/** iconType: "sym" (Symbols.kt içindeki ad), "emoji" (metin), "app" (PC'deki yol; simge PC'den alınır). */
data class DeckButton(
    val label: String = "",
    val iconType: String = "sym",
    val icon: String = "bolt",
    val color: Int = 0,
    val action: DeckAction = DeckAction(),
)

/** buttons anahtarı "satır,sütun". Izgara küçültülünce dışarıda kalan butonlar silinmez, gizlenir. */
data class Profile(
    val id: String = UUID.randomUUID().toString(),
    val name: String,
    val rows: Int,
    val cols: Int,
    val buttons: Map<String, DeckButton> = emptyMap(),
)

object DeckStore {
    var profiles by mutableStateOf(listOf<Profile>()); private set
    var currentId by mutableStateOf(""); private set

    val current: Profile? get() = profiles.firstOrNull { it.id == currentId } ?: profiles.firstOrNull()

    private lateinit var file: File
    private lateinit var prefs: SharedPreferences
    private val io = Executors.newSingleThreadExecutor()

    /**
     * PC'ye henüz gönderilememiş yerel değişiklik var. Bağlanınca: dirty ise telefon PC'ye yazar,
     * değilse PC'deki kopya alınır. Eşitleme öncesi sürümden kalan veriler dirty sayılır.
     */
    private var dirty: Boolean
        get() = prefs.getBoolean("dirty_deck", false)
        set(v) = prefs.edit().putBoolean("dirty_deck", v).apply()

    fun init(ctx: Context) {
        file = File(ctx.filesDir, "profiles.json")
        prefs = ctx.getSharedPreferences("sync", Context.MODE_PRIVATE)
        if (!prefs.contains("dirty_deck")) {
            // Eşitleme öncesi sürümden kalan veri: ilk eşitlemede PC'dekiyle birleştirilir.
            dirty = file.exists()
            prefs.edit().putBoolean("merge_deck", file.exists()).apply()
        }
        val loaded = runCatching { load(file.readText()) }.getOrNull()
        if (loaded != null && loaded.first.isNotEmpty()) {
            profiles = loaded.first
            currentId = loaded.second
        } else {
            profiles = defaults()
            currentId = profiles.first().id
            save()
        }
    }

    fun select(id: String) {
        if (id != currentId && profiles.any { it.id == id }) { currentId = id; save() }
    }

    fun update(p: Profile) {
        profiles = profiles.map { if (it.id == p.id) p else it }
        save()
    }

    fun setButton(profileId: String, key: String, button: DeckButton?) {
        val p = profiles.firstOrNull { it.id == profileId } ?: return
        update(p.copy(buttons = if (button == null) p.buttons - key else p.buttons + (key to button)))
    }

    /** Butonu başka bir hücreye taşır; hedef doluysa ikisi yer değiştirir. */
    fun moveButton(profileId: String, from: String, to: String) {
        val p = profiles.firstOrNull { it.id == profileId } ?: return
        val a = p.buttons[from] ?: return
        if (from == to) return
        val b = p.buttons[to]
        var moved = p.buttons - from - to + (to to a)
        if (b != null) moved = moved + (from to b)
        update(p.copy(buttons = moved))
    }

    fun add(name: String): Profile {
        val p = Profile(name = name, rows = 3, cols = 4)
        profiles = profiles + p
        currentId = p.id
        save()
        return p
    }

    fun delete(id: String) {
        if (profiles.size <= 1) return
        profiles = profiles.filter { it.id != id }
        if (currentId == id) currentId = profiles.first().id
        save()
    }

    /** PC'den gelen eşitleme: PC'de veri yoksa ya da yerelde gönderilmemiş değişiklik varsa telefon yazar. */
    fun onSync(remote: String?) {
        if (prefs.getBoolean("merge_deck", false)) {
            // İlk eşitleme: PC'de oluşturulmuş profilleri kaybetmeden telefondakilerle birleştir.
            val pc = remote?.let { runCatching { load(it) }.getOrNull() }?.first.orEmpty()
            val extra = pc.filter { p -> profiles.none { it.id == p.id } }
            if (extra.isNotEmpty()) {
                profiles = profiles + extra
                val text = toJson()
                io.execute { runCatching { file.writeText(text) } }
            }
            prefs.edit().putBoolean("merge_deck", false).apply()
            dirty = true
        }
        if (remote == null || dirty) { dirty = !DeckClient.pushSync("deck", toJson()); return }
        val loaded = runCatching { load(remote) }.getOrNull() ?: return
        if (loaded.first.isEmpty()) { dirty = !DeckClient.pushSync("deck", toJson()); return }
        profiles = loaded.first
        currentId = loaded.second.takeIf { id -> profiles.any { it.id == id } } ?: profiles.first().id
        val text = toJson()
        io.execute { runCatching { file.writeText(text) } }
    }

    private fun save() {
        val root = toJson()
        io.execute { runCatching { file.writeText(root) } }
        if (!DeckClient.pushSync("deck", root)) dirty = true
    }

    private fun toJson(): String {
        val root = JSONObject().put("current", currentId).put("profiles", JSONArray().apply {
            profiles.forEach { p ->
                put(JSONObject().put("id", p.id).put("name", p.name).put("rows", p.rows).put("cols", p.cols)
                    .put("buttons", JSONObject().apply {
                        p.buttons.forEach { (k, b) ->
                            put(k, JSONObject().put("label", b.label).put("iconType", b.iconType).put("icon", b.icon)
                                .put("color", b.color).put("type", b.action.type).put("a", b.action.a).put("b", b.action.b))
                        }
                    }))
            }
        }).toString()
        return root
    }

    private fun load(text: String): Pair<List<Profile>, String> {
        val root = JSONObject(text)
        val list = root.getJSONArray("profiles").objects().map { p ->
            val bo = p.optJSONObject("buttons") ?: JSONObject()
            val buttons = bo.keys().asSequence().associateWith { k ->
                val b = bo.getJSONObject(k)
                DeckButton(
                    b.optString("label"), b.optString("iconType", "sym"), b.optString("icon"), b.optInt("color"),
                    DeckAction(b.optString("type", "none"), b.optString("a"), b.optString("b")),
                )
            }
            Profile(p.getString("id"), p.optString("name"), p.optInt("rows", 3).coerceIn(1, 8), p.optInt("cols", 4).coerceIn(1, 10), buttons)
        }
        return list to root.optString("current")
    }

    private fun defaults(): List<Profile> {
        fun b(label: String, icon: String, color: Int, type: String, a: String) =
            DeckButton(label, "sym", icon, color, DeckAction(type, a))

        val general = Profile(
            name = "Genel", rows = 3, cols = 4,
            buttons = mapOf(
                "0,0" to b("Kopyala", "copy", 0, "hotkey", "ctrl+c"),
                "0,1" to b("Yapıştır", "paste", 8, "hotkey", "ctrl+v"),
                "0,2" to b("Geri Al", "undo", 2, "hotkey", "ctrl+z"),
                "0,3" to b("Ekran Görüntüsü", "screenshot", 6, "hotkey", "win+shift+s"),
                "1,0" to b("Masaüstü", "desktop", 5, "hotkey", "win+d"),
                "1,1" to b("Görev Yöneticisi", "speed", 3, "hotkey", "ctrl+shift+esc"),
                "1,2" to b("Dosya Gezgini", "folder", 7, "hotkey", "win+e"),
                "1,3" to b("Kilitle", "lock", 9, "system", "lock"),
                "2,0" to b("Önceki", "prev", 9, "media", "prev"),
                "2,1" to b("Oynat / Duraklat", "play", 1, "media", "toggle"),
                "2,2" to b("Sonraki", "next", 9, "media", "next"),
                "2,3" to b("Sessiz", "volume_off", 3, "media", "mute"),
            ),
        )
        val apps = Profile(
            name = "Uygulamalar", rows = 2, cols = 3,
            buttons = mapOf(
                "0,0" to b("Hesap Makinesi", "calculate", 2, "open", "calc.exe"),
                "0,1" to b("Not Defteri", "note", 7, "open", "notepad.exe"),
                "0,2" to b("Ayarlar", "settings", 9, "open", "ms-settings:"),
                "1,0" to b("YouTube", "live_tv", 3, "web", "youtube.com"),
                "1,1" to b("Google", "search", 0, "web", "google.com"),
                "1,2" to b("Terminal", "terminal", 8, "open", "wt.exe"),
            ),
        )
        return listOf(general, apps)
    }
}
