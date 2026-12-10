package com.webisso.webideck

import android.app.Application
import android.os.Bundle
import android.view.WindowManager
import androidx.activity.ComponentActivity
import androidx.activity.compose.setContent
import androidx.activity.enableEdgeToEdge
import androidx.core.view.WindowCompat
import androidx.core.view.WindowInsetsCompat
import androidx.core.view.WindowInsetsControllerCompat
import com.webisso.webideck.data.DeckStore
import com.webisso.webideck.net.DeckClient
import com.webisso.webideck.ui.WebiDeckApp

class App : Application() {
    override fun onCreate() {
        super.onCreate()
        DeckStore.init(this)
        com.webisso.webideck.data.LayoutStore.init(this)
        com.webisso.webideck.data.SoundStore.init(this)
        DeckClient.init(this)
    }
}

class MainActivity : ComponentActivity() {
    override fun onCreate(savedInstanceState: Bundle?) {
        enableEdgeToEdge()
        super.onCreate(savedInstanceState)
        window.addFlags(WindowManager.LayoutParams.FLAG_KEEP_SCREEN_ON)
        hideSystemBars()
        setContent { WebiDeckApp() }
    }

    override fun onStart() {
        super.onStart()
        DeckClient.start()
    }

    override fun onStop() {
        super.onStop()
        DeckClient.stop()
    }

    override fun onWindowFocusChanged(hasFocus: Boolean) {
        super.onWindowFocusChanged(hasFocus)
        if (hasFocus) hideSystemBars()
    }

    private fun hideSystemBars() {
        WindowCompat.getInsetsController(window, window.decorView).apply {
            systemBarsBehavior = WindowInsetsControllerCompat.BEHAVIOR_SHOW_TRANSIENT_BARS_BY_SWIPE
            hide(WindowInsetsCompat.Type.systemBars())
        }
    }
}
