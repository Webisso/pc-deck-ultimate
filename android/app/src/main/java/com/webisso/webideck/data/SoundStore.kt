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

/** path: ses dosyasının PC'deki tam yolu. vol: 0..1 (bu sese özel seviye). */
data class Sound(
    val id: String = UUID.randomUUID().toString(),
    val name: String,
    val path: String,
    val vol: Float = 1f,
    val color: Int = 0,
)

object SoundStore {
    var sounds by mutableStateOf(listOf<Sound>()); private set

    private lateinit var file: File
    private lateinit var prefs: SharedPreferences
    private val io = Executors.newSingleThreadExecutor()

    /** Bkz. DeckStore.dirty. */
    private var dirty: Boolean
        get() = prefs.getBoolean("dirty_sounds", false)
        set(v) = prefs.edit().putBoolean("dirty_sounds", v).apply()

    fun init(ctx: Context) {
        file = File(ctx.filesDir, "sounds.json")
        prefs = ctx.getSharedPreferences("sync", Context.MODE_PRIVATE)
        if (!prefs.contains("dirty_sounds")) {
            dirty = file.exists()
            prefs.edit().putBoolean("merge_sounds", file.exists()).apply()
        }
        sounds = runCatching { parse(file.readText()) }.getOrDefault(emptyList())
    }

    private fun parse(text: String) = JSONArray(text).objects().map {
        Sound(it.getString("id"), it.optString("name"), it.optString("path"), it.optDouble("vol", 1.0).toFloat(), it.optInt("color"))
    }

    /** PC'den gelen eşitleme: PC'de veri yoksa ya da yerelde gönderilmemiş değişiklik varsa telefon yazar. */
    fun onSync(remote: String?) {
        if (prefs.getBoolean("merge_sounds", false)) {
            // İlk eşitleme: PC'de eklenmiş sesleri kaybetmeden telefondakilerle birleştir.
            val pc = remote?.let { runCatching { parse(it) }.getOrNull() }.orEmpty()
            val extra = pc.filter { s -> sounds.none { it.id == s.id } }
            if (extra.isNotEmpty()) {
                sounds = sounds + extra
                val text = toJson()
                io.execute { runCatching { file.writeText(text) } }
            }
            prefs.edit().putBoolean("merge_sounds", false).apply()
            dirty = true
        }
        if (remote == null || dirty) { dirty = !DeckClient.pushSync("sounds", toJson()); return }
        sounds = runCatching { parse(remote) }.getOrNull() ?: return
        val text = toJson()
        io.execute { runCatching { file.writeText(text) } }
    }

    fun put(s: Sound) {
        sounds = if (sounds.any { it.id == s.id }) sounds.map { if (it.id == s.id) s else it } else sounds + s
        save()
    }

    /** Sesi, hedef sesin sırasına taşır. */
    fun move(fromId: String, toId: String) {
        val from = sounds.indexOfFirst { it.id == fromId }
        val to = sounds.indexOfFirst { it.id == toId }
        if (from < 0 || to < 0 || from == to) return
        sounds = sounds.toMutableList().apply { add(to, removeAt(from)) }
        save()
    }

    fun delete(id: String) {
        sounds = sounds.filter { it.id != id }
        save()
    }

    private fun save() {
        val text = toJson()
        io.execute { runCatching { file.writeText(text) } }
        if (!DeckClient.pushSync("sounds", text)) dirty = true
    }

    private fun toJson(): String = JSONArray().apply {
        sounds.forEach {
            put(JSONObject().put("id", it.id).put("name", it.name).put("path", it.path).put("vol", it.vol.toDouble()).put("color", it.color))
        }
    }.toString()
}
