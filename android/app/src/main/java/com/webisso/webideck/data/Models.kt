package com.webisso.webideck.data

import android.os.SystemClock
import org.json.JSONArray
import org.json.JSONObject
import java.util.Locale

data class Gpu(val name: String, val usage: Float, val memUsed: Long, val memTotal: Long, val temp: Float?)
data class Disk(val name: String, val label: String, val total: Long, val free: Long)

data class Stats(
    val host: String,
    val uptime: Long,
    val cpuName: String,
    val cpu: Float,
    val cores: List<Float>,
    val threads: Int,
    val cpuTemp: Float?,
    val gpu: Gpu?,
    val ramUsed: Long,
    val ramTotal: Long,
    val disks: List<Disk>,
    val diskRead: Double,
    val diskWrite: Double,
    val netDown: Double,
    val netUp: Double,
    val ip: String,
    val netName: String,
    val netType: String,
) {
    companion object {
        fun parse(o: JSONObject): Stats {
            val cpu = o.getJSONObject("cpu")
            val ram = o.getJSONObject("ram")
            val net = o.getJSONObject("net")
            val io = o.getJSONObject("diskIo")
            val g = o.optJSONObject("gpu")
            return Stats(
                host = o.optString("host"),
                uptime = o.optLong("uptime"),
                cpuName = cpu.optString("name"),
                cpu = cpu.optDouble("usage", 0.0).toFloat(),
                cores = cpu.optJSONArray("cores").floats(),
                threads = cpu.optInt("threads"),
                cpuTemp = cpu.optDouble("temp").takeIf { !it.isNaN() }?.toFloat(),
                gpu = g?.let {
                    Gpu(
                        it.optString("name"), it.optDouble("usage", 0.0).toFloat(), it.optLong("memUsed"),
                        it.optLong("memTotal"), it.optDouble("temp").takeIf { t -> !t.isNaN() }?.toFloat(),
                    )
                },
                ramUsed = ram.optLong("used"),
                ramTotal = ram.optLong("total"),
                disks = o.optJSONArray("disks").objects().map {
                    Disk(it.optString("name"), it.optString("label"), it.optLong("total"), it.optLong("free"))
                },
                diskRead = io.optDouble("read", 0.0),
                diskWrite = io.optDouble("write", 0.0),
                netDown = net.optDouble("down", 0.0),
                netUp = net.optDouble("up", 0.0),
                ip = net.optString("ip"),
                netName = net.optString("name"),
                netType = net.optString("type"),
            )
        }
    }
}

data class AudioDevice(val id: String, val name: String, val def: Boolean)
data class Endpoint(val devices: List<AudioDevice>, val vol: Float, val mute: Boolean) {
    val current: AudioDevice? get() = devices.firstOrNull { it.def }
}

data class Session(val id: String, val name: String, val icon: String, val vol: Float, val mute: Boolean, val active: Boolean)

data class AudioState(val out: Endpoint, val inp: Endpoint, val sessions: List<Session>) {
    companion object {
        private fun endpoint(o: JSONObject) = Endpoint(
            o.optJSONArray("devices").objects().map { AudioDevice(it.optString("id"), it.optString("name"), it.optBoolean("def")) },
            o.optDouble("vol", 0.0).toFloat(), o.optBoolean("mute"),
        )

        fun parse(o: JSONObject) = AudioState(
            endpoint(o.getJSONObject("out")), endpoint(o.getJSONObject("in")),
            o.optJSONArray("sessions").objects().map {
                Session(
                    it.optString("id"), it.optString("name"), it.optString("icon"),
                    it.optDouble("vol", 0.0).toFloat(), it.optBoolean("mute"), it.optBoolean("active"),
                )
            },
        )
    }
}

data class MediaState(
    val has: Boolean, val title: String, val artist: String, val album: String, val app: String,
    val playing: Boolean, val pos: Double, val dur: Double, val art: String,
    val at: Long = SystemClock.elapsedRealtime(),
) {
    /** Sunucudan gelen son konumdan bu yana geçen süreyi ekleyerek anlık konum. */
    fun positionNow(): Double {
        if (!playing || dur <= 0) return pos
        return (pos + (SystemClock.elapsedRealtime() - at) / 1000.0).coerceIn(0.0, dur)
    }

    companion object {
        fun parse(o: JSONObject) = MediaState(
            o.optBoolean("has"), o.optString("title"), o.optString("artist"), o.optString("album"), o.optString("app"),
            o.optBoolean("playing"), o.optDouble("pos", 0.0), o.optDouble("dur", 0.0), o.optString("art"),
        )
    }
}

data class AppEntry(val name: String, val path: String)

/** PC'deki bir klasörün içeriği (yalnızca klasörler ve ses dosyaları). path boşsa kök (sürücüler). */
data class DirListing(val path: String, val parent: String, val dirs: List<AppEntry>, val files: List<AppEntry>, val error: String) {
    companion object {
        fun parse(o: JSONObject) = DirListing(
            o.optString("path"), o.optString("parent"),
            o.optJSONArray("dirs").objects().map { AppEntry(it.optString("name"), it.optString("path")) },
            o.optJSONArray("files").objects().map { AppEntry(it.optString("name"), it.optString("path")) },
            o.optString("error"),
        )
    }
}

fun JSONArray?.objects(): List<JSONObject> = if (this == null) emptyList() else (0 until length()).mapNotNull { optJSONObject(it) }
fun JSONArray?.floats(): List<Float> = if (this == null) emptyList() else (0 until length()).map { optDouble(it, 0.0).toFloat() }

fun fmtBytes(b: Long): String {
    val gb = b / 1073741824.0
    return when {
        gb >= 1000 -> String.format(Locale.US, "%.2f TB", gb / 1024)
        gb >= 100 -> String.format(Locale.US, "%.0f GB", gb)
        gb >= 1 -> String.format(Locale.US, "%.1f GB", gb)
        else -> String.format(Locale.US, "%.0f MB", b / 1048576.0)
    }
}

fun fmtSpeed(bps: Double): String = when {
    bps >= 1048576 * 100 -> String.format(Locale.US, "%.0f MB/s", bps / 1048576)
    bps >= 1048576 -> String.format(Locale.US, "%.1f MB/s", bps / 1048576)
    bps >= 1024 -> String.format(Locale.US, "%.0f KB/s", bps / 1024)
    else -> String.format(Locale.US, "%.0f B/s", bps)
}

fun fmtTime(sec: Double): String {
    val s = sec.toLong().coerceAtLeast(0)
    return if (s >= 3600) String.format(Locale.US, "%d:%02d:%02d", s / 3600, s % 3600 / 60, s % 60)
    else String.format(Locale.US, "%d:%02d", s / 60, s % 60)
}

fun fmtUptime(sec: Long): String {
    val d = sec / 86400
    val h = sec % 86400 / 3600
    val m = sec % 3600 / 60
    return when {
        d > 0 -> "${d}g ${h}sa"
        h > 0 -> "${h}sa ${m}dk"
        else -> "${m}dk"
    }
}
