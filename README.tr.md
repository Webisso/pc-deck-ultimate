# WebiDeck

[English](README.md) · **Türkçe**

Android telefonunu Windows bilgisayarın için bir kontrol paneline çevirir: canlı sistem değerleri, uygulama bazlı işlem izleyici, hava durumu, medya kontrollü tam bir ses mikseri, kendi tasarladığın kısayol tablosu ve bir soundpad; hepsi PC'den kendi kurduğun bir ekran düzeninde. USB ya da Wi-Fi üzerinden çalışır; koyu, CarPlay'den esinlenen bir arayüzü vardır.

[MIT Lisansı](LICENSE) ile açık kaynak · [Webisso LLC](https://webisso.com) yapımı

![Yatay görünümde Sistem sayfası](docs/screenshots/system-landscape.png)

## İçindekiler

- [Özellikler](#özellikler)
- [Nasıl çalışır](#nasıl-çalışır)
- [Gereksinimler](#gereksinimler)
- [Başlarken](#başlarken)
- [Bağlantı](#bağlantı)
- [Deck kullanımı](#deck-kullanımı)
- [Soundpad kullanımı](#soundpad-kullanımı)
- [PC'den yönetim](#pcden-yönetim)
- [Kaynaktan derleme](#kaynaktan-derleme)
- [Proje yapısı](#proje-yapısı)
- [Protokol](#protokol)
- [Güvenlik](#güvenlik)
- [Sorun giderme](#sorun-giderme)
- [Bilinen kısıtlar](#bilinen-kısıtlar)
- [Yol haritası](#yol-haritası)
- [Webisso hakkında](#webisso-hakkında)
- [Lisans](#lisans)

## Özellikler

Uygulama beş sayfayla gelir ve düzenin tamamı PC'den değiştirilebilir: sayfa eklenir, kaldırılır, sıralanır, sıfırdan widget sayfaları kurulur ([Düzen ve widget'lar](#düzen-ve-widgetlar) bölümüne bak). Sayfalar arasında kaydırarak ya da dock'taki simgelere dokunarak geçilir (dock yatayda solda, dikeyde altta durur). Dock ayrıca saati ve bağlantı durumunu gösterir.

### 1. Sistem

Hazır gelen bir widget sayfası (aşağıya bak): saniyede bir yenilenen, her biri geçmiş grafiğiyle gelen canlı değerler:

- **İşlemci** — kullanım, model, iş parçacığı sayısı
- **Ekran kartı** — kullanım, kullanılan/toplam VRAM, sıcaklık
- **Bellek** — kullanılan, toplam, boş
- **Ağ** — indirme ve yükleme hızı, bağdaştırıcı adı, yerel IP
- **Depolama** — sürücü başına boş alan, disk okuma/yazma hızı

<p>
  <img src="docs/screenshots/system-portrait.png" width="260" alt="Dikey görünümde Sistem sayfası">
</p>

### 2. Ses

![Yatay görünümde Ses sayfası](docs/screenshots/audio-landscape.png)

- **Şu an çalan** — Windows'un geçerli medya oturumu olarak bildirdiği şey (Spotify, tarayıcı sekmesi vb.) için kapak, başlık, sanatçı, ilerleme ve önceki / oynat-duraklat / sonraki
- **Çıkış ve giriş aygıtları** — aygıt adına dokunarak varsayılan hoparlörü ya da mikrofonu değiştir
- **Ana ses ve mikrofon düzeyi** — Denetim Merkezi tarzı kalın kaydırıcılar ve sessize alma düğmeleri
- **Uygulama mikseri** — ses çıkaran her uygulama kendi kaydırıcısı ve sessiz düğmesiyle, gerçek simgesiyle listelenir

<p>
  <img src="docs/screenshots/audio-portrait.png" width="260" alt="Dikey görünümde Ses sayfası">
</p>

### 3. Deck

Kendi tasarladığın, Stream Deck tarzı bir buton tablosu.

![Yatay görünümde Deck sayfası](docs/screenshots/deck-landscape.png)

- **Profiller** — istediğin kadar, her birinin kendi tablosu var
- **Tablo boyutu** — profil başına 1–6 satır, 1–8 sütun
- **Sekiz eylem türü** — klavye kısayolu, uygulama açma, web sitesi, medya tuşu, metin yazdırma, sistem eylemi, komut, profil değiştirme
- **Buton görünümü** — etiket, yaklaşık 80 sembolden biri ya da herhangi bir emoji, on renk; uygulama butonları PC'den alınan gerçek uygulama simgesini kullanır

<p>
  <img src="docs/screenshots/deck-portrait.png" width="240" alt="Dikey görünümde Deck sayfası">
  <img src="docs/screenshots/deck-edit-portrait.png" width="240" alt="Düzenleme modunda Deck">
  <img src="docs/screenshots/deck-editor-portrait.png" width="240" alt="Buton düzenleyici">
</p>

### 4. Soundpad

Telefonda bir pad'e dokun, ses PC'de çalsın — sanal bir mikrofona, yani görüşmedeki herkes duysun.

![Yatay görünümde Soundpad sayfası](docs/screenshots/soundpad-landscape.png)

- **Dosyayı PC'den seç** — telefon PC'nin sürücü ve klasörlerinde gezer; telefona hiçbir şey kopyalanmaz
- **Ses başına ayar** — ad, ses düzeyi, renk
- **Genel ayarlar** — genel ses düzeyi, hangi aygıtın "mikrofon" sayılacağı ve sesi senin de duyup duymayacağın
- **Durdur düğmesi** — çalan tüm sesleri keser

<p>
  <img src="docs/screenshots/soundpad-portrait.png" width="260" alt="Dikey görünümde Soundpad sayfası">
  <img src="docs/screenshots/soundpad-settings-portrait.png" width="260" alt="Soundpad ayarları">
</p>

### 5. İşlemler

PC'yi şu an neyin kullandığını gösterir: her uygulama tek satırdır (bir uygulamanın süreçleri toplanır); **işlemci**, **bellek**, **ekran kartı** ve **G/Ç** hızı görünür. Üstteki düğmelerle istediğin sütuna göre sıralanır. Aynı tablo PC'de **İşlemler** sayfasındadır.

### Düzen ve widget'lar

Telefonun ekranı PC'deki **Düzen** sayfasından kurulur; yaptığın her değişiklik telefonda anında görünür.

![PC'deki düzen düzenleyici](docs/screenshots/pc-layout.png)

- **Sayfalar** — telefonun dock'undaki sayfaları ekle, kaldır, yeniden adlandır, sırala; her birine simge ve renk ver. Bir sayfa ya hazır sayfalardan biridir (Ses, Deck, Soundpad, İşlemler) ya da kendi kurduğun bir **widget sayfası**dır.
- **Izgara** — her widget sayfasının kendi ızgarası vardır: 2×2'den 24×16 hücreye kadar. Widget, ona verdiğin kadar hücre kaplar: 20×20 ızgarada 4×4'lük bir widget ekranın her yönde beşte birini doldurur.
- **Widget'lar** — listeden birine tıklayınca ilk boş yere yerleşir; ızgaraya sürükleyerek de bırakabilirsin. Widget'ı sürükleyerek taşı, köşesinden çekerek boyutlandır, sağ tıklayarak görünümünü seç. Mevcut widget'lar: saat (dijital, büyük + tarih, analog), işlemci, ekran kartı ve bellek (kart, halka, grafik, çubuk), ağ, depolama (liste, halkalar), hava durumu (şu an, saatlik, günlük), şu an çalan, ses düzeyi, en çok kaynak kullanan işlemler, sistem bilgisi, metin notu ve çözünürlük değiştirici.
- **Çözünürlük değiştirici** — bir ekranın çözünürlüğünü telefondan değiştirir. Widget'ın hangi ekranı yöneteceğini seç (birden çok ekran bağlıysa telefonda seçilmesine de bırakabilirsin). Liste görünümü Windows'un o ekran için bildirdiği çözünürlükleri gösterir; tek dokunuş görünümü seçtiğin çözünürlüğe geçer, yeniden dokununca öncekine döner.
- **Slaytlar** — bir widget sayfasında birden çok slayt olabilir. Telefonda bir sayfanın slaytları arasında yukarı-aşağı, sayfalar arasında sağa-sola kaydırılır.
- **Hava durumu** — konum PC'de bir kez seçilir (hava durumu widget'ına sağ tıkla ya da **Durum** → **Hava durumu konumu**).

### Yedek: dışa ve içe aktarma

**Durum** → **Dışa aktar** düzeni, deck profillerini, soundpad listesini ve ayarları tek bir `.webipc` dosyasına (okunabilir JSON) kaydeder. **İçe aktar** bu dosyayı geri yükler: hangi bölümlerin yükleneceğini sen seçersin ve mevcut durumun önce `%APPDATA%\WebiDeck\backups` klasörüne yedeklenir; yani içe aktarma geri alınabilir. Eşleştirme PIN'i yedeğe hiç yazılmaz.

## Nasıl çalışır

İki program var:

| Parça | Klasör | Teknoloji | Görevi |
| --- | --- | --- | --- |
| PC sunucusu | `windows/` | C# / .NET 10, WinForms tepsi uygulaması, NAudio | Değerleri okur, sesi ve medyayı yönetir, tuşlara basar, sesleri çalar |
| Telefon uygulaması | `android/` | Kotlin, Jetpack Compose, OkHttp | Arayüz; deck profillerini ve ses listesini saklar |

```mermaid
flowchart LR
    subgraph Phone["Android telefon"]
        App["WebiDeck uygulaması"]
    end
    subgraph PC["Windows PC"]
        Server["WebiDeck.exe (tepsi)"]
        Server --> Stats["Performans sayaçları / nvidia-smi"]
        Server --> Audio["Windows ses (WASAPI)"]
        Server --> Media["Medya oturumu"]
        Server --> Input["Klavye / uygulama açma / komut"]
    end
    App -- "USB: adb reverse → 127.0.0.1:8765" --> Server
    App -- "Wi-Fi: WebSocket :8765 + PIN" --> Server
    App -. "Wi-Fi keşif: UDP :8766" .-> Server
```

Telefon ve PC, küçük JSON mesajları taşıyan tek bir WebSocket üzerinden konuşur. Sunucu sistem değerlerini saniyede bir, ses ve medya durumunu ise değiştikçe gönderir; telefon komut gönderir.

## Gereksinimler

**PC**

- Windows 10 (sürüm 2004 ve sonrası) ya da Windows 11
- Çalıştırmak için [.NET 10 Desktop Runtime](https://dotnet.microsoft.com/download/dotnet/10.0), derlemek için .NET 10 SDK
- USB modu için: PC'de kurulu `adb` (Android platform-tools)
- Soundpad'in mikrofon çıkışı için: [VB-CABLE](https://vb-audio.com/Cable/) ya da [Voicemeeter](https://vb-audio.com/Voicemeeter/) gibi bir sanal ses kablosu

**Telefon**

- Android 8.0 (API 26) ve sonrası
- USB modu için: Geliştirici seçeneklerinde USB hata ayıklama açık

## Başlarken

1. **PC sunucusunu derle ve başlat** ([Kaynaktan derleme](#kaynaktan-derleme) bölümüne bak), sonra `WebiDeck.exe`'yi çalıştır. Dock'un altındaki bağlantı simgesiyle açılan **Durum** sayfası eşleştirme PIN'ini, PC'nin Wi-Fi adresini ve USB durumunu gösterir; pencereyi kapatınca sistem tepsisinde çalışmaya devam eder.
2. **Uygulamayı telefona kur:** `gradlew installDebug` ile ya da `app-debug.apk` dosyasını kopyalayarak.
3. **Uygulamayı aç.** USB kablosu takılıysa birkaç saniye içinde kendiliğinden bağlanır. Wi-Fi'de PC'yi kendisi bulur ve PIN'i bir kez sorar.

Sunucu penceresindeki **"Windows açılışında başlat"** kutusunu işaretlersen oturum açıldığında tepside kendiliğinden başlar.

## Bağlantı

Uygulama sırayla şunları dener: USB, elle girilen adres, son bağlandığı PC, ağda bulduğu PC'ler. Bağlantı koparsa denemeye devam eder.

| | USB | Wi-Fi |
| --- | --- | --- |
| Kurulum | Kabloyu tak, telefonda USB hata ayıklamaya izin ver | Telefon ve PC aynı ağda olsun |
| PIN | Gerekmez | 6 haneli, sunucu penceresinde yazar |
| Nasıl | Sunucu `adb reverse` çalıştırır; telefonun `127.0.0.1:8765` adresi PC'ye ulaşır | Telefon UDP 8766'ya yayın yapar, sonra TCP 8765'e WebSocket açar |
| Dock simgesi | USB simgesi | Wi-Fi simgesi |

Dock'taki yuvarlak durum simgesine dokununca bağlantı ayarları açılır; PIN'i ya da sabit bir IP adresini buradan girersin. Yeşil bağlı, turuncu aranıyor, kırmızı PIN eksik ya da yanlış demektir.

Sunucu `adb.exe`'yi `WebiDeck.exe`'nin yanında, `ANDROID_HOME` / `ANDROID_SDK_ROOT` içinde, bilinen Android SDK konumlarında ve `PATH` üzerinde arar. Başka bir yeri göstermek için ayar dosyasındaki `AdbPath` değerini doldur.

## Deck kullanımı

Düzenleme moduna girmek için **Düzenle**'ye dokun. Buton eklemek ya da değiştirmek için bir hücreye dokun, satır ve sütun sayısını artı/eksi düğmeleriyle ayarla, profil eklemek, yeniden adlandırmak ya da silmek için üstteki düğmeleri kullan. Bir butonu taşımak için üstüne basılı tut, sonra başka bir hücreye sürükle; dolu bir hücreye bırakırsan ikisi yer değiştirir. İşin bitince **Bitti**'ye dokun.

| Eylem | Ne girersin | PC'de ne olur |
| --- | --- | --- |
| Kısayol | Değiştirici tuşlar + bir tuş, ör. `ctrl+shift+s` | Tuş kombinasyonuna basılır |
| Uygulama | PC'nin Başlat menüsü listesinden seç ya da yol yaz | Uygulama, dosya ya da `ms-settings:` bağlantısı açılır |
| Web | Bir adres, ör. `youtube.com` | Varsayılan tarayıcıda açılır |
| Medya | Oynat/duraklat, sonraki, önceki, ses +/−, sessiz | Geçerli medya oturumuna gönderilir |
| Metin | Herhangi bir metin | Odaktaki pencereye yazılır |
| Sistem | Kilitle, uyku, ekranı kapat | PC bunu yapar |
| Komut | Bir komut satırı | `cmd /c` ile gizli çalıştırılır |
| Profil | Başka bir profil | Telefonda profil değişir (PC'ye bir şey gönderilmez) |

Tabloyu küçültünce sığmayan butonlar silinmez, gizlenir; tabloyu büyütünce geri gelirler.

## Soundpad kullanımı

Windows bir programın gerçek mikrofona ses basmasına izin vermez. Bu yüzden soundpad sesi bir **sanal ses kablosuna** çalar, sohbet uygulaman da o kablonun öbür ucunu dinler.

1. PC'ye VB-CABLE ya da Voicemeeter kur.
2. Uygulamada Soundpad sayfasını aç, ayar simgesine dokun ve **"Mikrofona giden aygıt"** altında kablonun çalma ucunu seç: `CABLE Input` ya da `Voicemeeter Input`.
3. Discord'da, oyunda ya da kullandığın uygulamada mikrofon olarak kablonun kayıt ucunu seç: `CABLE Output` ya da `Voicemeeter Out B1`.
4. Kendi sesinin de aynı yoldan gitmesi için gerçek mikrofonunu da kabloya yönlendir (Voicemeeter'da donanım girişini B1'e gönder).

Sesi kendin de varsayılan hoparlörden duymak için **Kendi mikrofonun da aynı aygıtta.** PC uygulamasının Soundpad sayfasında **Ayarlar**'ı açıp **"Mikrofonum"** altından gerçek mikrofonunu seç. WebiDeck sesini de kabloya aktarır; böylece kablonun kayıt ucu hem seni hem soundpad'i taşır ve sohbet uygulamasında tek bir mikrofon seçmen yeter. Kurulu bir kablo varsa WebiDeck onu kendiliğinden seçer; yoksa ayarlar penceresinde VB-CABLE indirme bağlantısı görünür.

**"Kendim de duyayım"** açık kalsın. Kablo seçilmemişse sesler yalnızca hoparlörden çalar.

Ses eklemek için **Ses ekle**'ye (ya da **Düzenle**, sonra **+**) dokun, PC'deki dosyaya git ve üstüne dokun. Düzenleme modunda bir tuşa basılı tutup başka bir tuşun üstüne sürükleyerek sırayı değiştirebilirsin. Windows Media Foundation'ın açabildiği biçimler desteklenir: mp3, wav, m4a, aac, wma ve flac. Bir sesi çalmak, o an çalanı durdurur ve yenisini baştan başlatır; sesler üst üste binmez.

## PC'den yönetim

Ayar yapmak için telefonu elinize almanız gerekmez. PC penceresi telefondaki uygulamayla aynı görünümdedir (aynı duvar kâğıdı, dock ve butonlar) ve soldaki dock'tan seçilen beş sayfası, ayrıca dock'un altındaki bağlantı simgesinin arkasında bir durum sayfası vardır:

![PC uygulamasının Deck sayfası](docs/screenshots/pc-deck.png)

<p align="center">
  <img src="docs/screenshots/pc-soundpad.png" width="520" alt="PC uygulamasının Soundpad sayfası">
  <img src="docs/screenshots/pc-button-editor.png" width="300" alt="PC'de buton düzenleyici">
</p>
- **Ses** — telefondaki ses sayfasının PC'deki hali: kapak resmiyle şu an çalan ve önceki / oynat-duraklat / sonraki, çıkış ve giriş aygıtı ile ses düzeyi ve sessize alma, uygulama bazlı mikser.
- **Deck** — profil oluşturma, yeniden adlandırma ve silme, ızgara boyutunu değiştirme; herhangi bir hücreye tıklayıp butonu düzenleme (etiket, eylem, simge, renk). Bir butonu başka bir hücreye sürükleyerek taşıyabilirsiniz; dolu bir hücreye bırakırsanız ikisi yer değiştirir. Sağ tıkla düzenleme ve silme. Kısayollar tuşa basılarak yakalanabilir, uygulamalar Başlat menüsü listesinden ya da gözatarak seçilebilir.
- **Soundpad** — telefondakiyle aynı tuş ızgarası: tuşa tıklayınca ses çalar, sürükleyerek sıralanır, sağ tıkla (ya da **Düzenle** açıkken) ad, ses düzeyi ve renk düzenlenir. Sesler normal dosya penceresiyle eklenir (birden çok dosya seçilebilir). **Ayarlar** düğmesi ayarlar penceresini açar: kablo aygıtı, mikrofon aktarımı, kendini duyma ve genel ses düzeyi.
- **İşlemler** — telefondakiyle aynı tablo: uygulama başına işlemci, bellek, ekran kartı ve G/Ç; üstte sistem toplamları.
- **Düzen** — telefonun ekran düzeni: sayfalar, slaytlar, ızgara boyutu ve widget'lar ([Düzen ve widget'lar](#düzen-ve-widgetlar) bölümüne bak).
- **Durum** — dock'un altındaki bağlantı simgesine tıklayınca açılır: bağlantı durumu, eşleştirme PIN'i, Wi-Fi adresi, USB durumu, açılışta başlatma seçeneği, hava durumu konumu ve yedek dışa / içe aktarma. İlk çalıştırmada kendiliğinden açılır.

Her şey iki yönde eşitlenir:

- PC'de yapılan değişiklik bağlı tüm telefonlarda anında görünür; telefonda yapılan değişiklik de PC penceresine ve diğer telefonlara yansır.
- Ana kopya PC'de durur; sonradan bağlanan telefon güncel profilleri ve sesleri kendiliğinden alır.
- Telefon bağlı değilken telefonda düzenleme yaparsanız, bir sonraki bağlantıda bu değişiklikler PC'ye gönderilir.
- **Telefonda göster** bağlı telefonları o profile, sayfaya ya da slayta geçirir.

Düzenlemeler profil setinin ya da ses listesinin tamamını değiştirir ve son yazan kazanır: aynı anda hem PC'de hem de bağlı olmayan bir telefonda değişiklik yaparsanız, telefon yeniden bağlandığında telefondaki sürüm geçerli olur.

## Kaynaktan derleme
**PC sunucusu** — .NET 10 SDK gerekir:

```powershell
cd windows
dotnet build -c Release
```

Çıktı: `windows\bin\Release\net10.0-windows10.0.19041.0\WebiDeck.exe`. Önce çalışan kopyayı tepsiden kapat, yoksa derleme dosyanın üzerine yazamaz.

**Android uygulaması** — JDK 17 ya da üstü ve Android SDK (platform 35, build-tools 36.0.0) gerekir:

```powershell
cd android
.\gradlew.bat installDebug
```

Gradle'ın Android SDK'nın yerini bilmesi gerekir: `ANDROID_HOME` ortam değişkenini ayarla ya da içinde `sdk.dir=<SDK yolu>` yazan bir `android/local.properties` dosyası oluştur. Gradle, `JAVA_HOME`'un gösterdiği JDK ile çalışır.

Sürüm APK'sı için `.\gradlew.bat assembleRelease` çalıştır. Depoda sürüm anahtarı (keystore) yoktur; sürüm derlemeleri yerel hata ayıklama anahtarınla imzalanır. Bir mağazada yayımlamadan önce `android/app/build.gradle.kts` içine kendi imza ayarını ekle.

Hazır derlenmiş dosyalar [Releases](https://github.com/Webisso/pc-deck-ultimate/releases) sayfasındadır.

## Proje yapısı

```
windows/
  WebiDeck.csproj
  src/
    Program.cs     tepsi simgesi, ana pencere, dock ve durum sayfası
    ProcessPanel.cs  işlemler sayfası
    LayoutPanel.cs sayfa / slayt / widget düzenleyici, sayfa ve hava durumu pencereleri
    Layout.cs      düzen belgesi: sayfa türleri, widget türleri, varsayılan düzen
    Backup.cs      .webipc dışa ve içe aktarma
    AudioPanel.cs  ses sayfası: şu an çalan, aygıtlar ve uygulama mikseri
    DeckPanel.cs   deck sayfası: profiller, ızgara, sürükle-bırak butonlar
    SoundPanel.cs  soundpad sayfası: tuş ızgarası ve ayarlar penceresi
    Dialogs.cs     buton düzenleyici, ses düzenleyici, uygulama seçici
    Ui.cs          PC penceresinin ortak renkleri ve denetimleri
    SyncStore.cs   profillerin ve seslerin ana kopyası, telefonlarla eşitlenir
    Server.cs      WebSocket sunucusu, mesaj yönlendirme, yayın döngüleri, UDP keşif
    Stats.cs       işlemci / ekran kartı / bellek / disk / ağ ölçümleri
    Processes.cs   uygulama başına işlemci, bellek, ekran kartı ve G/Ç
    Weather.cs     Open-Meteo'dan hava durumu
    Displays.cs    ekranlar, desteklenen çözünürlükler, çözünürlük değiştirme
    Favicon.cs     web adresi butonları için site simgeleri
    Audio.cs       aygıtlar, ses düzeyleri, uygulama oturumları, varsayılan aygıt değiştirme
    Media.cs       çalan parça bilgisi, kapak resmi, oynatma kontrolleri
    Input.cs       tuş basma, metin yazma, deck eylemleri
    Shell.cs       uygulama simgeleri ve Başlat menüsü listesi
    Soundpad.cs    ses çalma ve dosya gezgini
    AdbBridge.cs   USB modu için `adb reverse` bağlantısını ayakta tutar
    Config.cs      ayarlar ve günlük dosyası

android/app/src/main/java/com/webisso/webideck/
  MainActivity.kt
  net/DeckClient.kt       bağlantı, keşif, yeniden bağlanma, tüm canlı durum
  data/Models.kt          mesaj ayrıştırma ve biçimlendirme yardımcıları
  data/DeckStore.kt       deck profilleri (yerel kopya, PC ile eşitlenir)
  data/SoundStore.kt      soundpad listesi (yerel kopya, PC ile eşitlenir)
  data/Layout.kt          ekran düzeni (PC'den gelir), işlem ve hava durumu modelleri
  ui/Root.kt              düzenden kurulan dock ve sayfalar, bağlantı penceresi
  ui/WidgetPage.kt        widget sayfaları: ızgara, slaytlar, dikey akış
  ui/Widgets.kt           widget'lar
  ui/DisplayWidget.kt     çözünürlük değiştirici widget'ı
  ui/ProcsScreen.kt       işlemler sayfası
  ui/AudioScreen.kt       ses sayfası
  ui/DeckScreen.kt        deck sayfası
  ui/DeckEditor.kt        buton düzenleyici ve uygulama seçici
  ui/SoundpadScreen.kt    soundpad sayfası, dosya gezgini, soundpad ayarları
  ui/Components.kt        kartlar, kaydırıcılar, göstergeler, pencereler
  ui/Symbols.kt           deck butonları için sembol seti
```

Sunucu ayarları `%APPDATA%\WebiDeck\config.json`, ekran düzeni `layout.json`, deck profilleri `deck.json`, ses listesi `sounds.json`, günlük ise `log.txt` dosyasındadır; hepsi aynı klasördedir. Uygulamanın eski adından kalan bir klasör (`%APPDATA%\PCDeck`) varsa içeriği ilk açılışta buraya kopyalanır; eski klasöre dokunulmaz.

## Protokol

Her mesaj, türünü `t` alanında taşıyan bir JSON nesnesidir. Bağlantı telefondan gelen `hello` ve sunucudan dönen `welcome` ya da `denied` ile başlar.

| Yön | `t` | Amaç |
| --- | --- | --- |
| telefon → PC | `hello` | Ad ve PIN |
| PC → telefon | `stats` | Sistem değerleri, saniyede bir |
| PC → telefon | `procs` | Uygulama başına işlemci, bellek, ekran kartı ve G/Ç, iki saniyede bir |
| PC → telefon | `weather` | Anlık hava durumu, saatlik ve günlük tahmin, değiştikçe |
| PC → telefon | `displays` | Ekranlar, o anki modları ve desteklenen çözünürlükler, değiştikçe |
| telefon → PC | `display_set` | Bir ekranın çözünürlüğünü değiştirir (başarısız olursa `display_err` döner) |
| PC → telefon | `audio` | Aygıtlar, ses düzeyleri ve uygulama oturumları, değiştikçe |
| PC → telefon | `media`, `art` | Çalan parça bilgisi ve kapak resmi |
| telefon → PC | `vol`, `mute`, `setDevice` | Ses kontrolü |
| telefon → PC | `media` | Oynatma komutu |
| telefon → PC | `action` | Deck eylemi çalıştır |
| iki yön | `apps`, `icon` | Başlat menüsü listesi ve uygulama simgeleri |
| iki yön | `ls` | Dosya gezgini için klasör listesi |
| telefon → PC | `sp_play`, `sp_stop`, `sp_set` | Soundpad çalma ve ayarlar |
| PC → telefon | `sp_cfg`, `sp_err` | Soundpad ayarları ve çalma hataları |
| PC → telefon | `sync` | Ekran düzeninin, deck profil setinin ya da ses listesinin tamamı (bağlanınca ve her değişiklikte) |
| telefon → PC | `sync_set` | Telefonda düzenlenen profil seti ya da ses listesi |
| PC → telefon | `nav` | Bir sayfayı (türüyle ya da kimliğiyle) gösterir; istenirse slayta ya da profile geçirir |

## Güvenlik

WebiDeck, güvendiğin bir ev ağı için tasarlandı. PC'de tuşlara basabilir, komut çalıştırabilir ve klasör içeriklerini okuyabilir; bu yüzden:

- Wi-Fi bağlantıları 6 haneli PIN'i sunmak zorundadır. PIN'i değiştirmek için sunucu penceresindeki **"PIN'i yenile"** düğmesini kullan.
- USB bağlantıları `adb reverse` ile yerel döngü adresinden gelir ve PIN'siz kabul edilir.
- Sunucu, tarayıcıların gönderdiği `Origin` başlığını taşıyan bağlantıları reddeder; yani bir web sayfası sunucuya ulaşamaz.
- Trafik **şifrelenmez**. 8765 numaralı portu internete açma ve denetiminde olmayan bir ağda kullanma.

## Sorun giderme

| Belirti | Bakılacaklar |
| --- | --- |
| USB'de "PC'ye bağlanılıyor…" yazısında kalıyor | `WebiDeck.exe` çalışıyor mu? Telefonda USB hata ayıklamaya izin verildi mi? Sunucu penceresindeki USB satırı köprünün etkin olduğunu söylüyor mu? |
| Wi-Fi'de bağlanmıyor | Windows Güvenlik Duvarı'nda `WebiDeck.exe`'ye özel ağlar için izin ver; iki cihazın aynı ağda olduğunu kontrol et; bağlantı ayarlarına PC'nin IP adresini elle yaz |
| "PIN gerekli" | Sunucu penceresindeki PIN'i gir |
| Sunucu portun açılamadığını söylüyor | 8765'i başka bir program kullanıyor; ayar dosyasındaki `Port` değerini değiştir |
| İşlemci sıcaklığı yok | Beklenen durum — aşağıya bak |
| Soundpad çalıyor ama kimse duymuyor | Sohbet uygulamasının mikrofonu kablonun kayıt ucu olmalı ve soundpad ayarlarında bir kablo aygıtı seçilmiş olmalı |
| "Kendim de duyayım" bir şey değiştirmiyor ya da kendi sesini duyuyorsun | Soundpad'in aygıtı aynı zamanda Windows'un varsayılan hoparlörü (Voicemeeter'da sık görülür); soundpad PC'nin diğer bütün sesleriyle aynı kanalı paylaşıyor. Windows'un varsayılan çıkışını gerçek hoparlörün ya da kulaklığın yap, sanal aygıtı yalnızca soundpad'e bırak — Voicemeeter'da Virtual Input şeridinde **B**'yi aç, **A**'yı kapat. Bu durumda soundpad ayarlar penceresi turuncu bir uyarı gösterir |
| Discord soundpad seslerini kesiyor ya da bozuyor | Gürültü engelleme (Krisp) konuşma olmayan her şeyi gürültü sayar. Ses ve Görüntü ayarlarında gürültü engellemeyi kapat, yankı engellemeyi ve otomatik kazanç kontrolünü kapat, giriş hassasiyetini elle ayarla |
| Bir ses çalmıyor | Soundpad sayfasının üstünde kırmızı bir hata satırı çıkar; biçim Windows tarafından desteklenmiyor olabilir |
| Derleme "Unable to establish loopback connection" hatası veriyor | Gradle'ı çalıştırmadan önce `TEMP` ve `TMP` değişkenlerini kısa, boşluksuz bir yola ayarla |

## Bilinen kısıtlar

- **İşlemci sıcaklığı** çoğunlukla gelmez; Windows bunu çekirdek sürücüsü olmadan vermez. Ekran kartı sıcaklığı NVIDIA kartlarda gösterilir.
- **Ekran kartı ayrıntıları** en eksiksiz NVIDIA'da gelir (`nvidia-smi` üzerinden); diğer üreticilerde kullanım ve bellek Windows performans sayaçlarından alınır.
- **Uygulama başına ağ kullanımı** ayrı gösterilmez: İşlemler sayfasındaki **G/Ç** sütunu uygulamanın toplam giriş/çıkışıdır (disk ve ağ birlikte). Windows, uygulama başına ağ trafiğini yalnızca yönetici yetkili araçlara verir.
- **Widget düzenleri yatay ekran için tasarlanır.** Dikeyde bir sayfanın widget'ları ızgaradaki yerlerini korumaz; okuma sırasıyla iki sütuna akar.
- **Hava durumu için PC'de internet gerekir.** Veri Open-Meteo'dan gelir; yalnızca seçtiğin konumun koordinatları gönderilir.
- **Yedekler soundpad seslerini dosya yolu olarak saklar**, ses dosyalarının kendisini değil.
- **Arayüz dili** yalnızca Türkçe.
- **ogg / opus** dosyaları gezginde görünür ama Windows'ta kurulu çözücülere bağlı olarak çalmayabilir.

## Yol haritası

WebiDeck şu an bir Android telefonu bir Windows PC ile eşleştiriyor. İleriki sürümler için planlananlar:

- **macOS desteği** — aynı telefon uygulamasının bir Mac'i de yönetebilmesi için Mac sunucusu
- **iOS desteği** — uygulamanın iPhone ve iPad sürümü

## Webisso hakkında

WebiDeck, **Webisso LLC** tarafından geliştirilmekte ve sürdürülmektedir.

Kendi projen için alan adı mı lazım? [webisso.com](https://webisso.com) adresinden alabilirsin.

## Lisans

WebiDeck, [MIT Lisansı](LICENSE) ile yayımlanan açık kaynak bir yazılımdır.

Telif hakkı © 2026 [Webisso LLC](https://webisso.com)
