<div align="center">
  <img src="assets/banner.png" alt="Age of the Ring — 60+ FPS & Ultra Optimizer Pack Banner" width="100%"/>

  <br/><br/>

  [![Latest Release](https://img.shields.io/github/v/release/cengizmandros/AotR-60FPS-Ultra-Pack?style=for-the-badge&logo=github&label=S%C3%9CR%C3%9CM%20%2F%20RELEASE&color=c89128&labelColor=0b1620)](https://github.com/cengizmandros/AotR-60FPS-Ultra-Pack/releases/latest)
  [![Download Setup](https://img.shields.io/badge/%C4%B0ND%C4%B0R%20%2F%20DOWNLOAD-TEK%20TIK%20KURULUM%20(.ZIP)-e55312?style=for-the-badge&logo=windows&labelColor=0b1620)](https://github.com/cengizmandros/AotR-60FPS-Ultra-Pack/releases/latest/download/AotR-60FPS-Ultra-Pack.zip)
  [![FPS](https://img.shields.io/badge/FPS-60%20%2F%20120%20%2F%20165%20(1x%20HIZ)-2a9d8f?style=for-the-badge&labelColor=0b1620)](#)
  [![License](https://img.shields.io/badge/L%C4%B0SANS-GPL--3.0-3d7ea6?style=for-the-badge&labelColor=0b1620)](LICENSE)

  <br/>

  <h3><a href="#-türkçe-rehber">🇹🇷 Türkçe Rehber</a> &nbsp;•&nbsp; <a href="#-english-guide">🇬🇧 English Guide</a> &nbsp;•&nbsp; <a href="https://github.com/cengizmandros/AotR-60FPS-Ultra-Pack/releases/latest">⬇️ Tek Tık İndir / Download</a></h3>
</div>

---

## 🇹🇷 Türkçe Rehber

**Age of the Ring Standalone (v9.x / v10.0+)** modunu güncel Windows 10/11 sistemlerde (Ryzen / Intel Core Ultra, RTX 40 / 50 serisi ekran kartları) oynarken yaşanan **başlangıç çökmesini (`Runtime Error! game.dat`) çözen**, **oyun hızını kesinlikle 2x yapmadan (%100 orijinal 1x hızda) 60 / 120 / 165 FPS kilidini açan** ve **DXVK üzerinden 16x Doku Netleştirme + Keskinleştirme** sağlayan açık kaynaklı tek tık optimizasyon paketidir.

### Neleri Çözer ve Ekler?

1. **Modern İşlemci `Microsoft Visual C++ Runtime Error! (game.dat+0x006cac78)` Çökme Çözümü**
   * **Sorunun kök nedeni:** Age of the Ring Standalone, ayarları eski `My The Lord of the Rings...` klasörü yerine `%APPDATA%\Age of the Ring\Options.ini` konumundan okur. İlk kurulumda bu dosya yoksa `game.dat`, donanım gücünü ölçmek için 2005 yılından kalma dahili CPU hız testini (BYTEmark matris testi) çalıştırır. Modern yüksek hızlı işlemcilerde bu test bellek taşması (`0xc0000005` / `0x006cac78`) yaparak `Options.ini` oluşturamadan her açılışta çöker.
   * **Çözüm:** Kurulum betiği ve başlatıcı, monitör çözünürlüğünüzü otomatik algılayıp doğru klasöre temiz **UltraHigh** `Options.ini` oluşturarak bozuk 2005 CPU testini tamamen devre dışı bırakır.

2. **Sıfır Çakışmalı Gerçek 60 / 120 / 165 FPS (`%100 Orijinal 1x Oyun Hızı`)**
   * Normalde SAGE motorunda (`gamedata.ini`) FPS sınırını 30'dan 60'a çekmek askerleri ve inşaatları **2 kat hızlandırır (2x fast-forward)**.
   * Bu paket, [TheeHorse/SAGE-Unlocked](https://github.com/TheeHorse/SAGE-Unlocked) bellek kancasını kullanarak oyun mantığını ve bot yapay zekâsını gerçek zaman saatine (**sabit 200 ms / saniyede 5 mantık adımı = 1x orijinal hız**) kilitler; yalnızca görüntü çizimini, animasyon saatini ve kamera kaydırma hızını monitörünüzün Hz değerine (**60, 75, 90, 120, 135, 165 FPS**) yükseltir.
   * **AotR Launcher, Tacitus ve DXVK ile Sıfır Çakışma:** `rotwk` klasörüne hiçbir yabancı DLL atılmaz (`dinput8.dll` Tacitus / BFME Online ve `d3d9.dll` DXVK dosyalarına dokunulmaz). Yama ayrı bir `FPS_Unlocker` klasöründen harici bellek enjeksiyonuyla uygulandığı için **AotR Launcher dosyaları silmez** ve `Changes Detected` hatası vermez.

3. **Derin BFME2/AotR Motor Yamaları, Savaş Darboğazı & Windows 11 Optimizasyonu (`v1.3.0 Yeni!`)**
   * **`ParticleSystemManager` 30 Hz Simülasyon Kancası (`0x005F517A`):** Standart 60 FPS açıcılarda BFME2'nin parçacık yöneticisi çizilen kare sayısıyla tetiklendiği için ateş, ok izleri, meşale, duman ve büyüler saniyede 60 kez (**2 kat fazla CPU yükü ve 2 kat hızlı yaşlanma**) hesaplanıyordu. `v1.3.0` bu yöneticiyi RAM'de orijinal 30 Hz saatine kenetleyerek **kalabalık savaşlardaki parçacık CPU yükünü %50 düşürür** (çizim yine 60+ FPS akıcılığında kalır).
   * **Kesirli Kare Sınırlayıcı (`0x0063A1AD`) & Kuşatma Kule/Mancınık Yumuşatma (`0x004B6F86`):** BFME2'nin `1000/60 = 16.67 ms` süresini `16 ms` (`62.5 FPS`) olarak kesip 60 Hz monitörle çatışmasını kesirli bakiye aktarımıyla (`16, 17, 17 ms = tam 60.00 FPS`) düzeltir; mancınık, balista ve kulelerin 60 FPS'te yaşadığı `interp == 1.0` çift sıçrama takılmasını giderir.
   * **DXVK Tear-Free Mailbox (Fast Sync) + 1-Kare Gecikme Kuyruğu:** Tam ekranda klasik 60 Hz VSync açıkken kalabalık savaşta tek bir kare `16.7 ms` yerine `17.2 ms` sürdüğü an FPS aniden **60'tan 30'a çakılıp** şiddetli teklemeye yol açar. `d3d9.presentInterval = 0` + `dxvk.tearFree = True` + `d3d9.maxFrameLatency = 1` ile hem **ekran yırtılması olmaz** hem de yoğun savaşta FPS 30'a çakılmak yerine pürüzsüzce 55-60 bandında akar.
   * **`WINXPSP3` Tek Çekirdek Kilidi Kırma & `EcoQoS` Kapatma:** Tüm işlemci izleklerini açar, `game.dat`'a Yüksek CPU / SSD I/O / RAM önceliği verir, Windows 11 güç kısıtlamasını kapatır ve `1.0 ms` çekirdek zamanlayıcısını kilitler.
   * **Savaş-Ultra (`Battle-Ultra v1.3`) Profili:** En yüksek kaliteli ana asker modellerini (`ModelLOD = High`, uzak tabur kırpma aktif), **Ultra** zırh shader'larını ve yüksek dokuları korurken; tek CPU çekirdeğine tüm orduları her karede ikinci kez çizdiren 3D gölge haritası geçişi yerine asker zemin gölgelerini (`ShadowLOD = Low`) ve maksimum tabur iskelet paylaşımını (`AnimationLOD = Low`) kullanarak 4 ordulu dev savaşlarda çizim çağrılarını yarı yarıya azaltır.

4. **DXVK Vulkan Fastpath, Ultra Keskinleştirme & `Alt + Tab` Koruması**
   * `4096 MB` bellek tavanı (`d3d9.maxAvailableMemory = 4096`), hızlı hedef temizleme (`lenientClear = True`), çok çekirdekli arka plan shader derleme ve kalıcı savaş shader önbelleği (`trackPipelineLifetime = False`) ile savaş ortası takılmalarını ve RAM çökmelerini önler.
   * **`16x Anisotropic Filtering`** (`d3d9.samplerAnisotropy = 16`) ve **`-0.5 Mipmap LOD Bias`** ile uzaktaki zeminleri, kaleleri ve zırh dokularını keskinleştirir.
   * **`d3d9.countLosableResources = False`** ile tam ekranda `Alt + Tab` dönüşündeki DirectX cihaz sıfırlama donmasını önler. *(Not: İlk açılıştaki 3 saniyelik intro videosu oynarken `Alt + Tab` yapmayın; `ESC` / `Boşluk` ile introyu geçtikten sonra rahatça `Alt + Tab` yapabilirsiniz.)*

### Tek Tık Kurulum

1. Sağ taraftaki **[Releases](../../releases)** bölümünden en güncel `.zip` paketini indirin ve bir klasöre çıkartın (veya repoyu klonlayın).
2. **`Kurulum_Setup.bat`** dosyasına çift tıklayın.
   * Oyunun kurulu olduğu klasörü, ekran çözünürlüğünüzü ve monitör Hz değerinizi otomatik bulur.
   * Masaüstünüze resmi yüzük ikonuyla **`Age of the Ring (60 FPS)`** kısayolunu oluşturur.
3. Oyuna girmek için masaüstündeki **`Age of the Ring (60 FPS)`** kısayoluna çift tıklayın!
   * *İpucu (Launcher üzerinden Submod / Hikâye seçerek girmek için):* Önce normal **AotR Launcher**'ı açın, sonra **`Age of the Ring (60 FPS)`** kısayoluna tıklayıp Launcher'dan **`LAUNCH GAME`**'e basın.
   * *Online maçlar için:* Senkron (Out-of-Sync) riski olmaması için online maça girerken sadece normal AotR Launcher'ı kullanın; diskteki orijinal oyun dosyalarınız %100 temiz kalır.
   * *Kaldırmak için:* **`Kaldir_Uninstall.bat`** dosyasına çift tıklamanız yeterlidir.

### Bonus: RTX Ekran Kartlarında Yapay Zekâlı Süper Çözünürlük (`DLDSR`)
Oyun 32-bit DX9 olduğu için doğrudan oyun içi DLSS desteklemez; ancak RTX kartınız bu oyunda çok düşük yükte çalıştığı için **NVIDIA Denetim Masası → 3D Ayarlarının Yönetilmesi → DSR - Çarpanlar** altından **`2.25x DL` (DLDSR)** seçeneğini açıp `%APPDATA%\Age of the Ring\Options.ini` içindeki `Resolution` değerini yeni DLDSR çözünürlüğünüze (ör. `1080p` ekranda `2880 1620`) çekerseniz, Tensor çekirdekleriyle tüm tırtıkları yok edilmiş 4K kalitesinde görüntü alabilirsiniz.

---

## 🇬🇧 English Guide

An open-source, one-click optimization & fix pack for **Age of the Ring Standalone (v9.x / v10.0+)** on modern Windows 10/11 PCs. It **fixes the instant startup `Runtime Error! game.dat` crash on fast modern CPUs**, **unlocks smooth 60 / 120 / 165 FPS at exact 1.0x normal game speed** (no 2x fast-forward bug!), and **enhances visuals & stability via DXVK (`16x Anisotropic Filtering`, `-0.5 LOD Sharpening`, `3900 MB VRAM`, and `Alt + Tab` reset protection)**.

### What Does It Fix & Improve?

1. **Fixes Modern CPU Startup Crash (`Microsoft Visual C++ Runtime Library — game.dat+0x006cac78`)**
   * **Root Cause:** Age of the Ring Standalone reads `Options.ini` from `%APPDATA%\Age of the Ring\Options.ini`. On a fresh install where `Options.ini` does not exist yet, `game.dat` runs a built-in 2005 CPU benchmark (`GameLODManager` BYTEmark matrix test) that overflows its heap buffer (`0xc0000005` at `game.dat+0x006cac78`) on modern high-speed CPUs before `Options.ini` can ever be written.
   * **Fix:** Automatically detects your native DPI-aware screen resolution and writes a clean `UltraHigh` `Options.ini` in the standalone AppData path so `game.dat` skips the broken 2005 benchmark completely.

2. **Zero-Conflict 60 / 120 / 165 FPS at Exact 1x Game Speed**
   * Raising `FramesPerSecondLimit` in `gamedata.ini` makes SAGE engine games run in 2x/4x fast-forward.
   * Powered by [TheeHorse/SAGE-Unlocked](https://github.com/TheeHorse/SAGE-Unlocked), `AotR_60FPS.exe` keeps logic simulation and AI locked to real-time (`200 ms` / 5 logic ticks per second = **1.0x stock speed**) while unlocking rendering, W3D animations, camera scrolling, and UI responsiveness to match your monitor (`60, 75, 90, 120, 135, 165 FPS`).
   * **Zero Conflict with AotR Launcher, Tacitus (`dinput8.dll`), or DXVK (`d3d9.dll`):** No extra DLLs are placed inside `rotwk\`. Memory patching is performed externally from `FPS_Unlocker\`, so the AotR Launcher never deletes the unlocker and never triggers `Changes Detected` loops.

3. **Deep BFME2/AotR Engine Hooks, Battle Unbottlenecking & Tear-Free Frame Pacing (`New in v1.3.0!`)**
   * **`ParticleSystemManager` 30 Hz Simulation Throttle (`0x005F517A`):** In BFME2/RotWK, `ParticleSystemManager::update()` checks the drawn frame counter (`TheGameClient->getFrame()`), causing fire, flaming arrows, smoke, dust, and spells to simulate twice as often at 60 FPS (2x single-core CPU particle load and 2x fast aging). `v1.3.0` hooks `0x005F517A` in RAM with a 30 Hz frame clock — **cutting battle CPU particle simulation work by 50%** while rendering smoothly at 60+ FPS.
   * **Fractional Frame-Limiter Carry-Over (`0x0063A1AD`) & Siege Turret Smoothing (`0x004B6F86`):** Replaces BFME2's `__ftol2` truncation (`16.67 ms -> 16 ms = 62.5 FPS`) with fractional remainder carry-over (`16, 17, 17 ms = exact 60.00 FPS`), and fixes catapult/ballista/tower bone snapping on consecutive `interp == 1.0` frames.
   * **DXVK Tear-Free Mailbox (`Fast Sync`) + 1-Frame Latency Queue:** Prevents 60 Hz Fullscreen FIFO VSync from instantly halving framerate from **60 FPS straight down to 30 FPS** whenever a heavy battle frame takes `17.1 ms` instead of `16.6 ms`, delivering tear-free pacing without VBlank halving judder.
   * **Breaks `WINXPSP3` Single-Core Affinity Lock & Disables Windows 11 `EcoQoS`:** Frees `game.dat`, DXVK Vulkan worker threads, and Miles Audio across all CPU threads, applies Kernel `PerfOptions` (`High CPU`, `High Disk I/O`, `Max RAM Page Priority`), disables `ProcessPowerThrottling`, and holds a `1.0 ms` multimedia timer.
   * **Battle-Ultra v1.3 Profile:** Retains top-tier base meshes (`ModelLOD = High` with W3D distant horde sub-object culling enabled at `0x4B24D0`), `UltraHigh` shaders, and `High` textures + `16x AF`, while enabling tier-0 horde bone-matrix sharing (`AnimationLOD = Low`) and unit ground shadow decals (`ShadowLOD = Low`) to eliminate redundant full-scene 3D shadow CPU geometry passes in massive 4-army clashes.

4. **DXVK Vulkan Fastpath, Ultra Texture Sharpening & Fullscreen `Alt + Tab` Fix**
   * Configures `4096 MB` memory ceiling, `lenientClear = True` fastpath, multi-threaded async shader compilation, persistent pipeline caching (`trackPipelineLifetime = False`), `16x Anisotropic Filtering`, `-0.5` mipmap LOD sharpening, and `d3d9.countLosableResources = False` (preventing D3D9 `Device::Reset` hangs when Alt-Tabbing after the startup intro video).

### One-Click Installation

1. Download the latest `.zip` from **[Releases](../../releases)** and extract it (or clone this repository).
2. Double-click **`Kurulum_Setup.bat`**.
   * Automatically locates your Age of the Ring Standalone installation, monitor resolution, and refresh rate, and creates the **`Age of the Ring (60 FPS)`** shortcut on your Desktop.
3. Launch the game anytime via the **`Age of the Ring (60 FPS)`** Desktop shortcut!
   * *Note for Online Multiplayer:* For BFME Online matches, launch directly through the standard AotR Launcher to remain at stock 30 FPS and avoid potential multiplayer desyncs. Because zero game files on disk are modified, switching back and forth requires no file changes.
   * *To build from source:* Run `build.bat` (uses Windows's built-in `.NET Framework 4` `csc.exe` — no Visual Studio required).
   * *To uninstall:* Run `Kaldir_Uninstall.bat`.

---

## Credits & License

* **[TheeHorse / SAGE-Unlocked](https://github.com/TheeHorse/SAGE-Unlocked)** — Core SAGE / BFME2 / RotWK high-FPS memory patching engine (`CnCFpsUnlocker.dll`), licensed under **GPL-3.0**.
* **[DXVK](https://github.com/doitsujin/dxvk)** — Direct3D 9 to Vulkan translation layer bundled with Age of the Ring Launcher.
* **[Age of the Ring Team](https://ageofthering.net/)** — Creators of the Age of the Ring total conversion mod.

Licensed under the **GNU General Public License v3.0 (GPL-3.0)** — see [LICENSE](LICENSE).
