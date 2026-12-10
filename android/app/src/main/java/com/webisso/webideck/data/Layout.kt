package com.webisso.webideck.data

import android.content.Context
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.setValue
import org.json.JSONObject
import java.io.File
import java.util.concurrent.Executors

/** Izgaradaki bir widget: tür, görünüm ve hücre cinsinden yer/boyut. */
data class Widget(
    val id: String, val type: String, val style: String,
    val x: Int, val y: Int, val w: Int, val h: Int, val text: String,
    /** "display" widget: ekran ("" = birincil, "*" = widget içinde seçilir, yoksa ekran kimliği) ve buton görünümünün hedef çözünürlüğü. */
    val display: String = "", val rw: Int = 0, val rh: Int = 0,
)

data class Slide(val id: String, val widgets: List<Widget>)

/** type: widgets | audio | deck | soundpad | procs. cols/rows/slides yalnızca widget sayfalarında anlamlıdır. */
data class LayoutPage(
    val id: String, val name: String, val type: String, val icon: String, val color: Int,
    val cols: Int, val rows: Int, val slides: List<Slide>,
)

/**
 * Telefonun ekran düzeni. Ana kopya PC'dedir (PC'de düzenlenir, "layout" eşitlemesiyle gelir);
 * telefon yalnızca son geleni saklar ve hiç gelmediyse PC'deki varsayılanla aynı düzeni gösterir.
 */
object LayoutStore {
    var pages by mutableStateOf(defaults()); private set

    private lateinit var file: File
    private val io = Executors.newSingleThreadExecutor()

    fun init(ctx: Context) {
        file = File(ctx.filesDir, "layout.json")
        runCatching { parse(file.readText()) }.getOrNull()?.takeIf { it.isNotEmpty() }?.let { pages = it }
    }

    /** Ana iş parçacığında çağrılır. */
    fun onSync(json: String?) {
        if (json == null) return
        val parsed = runCatching { parse(json) }.getOrNull()?.takeIf { it.isNotEmpty() } ?: return
        if (parsed != pages) pages = parsed
        io.execute { runCatching { file.writeText(json) } }
    }

    fun parse(json: String): List<LayoutPage> {
        val seen = HashSet<String>()
        return JSONObject(json).optJSONArray("pages").objects().mapIndexed { pi, p ->
            // Kimlikler sayfa anahtarı olarak kullanılır; boş ya da yinelenen kimlik sıra numarasıyla ayrılır.
            var id = p.optString("id").ifBlank { "page$pi" }
            if (!seen.add(id)) { id = "$id#$pi"; seen.add(id) }
            val cols = p.optInt("cols", 12).coerceIn(1, 48)
            val rows = p.optInt("rows", 8).coerceIn(1, 48)
            LayoutPage(
                id = id,
                name = p.optString("name"),
                type = p.optString("type", "widgets"),
                icon = p.optString("icon", "dashboard"),
                color = p.optInt("color", 0),
                cols = cols, rows = rows,
                slides = p.optJSONArray("slides").objects().mapIndexed { si, s ->
                    Slide(
                        s.optString("id").ifBlank { "slide" } + "@$si",
                        s.optJSONArray("widgets").objects().mapIndexed { wi, w ->
                            val x = w.optInt("x", 0).coerceIn(0, cols - 1)
                            val y = w.optInt("y", 0).coerceIn(0, rows - 1)
                            Widget(
                                id = w.optString("id").ifBlank { "w$wi" } + "@$wi",
                                type = w.optString("type"), style = w.optString("style"),
                                x = x, y = y,
                                w = w.optInt("w", 1).coerceIn(1, cols - x), h = w.optInt("h", 1).coerceIn(1, rows - y),
                                text = w.optString("text"),
                                display = w.optString("display"), rw = w.optInt("rw", 0), rh = w.optInt("rh", 0),
                            )
                        },
                    )
                },
            )
        }
    }

    /** PC'deki Layouts.Default() ile aynı düzen. */
    private fun defaults(): List<LayoutPage> {
        fun w(type: String, x: Int, y: Int, w: Int, h: Int, style: String) = Widget("d-$type", type, style, x, y, w, h, "")
        fun page(id: String, name: String, type: String, icon: String, color: Int, slides: List<Slide> = emptyList()) =
            LayoutPage(id, name, type, icon, color, 12, 8, slides)
        return listOf(
            page(
                "d-system", "Sistem", "widgets", "speed", 1,
                listOf(
                    Slide("d-s1", listOf(
                        w("cpu", 0, 0, 4, 4, "card"), w("gpu", 4, 0, 4, 4, "card"), w("ram", 8, 0, 4, 4, "card"),
                        w("net", 0, 4, 6, 4, "card"), w("disk", 6, 4, 6, 4, "list"),
                    )),
                    Slide("d-s2", listOf(
                        w("clock", 0, 0, 5, 4, "big"), w("weather", 5, 0, 7, 4, "hourly"),
                        w("procs", 0, 4, 7, 4, "cpu"), w("media", 7, 4, 5, 2, "card"), w("volume", 7, 6, 5, 2, "slider"),
                    )),
                ),
            ),
            page("d-audio", "Ses", "audio", "music", 6),
            page("d-deck", "Deck", "deck", "apps", 0),
            page("d-soundpad", "Soundpad", "soundpad", "equalizer", 2),
            page("d-procs", "İşlemler", "procs", "memory", 4),
        )
    }
}

/** Aynı adlı süreçlerin toplamı. cpu/gpu yüzde, ram bayt, io bayt/sn (disk + ağ). */
data class ProcEntry(val name: String, val icon: String, val count: Int, val cpu: Float, val ram: Long, val gpu: Float, val io: Double)

data class Procs(val total: Int, val list: List<ProcEntry>) {
    companion object {
        fun parse(o: JSONObject) = Procs(
            o.optInt("total"),
            o.optJSONArray("list").objects().map {
                ProcEntry(
                    it.optString("name"), it.optString("icon"), it.optInt("count", 1),
                    it.optDouble("cpu", 0.0).toFloat(), it.optLong("ram"), it.optDouble("gpu", 0.0).toFloat(), it.optDouble("io", 0.0),
                )
            },
        )
    }
}

data class WeatherHour(val h: String, val temp: Int, val code: Int, val pop: Int, val night: Boolean)
data class WeatherDay(val d: String, val hi: Int, val lo: Int, val code: Int, val pop: Int)

/** ok=false ve place boşsa konum henüz PC'de seçilmemiştir. */
data class Weather(
    val ok: Boolean, val place: String, val err: String, val unit: String,
    val temp: Int, val feels: Int, val hum: Int, val wind: Int, val code: Int, val day: Boolean, val hi: Int, val lo: Int,
    val hourly: List<WeatherHour>, val daily: List<WeatherDay>,
) {
    companion object {
        private fun JSONObject.num(k: String) = optDouble(k, 0.0).let { if (it.isNaN()) 0 else Math.round(it).toInt() }

        fun parse(o: JSONObject) = Weather(
            o.optBoolean("ok"), o.optString("place"), o.optString("err"), o.optString("unit", "C"),
            o.num("temp"), o.num("feels"), o.num("hum"), o.num("wind"), o.num("code"), o.optBoolean("day", true), o.num("hi"), o.num("lo"),
            o.optJSONArray("hourly").objects().map { WeatherHour(it.optString("h"), it.num("temp"), it.num("code"), it.num("pop"), it.optBoolean("night")) },
            o.optJSONArray("daily").objects().map { WeatherDay(it.optString("d"), it.num("hi"), it.num("lo"), it.num("code"), it.num("pop")) },
        )
    }
}

data class DisplayMode(val w: Int, val h: Int) {
    val label get() = "$w×$h"
}

/** PC'ye bağlı bir ekran: o anki çözünürlüğü ve Windows'un desteklediği çözünürlükler (büyükten küçüğe). */
data class Display(
    val id: String, val name: String, val primary: Boolean, val w: Int, val h: Int, val hz: Int, val modes: List<DisplayMode>,
) {
    val current get() = DisplayMode(w, h)

    companion object {
        fun parseList(o: JSONObject): List<Display> = o.optJSONArray("list").objects().map { d ->
            Display(
                d.optString("id"), d.optString("name"), d.optBoolean("primary"), d.optInt("w"), d.optInt("h"), d.optInt("hz"),
                d.optJSONArray("modes").objects().map { DisplayMode(it.optInt("w"), it.optInt("h")) }.filter { it.w > 0 && it.h > 0 },
            )
        }
    }
}
