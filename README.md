<div align="center">
  <img src="assets/banner.png" alt="Age of the Ring — 60+ FPS & Ultra Optimizer Pack Banner" width="100%"/>

  <br/><br/>

  [![Latest Release](https://img.shields.io/github/v/release/cengizmandros/AotR-60FPS-Ultra-Pack?style=for-the-badge&logo=github&label=S%C3%9CR%C3%9CM%20%2F%20RELEASE&color=c89128&labelColor=0b1620)](https://github.com/cengizmandros/AotR-60FPS-Ultra-Pack/releases/latest)
  [![Download Setup](https://img.shields.io/badge/%C4%B0ND%C4%B0R%20%2F%20DOWNLOAD-TEK%20TIK%20KURULUM%20(.ZIP)-e55312?style=for-the-badge&logo=windows&labelColor=0b1620)](https://github.com/cengizmandros/AotR-60FPS-Ultra-Pack/releases/latest/download/AotR-60FPS-Ultra-Pack.zip)
  [![FPS](https://img.shields.io/badge/FPS-60%20%2F%20120%20%2F%20180%20(1x%20HIZ)-2a9d8f?style=for-the-badge&labelColor=0b1620)](#)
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

3. **Sıfır Takılmalı (`Zero-Hitch`) BFME2/AotR Motor Yamaları, Pathfinder & 64-Bit RAM Önbelleği (`v1.4.0 Yeni!`)**
   * **Eski 1 ms `Sleep(0)` Sınırlayıcı İptali (`0x0063A194`) + DXVK Adaptive VSync (`FIFO_RELAXED`):** Oyunun 2006'dan kalma 1 ms tam sayılı (`16 ms / 17 ms`) `Sleep(0)` döngüsü 60 Hz monitör taramasıyla çakışarak düzenli mikro-takılma üretiyordu. `v1.4.0`, motorun bu kaba sınırlayıcısını RAM'de devre dışı bırakıp kare zamanlamasını doğrudan Vulkan **Adaptive VSync (`VK_PRESENT_MODE_FIFO_RELAXED_KHR`)** / DXVK nanosaniye zamanlayıcısına devreder: 60 FPS'te sıfır mikro-takılma, ağır savaş anlarında ise 30 FPS'e çakılma olmadan anında çizim sağlar.
   * **Canlı Skirmish/Tek Oyunculu `Pathfinder` & `AnimationSharing` RAM Ayarlayıcısı (`0x00DE4364`):** *Gardens of Lórien* gibi dar köprülü haritalarda 3 bot ordusu sıkıştığında AotR'nin 25.000 hücrelik A* yol arama tavanı (`Phase 2`) oyunu saniyede 5 kez anlık donduruyordu. `v1.4.0`, diskteki hiçbir INI dosyasına dokunmadan sadece tek oyunculu/bot maçlarında RAM üzerinden yol arama bütçesini kareler arasına pürüzsüzce yayar (`1600/5000`) ve tabur animasyon paylaşım tavanını `100` → `500` yapar *(Online/LAN lobisine girildiğinde senkron bozulmaması için otomatik orijinal değere döner)*.
   * **64-Bit Windows RAM Önbellek Isıtıcısı (`56.500+` Açık Dosya):** AotR Standalone'da `31.784` adet `.wav` ses ve `22.000+` adet `.w3d`/`.dds` model-doku dosyası `.big` arşivi yerine klasörde açık durur; savaş ortasında yeni birim/ses çağrıldığında ana çizim izleği disk okuması yüzünden takılır. Sistemde bol boş RAM varsa `AotR_60FPS.exe` bu dosyaları arka planda en düşük öncelikle 64-bit Windows RAM önbelleğine yükleyerek savaş içi disk takılmalarını sıfırlar.
   * **`ParticleSystemManager` 30 Hz Kancası (`0x005F517A`) & Kule/Mancınık Yumuşatma (`0x004B6F86`):** Savaşlarda parçacık simülasyon CPU yükünü **%50 düşürür** ve mancınık/kule takılmasını giderir.
   * **32-Bit `1792 MB` Güvenli VRAM Tavanı & Sıfır CPU Buffer Kopyalama:** 32-bit `GetAvailableTextureMem()` işaretli tam sayı taşmasını (`4096 MB` → `0`/negatif) `1792 MB` güvenli tavanla önler ve `cachedDynamicBuffers = False` ile her karedeki gereksiz CPU `memcpy` yükünü kaldırır.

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

3. **Zero-Hitch BFME2/AotR Engine Hooks, Pathfinder Anti-Spike Tuner & 64-Bit RAM Cache (`New in v1.4.0!`)**
   * **Coarse 1 ms Spin-Limiter Bypass (`0x0063A194`) + DXVK Adaptive VSync (`FIFO_RELAXED`):** EA's 2006 `timeGetTime()` (`16 ms / 17 ms`) `Sleep(0)` busy-wait loop beats against 60 Hz VBlank in `MAILBOX` mode, producing periodic micro-stutter. `v1.4.0` bypasses the legacy 1 ms spin-limiter in RAM and hands frame pacing to Vulkan **Adaptive VSync (`VK_PRESENT_MODE_FIFO_RELAXED_KHR`)** / DXVK's nanosecond QPC limiter — delivering dead-flat VBlank pacing at target FPS and immediate presentation without 60→30 FPS halving drops during heavy clashes.
   * **Live Single-Player / Skirmish A* Pathfinder & `AnimationSharing` RAM Tuner (`0x00DE4364`):** On narrow bridge/forest maps (*Gardens of Lórien*) with multiple AI armies, AotR's 25,000-cell A* search limit stalls `GameLogic::update(phase 2)` for 50–100 ms every 200 ms. `v1.4.0` tunes pathfinding cell budgets (`1600/5000`) and raises `AnimationSharingCap` (`100` → `500`) purely in RAM during single-player/skirmish, automatically restoring stock values if a LAN/Online session is detected.
   * **64-Bit Standby RAM Cache Pre-Warmer (`56,500+` Loose Mod Files):** AotR Standalone ships `31,784` unpacked `.wav` audio files and `22,000+` loose `.w3d`/`.dds`/`.tga` assets. On systems with ample free RAM, `AotR_60FPS.exe` pre-warms these files in the background at lowest thread priority into Windows's 64-bit Standby Cache, eliminating synchronous render-thread `CreateFileA` disk hitches mid-battle while using zero bytes of `game.dat`'s 32-bit address space.
   * **`ParticleSystemManager` 30 Hz Throttle (`0x005F517A`) & Siege Turret Smoothing (`0x004B6F86`):** Cuts battle CPU particle simulation load by **50%** while rendering at 60–180 FPS, and fixes catapult/tower bone snapping.
   * **Safe 32-Bit `1792 MB` D3D9 VRAM Ceiling & Zero Dynamic-Buffer CPU `memcpy`:** Prevents 32-bit `GetAvailableTextureMem()` integer overflow (`4096 << 20 == 0` / signed negative) and disables `cachedDynamicBuffers` so dynamic W3D skeletal/particle buffers stream directly without synchronous CPU copies.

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
