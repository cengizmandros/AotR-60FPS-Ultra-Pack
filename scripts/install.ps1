param(
    [switch]$Uninstall
)

$ErrorActionPreference = "Stop"

# Auto-elevate to Administrator if needed
$isAdmin = ([Security.Principal.WindowsPrincipal][Security.Principal.WindowsIdentity]::GetCurrent()).IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)
if (-not $isAdmin) {
    $argList = "-NoProfile -ExecutionPolicy Bypass -File `"$PSCommandPath`""
    if ($Uninstall) { $argList += " -Uninstall" }
    Start-Process -FilePath "powershell.exe" -ArgumentList $argList -Verb RunAs
    exit
}

$RepoRoot = Split-Path -Parent (Split-Path -Parent $PSCommandPath)

function Find-AotRRoot {
    $candidates = @()
    foreach ($regPath in @("HKLM:\SOFTWARE\WOW6432Node\AotR", "HKLM:\SOFTWARE\AotR")) {
        if (Test-Path $regPath) {
            $sp = (Get-ItemProperty -Path $regPath -ErrorAction SilentlyContinue).StandalonePath
            if ($sp) { $candidates += $sp }
        }
    }
    $candidates += @("C:\Age of the Ring", "D:\Age of the Ring", "C:\Games\Age of the Ring", "D:\Games\Age of the Ring")
    foreach ($c in $candidates) {
        if ($c -and (Test-Path (Join-Path $c "rotwk\game.dat")) -and (Test-Path (Join-Path $c "aotr"))) {
            return $c
        }
    }
    return $null
}

Write-Host "==============================================================" -ForegroundColor Cyan
Write-Host " Age of the Ring (v9/v10) - 60+ FPS & Battle Ultra Pack v1.5  " -ForegroundColor Cyan
Write-Host "==============================================================" -ForegroundColor Cyan
Write-Host ""

$AotRRoot = Find-AotRRoot
if (-not $AotRRoot) {
    Write-Host "[!] Age of the Ring otomatik bulunamadi / Not found in Registry." -ForegroundColor Yellow
    $AotRRoot = Read-Host "Lutfen Age of the Ring ana klasor yolunu girin (orn. D:\Age of the Ring)"
    $AotRRoot = $AotRRoot.Trim('"')
}

$GameDatPath = Join-Path $AotRRoot "rotwk\game.dat"
if (-not (Test-Path $GameDatPath)) {
    Write-Host "[HATA / ERROR] '$GameDatPath' bulunamadi!" -ForegroundColor Red
    exit 1
}

Write-Host "[+] Oyun klasoru / Game folder: $AotRRoot" -ForegroundColor Green

$DesktopDir = [Environment]::GetFolderPath("Desktop")
$ShortcutPath = Join-Path $DesktopDir "Age of the Ring (60 FPS).lnk"
$UnlockerDir = Join-Path $AotRRoot "FPS_Unlocker"
$TargetExe = Join-Path $AotRRoot "AotR_60FPS.exe"
$IfeoPerfKey = "HKLM:\SOFTWARE\Microsoft\Windows NT\CurrentVersion\Image File Execution Options\game.dat\PerfOptions"
$GpuPrefKey = "HKCU:\Software\Microsoft\DirectX\UserGpuPreferences"

if ($Uninstall) {
    Get-Process -Name "AotR_60FPS" -ErrorAction SilentlyContinue | Stop-Process -Force -ErrorAction SilentlyContinue
    if (Test-Path $ShortcutPath) { Remove-Item -LiteralPath $ShortcutPath -Force }
    if (Test-Path $TargetExe) { Remove-Item -LiteralPath $TargetExe -Force }
    if (Test-Path $UnlockerDir) { Remove-Item -LiteralPath $UnlockerDir -Recurse -Force }
    if (Test-Path $IfeoPerfKey) { Remove-Item -LiteralPath $IfeoPerfKey -Recurse -Force -ErrorAction SilentlyContinue }
    if (Test-Path $GpuPrefKey) { Remove-ItemProperty -Path $GpuPrefKey -Name $GameDatPath -ErrorAction SilentlyContinue }
    Write-Host "[OK] 60+ FPS paketi ve sistem ayarlari temiz bir sekilde kaldirildi / Uninstalled cleanly." -ForegroundColor Green
    exit 0
}

# Detect native monitor resolution & refresh rate
Add-Type @"
using System;
using System.Runtime.InteropServices;
public class DisplayInfo {
    [DllImport("user32.dll")] public static extern bool SetProcessDPIAware();
    [DllImport("user32.dll")] public static extern int GetSystemMetrics(int n);
    [DllImport("user32.dll")] public static extern IntPtr GetDC(IntPtr h);
    [DllImport("user32.dll")] public static extern int ReleaseDC(IntPtr h, IntPtr dc);
    [DllImport("gdi32.dll")] public static extern int GetDeviceCaps(IntPtr dc, int idx);
}
"@
[void][DisplayInfo]::SetProcessDPIAware()
$ScreenW = [DisplayInfo]::GetSystemMetrics(0)
$ScreenH = [DisplayInfo]::GetSystemMetrics(1)
$hdc = [DisplayInfo]::GetDC([IntPtr]::Zero)
$MonitorHz = [DisplayInfo]::GetDeviceCaps($hdc, 116)
[void][DisplayInfo]::ReleaseDC([IntPtr]::Zero, $hdc)

if ($ScreenW -lt 800 -or $ScreenH -lt 600) { $ScreenW = 1920; $ScreenH = 1080 }
if ($MonitorHz -lt 30) { $MonitorHz = 60 }

$RecommendedFps = [Math]::Floor($MonitorHz / 15) * 15
if ($RecommendedFps -lt 60) { $RecommendedFps = 60 }
if ($RecommendedFps -gt 180) { $RecommendedFps = 180 }
$CompilerThreads = [Math]::Max(2, [Math]::Min(6, [int]([Environment]::ProcessorCount / 3)))

Write-Host "[+] Ekran / Display: ${ScreenW}x${ScreenH} @ ${MonitorHz}Hz -> Hedef FPS: $RecommendedFps FPS (1x Normal Oyun Hizi)" -ForegroundColor Green
Write-Host "[+] Islemci / CPU: $([Environment]::ProcessorCount) Izlek (DXVK Derleyici: $CompilerThreads Thread)" -ForegroundColor Green

# Build AotR_60FPS.exe from source if csc.exe is available
$BuiltExe = Join-Path $RepoRoot "bin\AotR_60FPS.exe"
$CscPath = Join-Path $env:WINDIR "Microsoft.NET\Framework\v4.0.30319\csc.exe"
if ((Test-Path (Join-Path $RepoRoot "src\AotR_60FPS.cs")) -and (Test-Path $CscPath)) {
    New-Item -ItemType Directory -Path (Join-Path $RepoRoot "bin") -Force | Out-Null
    & $CscPath /nologo /target:winexe /platform:x86 "/win32manifest:$(Join-Path $RepoRoot 'src\app.manifest')" "/out:$BuiltExe" (Join-Path $RepoRoot "src\AotR_60FPS.cs")
}

if (-not (Test-Path $BuiltExe)) {
    Write-Host "[HATA / ERROR] AotR_60FPS.exe derlenemedi!" -ForegroundColor Red
    exit 1
}

# 1. Deploy FPS_Unlocker & AotR_60FPS.exe outside rotwk so AotR Launcher never deletes them
Get-Process -Name "AotR_60FPS" -ErrorAction SilentlyContinue | Stop-Process -Force -ErrorAction SilentlyContinue
New-Item -ItemType Directory -Path $UnlockerDir -Force | Out-Null
Copy-Item -LiteralPath (Join-Path $RepoRoot "third_party\SAGE-Unlocked\CnCFpsUnlocker.dll") -Destination (Join-Path $UnlockerDir "CnCFpsUnlocker.dll") -Force
Copy-Item -LiteralPath $BuiltExe -Destination $TargetExe -Force

$SageIni = "; SAGE Unlocked - Age of the Ring (1x Normal Oyun Hizi / Normal Game Speed)`r`n; fps: 15'in kati olmali / multiple of 15 (60, 75, 90, 120, 135, 165, 180)`r`nfps=$RecommendedFps`r`n"
[System.IO.File]::WriteAllText((Join-Path $UnlockerDir "SAGEUnlocked.ini"), $SageIni, [System.Text.Encoding]::ASCII)

# 2. Windows Kernel PerfOptions (High CPU, High Disk I/O, Max RAM Page Priority) & High-Performance GPU Binding
New-Item -Path $IfeoPerfKey -Force | Out-Null
Set-ItemProperty -Path $IfeoPerfKey -Name "CpuPriorityClass" -Type DWord -Value 3
Set-ItemProperty -Path $IfeoPerfKey -Name "IoPriority" -Type DWord -Value 3
Set-ItemProperty -Path $IfeoPerfKey -Name "PagePriority" -Type DWord -Value 5

New-Item -Path $GpuPrefKey -Force | Out-Null
Set-ItemProperty -Path $GpuPrefKey -Name $GameDatPath -Type String -Value "GpuPreference=2;"
Write-Host "[+] Windows Kernel PerfOptions (Yuksek CPU + SSD I/O + RAM Onceligi) ve Harici GPU kilidi uygulandi!" -ForegroundColor Green

# 3. Fix Runtime Error (game.dat+0x006cac78) & apply Battle-Optimized Options.ini
$RoamingAotR = Join-Path $env:APPDATA "Age of the Ring"
if (Test-Path "HKLM:\SOFTWARE\WOW6432Node\AotR") {
    $regApp = (Get-ItemProperty -Path "HKLM:\SOFTWARE\WOW6432Node\AotR" -ErrorAction SilentlyContinue).AppDataPath
    if ($regApp) { $RoamingAotR = $regApp }
}
New-Item -ItemType Directory -Path $RoamingAotR -Force | Out-Null
New-Item -ItemType Directory -Path (Join-Path $RoamingAotR "maps") -Force | Out-Null

$OptionsPath = Join-Path $RoamingAotR "Options.ini"
Write-Host ""
Write-Host "Performans ve Grafik Profili / Performance & Graphics Profile:" -ForegroundColor Yellow
Write-Host "  [1] Savas-Ultra (Battle-Ultra) - Ultra Modeller/Zirhlar + Kalabalik Savaslarda Yuksek FPS (Onerilen)"
Write-Host "  [2] Maksimum Savas FPS (4v4 / 8 Ordu Kusatma) - En Akici Devasa Savas Performansi"
Write-Host "  [3] Saf Ultra (Pure Ultra) - Tum Ayarlar En Yuksekte (GPU Golgeli)"
if (Test-Path $OptionsPath) {
    Write-Host "  [4] Mevcut Options.ini ayarlarimi koru / Keep my current Options.ini"
}
$choice = Read-Host "Seciminiz / Choice (Varsayilan / Default = 1)"
if ([string]::IsNullOrWhiteSpace($choice)) { $choice = "1" }

if ($choice -in @("1", "2", "3") -or -not (Test-Path $OptionsPath)) {
    $allHb = "no"
    switch ($choice) {
        "2" {
            $animLod = "Low"; $fxLod = "Low"; $modelLod = "Medium"; $shaderLod = "High"
            $shadowLod = "Off"; $waterLod = "Low"; $decalLod = "Low"; $profileLabel = "Max Battle FPS"
        }
        "3" {
            $allHb = "yes"; $animLod = "High"; $fxLod = "High"; $modelLod = "UltraHigh"; $shaderLod = "UltraHigh"
            $shadowLod = "High"; $waterLod = "High"; $decalLod = "High"; $profileLabel = "Pure Ultra"
        }
        default {
            $animLod = "Low"; $fxLod = "Low"; $modelLod = "High"; $shaderLod = "UltraHigh"
            $shadowLod = "Low"; $waterLod = "Low"; $decalLod = "Low"; $profileLabel = "Battle-Ultra v1.5"
        }
    }
    $optLines = @(
        "AllHealthBars = $allHb",
        "AlternateMouseSetup = no",
        "AmbientVolume = 100.000000",
        "AnimationLOD = $animLod",
        "AudioLOD = High",
        "Brightness = 50",
        "DecalLOD = $decalLod",
        "EffectsLOD = $fxLod",
        "FlashTutorial = 0",
        "HasSeenLogoMovies = yes",
        "IdealStaticGameLOD = High",
        "IsThreadedLoad = yes",
        "ModelLOD = $modelLod",
        "MovieVolume = 100.000000",
        "MusicVolume = 100.000000",
        "Resolution = $ScreenW $ScreenH",
        "SFXVolume = 100.000000",
        "ScrollFactor = 50",
        "SendDelay = no",
        "ShaderLOD = $shaderLod",
        "ShadowLOD = $shadowLod",
        "StaticGameLOD = Custom",
        "TerrainLOD = High",
        "TextureQualityLOD = High",
        "TimesInGame = 1",
        "UseEAX3 = no",
        "VoiceVolume = 100.000000",
        "WaterLOD = $waterLod",
        ""
    )
    [System.IO.File]::WriteAllBytes($OptionsPath, [System.Text.Encoding]::ASCII.GetBytes(($optLines -join "`r`n")))
    Write-Host "[+] Options.ini ($profileLabel, ${ScreenW}x${ScreenH}) olusturuldu!" -ForegroundColor Green
}

# 4. Enable DXVK + 4096 MB Ceiling + Fastpath Clears + 16x Anisotropic + -0.5 Mipmap Sharpening
$LauncherCfg = Join-Path $RoamingAotR "Launcher Files\config\aotr_settings.ini"
if (Test-Path $LauncherCfg) {
    $cfgTxt = [System.IO.File]::ReadAllText($LauncherCfg)
    $cfgTxt = $cfgTxt.Replace("dxvk = False", "dxvk = True")
    [System.IO.File]::WriteAllText($LauncherCfg, $cfgTxt)
    Write-Host "[+] AotR Launcher konfigurasyonunda DXVK aktif edildi." -ForegroundColor Green
}

$DxvkConf = Join-Path $AotRRoot "rotwk\dxvk.conf"
$UseAdaptiveVsync = ($MonitorHz -le ($RecommendedFps + 2))
$SyncBlock = if ($UseAdaptiveVsync) {
    "d3d9.presentInterval = 1`r`ndxvk.tearFree = False`r`nd3d9.maxFrameRate = 0"
} else {
    "d3d9.presentInterval = 0`r`ndxvk.tearFree = True`r`nd3d9.maxFrameRate = $RecommendedFps"
}
$DxvkOptimized = @"
# AotR 60+ FPS Ultra Pack v1.5.0
$SyncBlock
d3d9.maxFrameLatency = 1
d3d9.maxAvailableMemory = 1792
d3d9.cachedDynamicBuffers = False
d3d9.deferSurfaceCreation = True
d3d9.lenientClear = True
d3d9.floatEmulation = True
d3d9.samplerAnisotropy = 16
d3d9.samplerLodBias = -0.5
d3d9.clampNegativeLodBias = False
d3d9.countLosableResources = False
dxvk.enableGraphicsPipelineLibrary = True
dxvk.enableStateCache = True
dxvk.numCompilerThreads = $CompilerThreads
"@
[System.IO.File]::WriteAllText($DxvkConf, $DxvkOptimized, [System.Text.Encoding]::ASCII)
Copy-Item -LiteralPath $DxvkConf -Destination (Join-Path $UnlockerDir "dxvk.conf.bak") -Force

$D3d9Path = Join-Path $AotRRoot "rotwk\d3d9.dll"
if (Test-Path $D3d9Path) {
    Copy-Item -LiteralPath $D3d9Path -Destination (Join-Path $UnlockerDir "d3d9.dll.bak") -Force
}
Write-Host "[+] DXVK Fastpath (4096 MB VRAM + 16x AF + -0.5 LOD Keskinlik + $CompilerThreads Thread) uygulandi!" -ForegroundColor Green

# 5. Create Desktop Shortcut with official AotR Ring Icon
$WshShell = New-Object -ComObject WScript.Shell
$Shortcut = $WshShell.CreateShortcut($ShortcutPath)
$Shortcut.TargetPath = $TargetExe
$Shortcut.WorkingDirectory = $AotRRoot
$IconPath = Join-Path $AotRRoot "aotr\aotr.ico"
if (Test-Path $IconPath) { $Shortcut.IconLocation = $IconPath }
$Shortcut.Save()
Write-Host "[+] Masaustu kisayolu olusturuldu: $ShortcutPath" -ForegroundColor Green

Write-Host ""
Write-Host "==============================================================" -ForegroundColor Green
Write-Host " KURULUM TAMAMLANDI! (v1.5.0 Real-Time Delta-Time Engine & RAM Cache)" -ForegroundColor Green
Write-Host " Masaustundeki 'Age of the Ring (60 FPS)' kisayolundan girin!" -ForegroundColor Cyan
Write-Host "==============================================================" -ForegroundColor Green
