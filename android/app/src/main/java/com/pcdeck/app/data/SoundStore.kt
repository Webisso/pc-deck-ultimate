package com.pcdeck.app.data

import android.content.Context
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.setValue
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
    private val io = Executors.newSingleThreadExecutor()

    fun init(ctx: Context) {
        file = File(ctx.filesDir, "sounds.json")
        sounds = runCatching {
            JSONArray(file.readText()).objects().map {
                Sound(it.getString("id"), it.optString("name"), it.optString("path"), it.optDouble("vol", 1.0).toFloat(), it.optInt("color"))
            }
        }.getOrDefault(emptyList())
    }

    fun put(s: Sound) {
        sounds = if (sounds.any { it.id == s.id }) sounds.map { if (it.id == s.id) s else it } else sounds + s
        save()
    }

    fun delete(id: String) {
        sounds = sounds.filter { it.id != id }
        save()
    }

    private fun save() {
        val text = JSONArray().apply {
            sounds.forEach {
                put(JSONObject().put("id", it.id).put("name", it.name).put("path", it.path).put("vol", it.vol.toDouble()).put("color", it.color))
            }
        }.toString()
        io.execute { runCatching { file.writeText(text) } }
    }
}
