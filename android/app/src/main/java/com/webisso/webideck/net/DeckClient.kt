package com.webisso.webideck.net

import android.content.Context
import android.content.SharedPreferences
import android.graphics.BitmapFactory
import android.os.Build
import android.os.Handler
import android.os.Looper
import android.util.Base64
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateListOf
import androidx.compose.runtime.mutableStateMapOf
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.setValue
import androidx.compose.ui.graphics.ImageBitmap
import androidx.compose.ui.graphics.asImageBitmap
import com.webisso.webideck.data.AppEntry
import com.webisso.webideck.data.AudioState
import com.webisso.webideck.data.DeckStore
import com.webisso.webideck.data.DirListing
import com.webisso.webideck.data.Display
import com.webisso.webideck.data.LayoutStore
import com.webisso.webideck.data.Procs
import com.webisso.webideck.data.Weather
import com.webisso.webideck.data.MediaState
import com.webisso.webideck.data.SoundStore
import com.webisso.webideck.data.Stats
import com.webisso.webideck.data.objects
import kotlinx.coroutines.CompletableDeferred
import kotlinx.coroutines.CoroutineScope
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.Job
import kotlinx.coroutines.SupervisorJob
import kotlinx.coroutines.delay
import kotlinx.coroutines.isActive
import kotlinx.coroutines.launch
import kotlinx.coroutines.withTimeoutOrNull
import okhttp3.OkHttpClient
import okhttp3.Request
import okhttp3.Response
import okhttp3.WebSocket
import okhttp3.WebSocketListener
import org.json.JSONObject
import org.json.JSONTokener
import java.io.File
import java.net.DatagramPacket
import java.net.DatagramSocket
import java.net.InetAddress
import java.net.NetworkInterface
import java.security.MessageDigest
import java.util.concurrent.ConcurrentHashMap
import java.util.concurrent.TimeUnit

/**
 * PC'deki sunucuya bağlantı. Sırayla dener: USB (adb reverse -> 127.0.0.1), elle girilen adres,
 * son bağlanılan adres, Wi-Fi'de UDP ile bulunan adresler. Koparsa kendiliğinden yeniden bağlanır.
 */
object DeckClient {
    const val PORT = 8765
    private const val DISCOVERY_PORT = 8766
    private const val HISTORY = 60
    private const val USB_HOST = "127.0.0.1"

    enum class Status { Searching, Connected }

    var status by mutableStateOf(Status.Searching); private set
    var needPin by mutableStateOf(false); private set
    var pcName by mutableStateOf(""); private set
    var viaUsb by mutableStateOf(false); private set
    var connectedHost by mutableStateOf(""); private set

    var stats by mutableStateOf<Stats?>(null); private set
    val cpuHist = mutableStateListOf<Float>()
    val gpuHist = mutableStateListOf<Float>()
    val ramHist = mutableStateListOf<Float>()
    val downHist = mutableStateListOf<Float>()
    val upHist = mutableStateListOf<Float>()

    var audio by mutableStateOf<AudioState?>(null); private set
    var media by mutableStateOf<MediaState?>(null); private set
    var art by mutableStateOf<ImageBitmap?>(null); private set
    var apps by mutableStateOf<List<AppEntry>>(emptyList()); private set
    val icons = mutableStateMapOf<String, ImageBitmap>()

    // Soundpad (ayarlar PC'de tutulur)
    var spDevice by mutableStateOf(""); private set
    var spMonitor by mutableStateOf(true); private set
    var spVol by mutableStateOf(1f); private set
    var spError by mutableStateOf(""); private set
    var dir by mutableStateOf<DirListing?>(null); private set

    var procs by mutableStateOf<Procs?>(null); private set
    var weather by mutableStateOf<Weather?>(null); private set
    var displays by mutableStateOf<List<Display>>(emptyList()); private set
    /** Son çözünürlük değişikliği hatası; yeni ekran listesi gelince temizlenir. */
    var displayErr by mutableStateOf(""); private set

    fun setDisplay(id: String, w: Int, h: Int) {
        displayErr = ""
        send(JSONObject().put("t", "display_set").put("id", id).put("w", w).put("h", h))
    }

    /** PC "Telefonda göster" dediğinde açılacak sayfa (kimliği, yoksa türü) ve slayt; navTick her istekte artar. */
    var navKind = ""; private set
    var navId = ""; private set
    var navSlide = 0; private set
    var navTick by mutableStateOf(0); private set

    /** Deck ya da soundpad verisinin tamamını PC'ye yazar. Gönderilemediyse false döner. */
    fun pushSync(kind: String, json: String): Boolean =
        send(JSONObject().put("t", "sync_set").put("kind", kind).put("data", JSONTokener(json).nextValue()))

    fun ls(path: String) {
        send(JSONObject().put("t", "ls").put("path", path))
    }

    fun playSound(path: String, vol: Float) {
        spError = ""
        send(JSONObject().put("t", "sp_play").put("path", path).put("vol", vol.toDouble()))
    }

    fun stopSounds() {
        send(JSONObject().put("t", "sp_stop"))
    }

    fun setSoundpad(device: String? = null, monitor: Boolean? = null, vol: Float? = null) {
        val o = JSONObject().put("t", "sp_set")
        device?.let { o.put("device", it) }
        monitor?.let { o.put("monitor", it) }
        vol?.let { o.put("vol", it.toDouble()) }
        send(o)
    }

    val connected get() = status == Status.Connected

    private lateinit var prefs: SharedPreferences
    private lateinit var iconDir: File
    private val main = Handler(Looper.getMainLooper())
    private val scope = CoroutineScope(SupervisorJob() + Dispatchers.IO)
    private val http = OkHttpClient.Builder()
        .connectTimeout(1500, TimeUnit.MILLISECONDS)
        .readTimeout(0, TimeUnit.MILLISECONDS)
        .pingInterval(10, TimeUnit.SECONDS)
        .build()

    @Volatile private var ws: WebSocket? = null
    private var job: Job? = null
    private val requestedIcons = ConcurrentHashMap.newKeySet<String>()
    private val loadingIcons = ConcurrentHashMap.newKeySet<String>()
    @Volatile private var deniedPin: String? = null

    var host: String
        get() = prefs.getString("host", "") ?: ""
        private set(v) = prefs.edit().putString("host", v).apply()
    var pin: String
        get() = prefs.getString("pin", "") ?: ""
        private set(v) = prefs.edit().putString("pin", v).apply()

    fun init(ctx: Context) {
        prefs = ctx.getSharedPreferences("conn", Context.MODE_PRIVATE)
        // "icons": önceki sürümlerin önbelleği; web adresleri için yanlış (boş sayfa) simgeler içerebilir.
        runCatching { File(ctx.filesDir, "icons").deleteRecursively() }
        iconDir = File(ctx.filesDir, "icons2").apply { mkdirs() }
    }

    fun start() {
        if (job?.isActive == true) return
        job = scope.launch { loop() }
    }

    fun stop() {
        job?.cancel()
        job = null
        ws?.cancel()
    }

    fun updateSettings(newHost: String, newPin: String) {
        host = newHost.trim()
        pin = newPin.filter { it.isDigit() }
        deniedPin = null
        needPin = false
        stop()
        start()
    }

    fun send(o: JSONObject): Boolean = ws?.send(o.toString()) ?: false

    fun requestApps() {
        send(JSONObject().put("t", "apps"))
    }

    // ------------------------------------------------------------ bağlantı döngüsü

    private enum class Outcome { Ok, Denied, Fail }

    private suspend fun loop() {
        while (scope.isActive && job?.isActive != false) {
            val candidates = LinkedHashSet<String>()
            candidates += USB_HOST
            if (host.isNotBlank()) candidates += host
            else {
                prefs.getString("last", null)?.let { candidates += it }
                candidates += discover()
            }
            for (h in candidates) {
                // Yanlış PIN ile Wi-Fi sunucusunu tekrar tekrar yoklama.
                if (h != USB_HOST && deniedPin != null && deniedPin == pin) continue
                when (connect(h)) {
                    Outcome.Ok -> break
                    Outcome.Denied -> {
                        deniedPin = pin
                        main.post { needPin = true }
                    }
                    Outcome.Fail -> {}
                }
            }
            delay(1200)
        }
    }

    /** Bağlanır ve bağlantı kapanana kadar bekler. */
    private suspend fun connect(h: String): Outcome {
        val result = CompletableDeferred<Outcome>()
        val closed = CompletableDeferred<Unit>()
        var name = ""
        val socket = http.newWebSocket(Request.Builder().url("ws://$h:$PORT/").build(), object : WebSocketListener() {
            override fun onOpen(webSocket: WebSocket, response: Response) {
                webSocket.send(JSONObject().put("t", "hello").put("pin", pin).put("name", Build.MODEL ?: "Android").toString())
            }

            override fun onMessage(webSocket: WebSocket, text: String) {
                try {
                    val o = JSONObject(text)
                    if (!result.isCompleted) {
                        when (o.optString("t")) {
                            // ws burada atanır: hemen ardından gelen "sync" yanıtlanabilsin.
                            "welcome" -> { name = o.optString("name"); ws = webSocket; result.complete(Outcome.Ok) }
                            "denied" -> { result.complete(Outcome.Denied); webSocket.close(1000, null) }
                        }
                        return
                    }
                    handle(o)
                } catch (_: Exception) {
                }
            }

            override fun onClosing(webSocket: WebSocket, code: Int, reason: String) {
                webSocket.close(code, null)
            }

            override fun onClosed(webSocket: WebSocket, code: Int, reason: String) {
                result.complete(Outcome.Fail); closed.complete(Unit)
            }

            override fun onFailure(webSocket: WebSocket, t: Throwable, response: Response?) {
                result.complete(Outcome.Fail); closed.complete(Unit)
            }
        })

        try {
            val outcome = withTimeoutOrNull(4000) { result.await() } ?: Outcome.Fail
            if (outcome != Outcome.Ok) return outcome

            ws = socket
            requestedIcons.clear()
            deniedPin = null
            if (h != USB_HOST) prefs.edit().putString("last", h).apply()
            main.post {
                pcName = name
                viaUsb = h == USB_HOST
                connectedHost = h
                needPin = false
                status = Status.Connected
            }
            closed.await()
            return Outcome.Ok
        } finally {
            socket.cancel()
            if (ws === socket) {
                ws = null
                main.post { status = Status.Searching }
            }
        }
    }

    private fun discover(): List<String> = try {
        DatagramSocket().use { s ->
            s.broadcast = true
            s.soTimeout = 300
            val data = "WEBIDECK?".toByteArray()
            val targets = LinkedHashSet<InetAddress>()
            targets += InetAddress.getByName("255.255.255.255")
            for (ni in NetworkInterface.getNetworkInterfaces()) {
                if (!ni.isUp || ni.isLoopback) continue
                ni.interfaceAddresses.forEach { ia -> ia.broadcast?.let { targets += it } }
            }
            for (t in targets) runCatching { s.send(DatagramPacket(data, data.size, t, DISCOVERY_PORT)) }
            val found = LinkedHashSet<String>()
            val buf = ByteArray(512)
            val end = System.currentTimeMillis() + 700
            while (System.currentTimeMillis() < end) {
                try {
                    val p = DatagramPacket(buf, buf.size)
                    s.receive(p)
                    p.address.hostAddress?.let { found += it }
                } catch (_: Exception) {
                }
            }
            found.toList()
        }
    } catch (_: Exception) {
        emptyList()
    }

    // ------------------------------------------------------------ mesajlar

    /** Ağ iş parçacığında ayrıştırır, durumu ana iş parçacığında uygular. */
    private fun handle(o: JSONObject) {
        when (o.optString("t")) {
            "stats" -> {
                val s = Stats.parse(o)
                main.post {
                    stats = s
                    cpuHist.push(s.cpu)
                    gpuHist.push(s.gpu?.usage ?: 0f)
                    ramHist.push(if (s.ramTotal > 0) s.ramUsed * 100f / s.ramTotal else 0f)
                    downHist.push(s.netDown.toFloat())
                    upHist.push(s.netUp.toFloat())
                }
            }
            "procs" -> Procs.parse(o).let { main.post { procs = it } }
            "weather" -> Weather.parse(o).let { main.post { weather = it } }
            "displays" -> Display.parseList(o).let { main.post { displays = it; displayErr = "" } }
            "display_err" -> o.optString("msg").let { main.post { displayErr = it } }
            "audio" -> AudioState.parse(o).let { main.post { audio = it } }
            "media" -> MediaState.parse(o).let { main.post { media = it } }
            "art" -> {
                val bmp = decode(o.optString("jpg"))
                main.post { art = bmp }
            }
            "apps" -> {
                val list = o.optJSONArray("list").objects().map { AppEntry(it.optString("name"), it.optString("path")) }
                main.post { apps = list }
            }
            "sp_cfg" -> main.post {
                spDevice = o.optString("device")
                spMonitor = o.optBoolean("monitor", true)
                spVol = o.optDouble("vol", 1.0).toFloat()
            }
            "sync" -> {
                val data = if (o.isNull("data")) null else o.get("data").toString()
                when (o.optString("kind")) {
                    "deck" -> main.post { DeckStore.onSync(data) }
                    "sounds" -> main.post { SoundStore.onSync(data) }
                    "layout" -> main.post { LayoutStore.onSync(data) }
                }
            }
            "nav" -> {
                val kind = o.optString("kind")
                val id = o.optString("id")
                val slide = o.optInt("slide")
                val profile = o.optString("profile")
                main.post {
                    if (profile.isNotBlank()) DeckStore.select(profile)
                    navKind = kind
                    navId = id
                    navSlide = slide
                    navTick++
                }
            }
            "sp_err" -> o.optString("msg").let { main.post { spError = it } }
            "ls" -> DirListing.parse(o).let { main.post { dir = it } }
            "icon" -> {
                val path = o.optString("path")
                val b64 = o.optString("png")
                if (b64.isBlank()) return
                val bytes = Base64.decode(b64, Base64.DEFAULT)
                runCatching { iconFile(path).writeBytes(bytes) }
                BitmapFactory.decodeByteArray(bytes, 0, bytes.size)?.asImageBitmap()?.let { main.post { icons[path] = it } }
            }
        }
    }

    private fun <T> MutableList<T>.push(v: T) {
        add(v)
        while (size > HISTORY) removeAt(0)
    }

    private fun decode(b64: String): ImageBitmap? {
        if (b64.isBlank()) return null
        return try {
            val bytes = Base64.decode(b64, Base64.DEFAULT)
            BitmapFactory.decodeByteArray(bytes, 0, bytes.size)?.asImageBitmap()
        } catch (_: Exception) {
            null
        }
    }

    // ------------------------------------------------------------ simgeler

    private fun iconFile(path: String): File {
        val md5 = MessageDigest.getInstance("MD5").digest(path.lowercase().toByteArray())
        return File(iconDir, md5.joinToString("") { "%02x".format(it) } + ".png")
    }

    /** PC'deki bir uygulamanın simgesi: bellek -> disk önbelleği -> sunucudan iste. */
    fun ensureIcon(path: String) {
        if (path.isBlank() || icons.containsKey(path)) return
        if (!loadingIcons.add(path)) return
        scope.launch {
            try {
                val f = iconFile(path)
                if (f.exists()) {
                    BitmapFactory.decodeFile(f.absolutePath)?.asImageBitmap()?.let { bmp ->
                        main.post { icons[path] = bmp }
                        return@launch
                    }
                }
                if (ws != null && requestedIcons.add(path)) send(JSONObject().put("t", "icon").put("path", path))
            } finally {
                loadingIcons.remove(path)
            }
        }
    }
}
