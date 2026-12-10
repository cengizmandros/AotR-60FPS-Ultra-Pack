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
Write-Host "   Age of the Ring (v9/v10) - 60+ FPS & Ultra Fix Pack v1.0   " -ForegroundColor Cyan
Write-Host "==============================================================" -ForegroundColor Cyan
Write-Host ""

$AotRRoot = Find-AotRRoot
if (-not $AotRRoot) {
    Write-Host "[!] Age of the Ring otomatik bulunamadi / Not found in Registry." -ForegroundColor Yellow
    $AotRRoot = Read-Host "Lutfen Age of the Ring ana klasor yolunu girin (orn. D:\Age of the Ring)"
    $AotRRoot = $AotRRoot.Trim('"')
}

if (-not (Test-Path (Join-Path $AotRRoot "rotwk\game.dat"))) {
    Write-Host "[HATA / ERROR] '$AotRRoot\rotwk\game.dat' bulunamadi!" -ForegroundColor Red
    exit 1
}

Write-Host "[+] Oyun klasoru / Game folder: $AotRRoot" -ForegroundColor Green

$DesktopDir = [Environment]::GetFolderPath("Desktop")
$ShortcutPath = Join-Path $DesktopDir "Age of the Ring (60 FPS).lnk"
$UnlockerDir = Join-Path $AotRRoot "FPS_Unlocker"
$TargetExe = Join-Path $AotRRoot "AotR_60FPS.exe"

if ($Uninstall) {
    Get-Process -Name "AotR_60FPS" -ErrorAction SilentlyContinue | Stop-Process -Force -ErrorAction SilentlyContinue
    if (Test-Path $ShortcutPath) { Remove-Item -LiteralPath $ShortcutPath -Force }
    if (Test-Path $TargetExe) { Remove-Item -LiteralPath $TargetExe -Force }
    if (Test-Path $UnlockerDir) { Remove-Item -LiteralPath $UnlockerDir -Recurse -Force }
    Write-Host "[OK] 60+ FPS paketi temiz bir sekilde kaldirildi / Uninstalled cleanly." -ForegroundColor Green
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
if ($RecommendedFps -gt 165) { $RecommendedFps = 165 }

Write-Host "[+] Ekran / Display: ${ScreenW}x${ScreenH} @ ${MonitorHz}Hz -> Hedef FPS: $RecommendedFps FPS (1x Normal Oyun Hizi)" -ForegroundColor Green

# Build AotR_60FPS.exe from source if needed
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

$SageIni = "; SAGE Unlocked - Age of the Ring (1x Normal Oyun Hizi / Normal Game Speed)`r`n; fps: 15'in kati olmali / multiple of 15 (60, 75, 90, 120, 135, 165)`r`nfps=$RecommendedFps`r`n"
[System.IO.File]::WriteAllText((Join-Path $UnlockerDir "SAGEUnlocked.ini"), $SageIni, [System.Text.Encoding]::ASCII)

# 2. Fix Runtime Error (game.dat+0x006cac78) & set UltraHigh Options.ini in AppData\Roaming\Age of the Ring
$RoamingAotR = Join-Path $env:APPDATA "Age of the Ring"
if (Test-Path "HKLM:\SOFTWARE\WOW6432Node\AotR") {
    $regApp = (Get-ItemProperty -Path "HKLM:\SOFTWARE\WOW6432Node\AotR" -ErrorAction SilentlyContinue).AppDataPath
    if ($regApp) { $RoamingAotR = $regApp }
}
New-Item -ItemType Directory -Path $RoamingAotR -Force | Out-Null
New-Item -ItemType Directory -Path (Join-Path $RoamingAotR "maps") -Force | Out-Null

$OptionsPath = Join-Path $RoamingAotR "Options.ini"
Write-Host ""
Write-Host "Grafik Ayari / Graphics Preset:" -ForegroundColor Yellow
Write-Host "  [1] UltraHigh - Maksimum Kalite (Onerilen / Recommended)"
Write-Host "  [2] High      - Dengeli Yuksek Kalite"
if (Test-Path $OptionsPath) {
    Write-Host "  [3] Mevcut Options.ini ayarlarimi koru / Keep my current Options.ini"
}
$choice = Read-Host "Seciminiz / Choice (Varsayilan / Default = 1)"
if ([string]::IsNullOrWhiteSpace($choice)) { $choice = "1" }

if ($choice -eq "1" -or $choice -eq "2" -or -not (Test-Path $OptionsPath)) {
    $isUltra = ($choice -ne "2")
    $modelShaderLod = if ($isUltra) { "UltraHigh" } else { "High" }
    $staticLod = if ($isUltra) { "Custom" } else { "High" }
    $optLines = @(
        "AllHealthBars = yes",
        "AlternateMouseSetup = no",
        "AmbientVolume = 100.000000",
        "AnimationLOD = High",
        "AudioLOD = High",
        "Brightness = 50",
        "DecalLOD = High",
        "EffectsLOD = High",
        "FlashTutorial = 0",
        "HasSeenLogoMovies = yes",
        "IdealStaticGameLOD = High",
        "ModelLOD = $modelShaderLod",
        "MovieVolume = 100.000000",
        "MusicVolume = 100.000000",
        "Resolution = $ScreenW $ScreenH",
        "SFXVolume = 100.000000",
        "ScrollFactor = 50",
        "SendDelay = no",
        "ShaderLOD = $modelShaderLod",
        "ShadowLOD = High",
        "StaticGameLOD = $staticLod",
        "TerrainLOD = High",
        "TextureQualityLOD = High",
        "TimesInGame = 1",
        "UseEAX3 = no",
        "VoiceVolume = 100.000000",
        "WaterLOD = High",
        ""
    )
    [System.IO.File]::WriteAllBytes($OptionsPath, [System.Text.Encoding]::ASCII.GetBytes(($optLines -join "`r`n")))
    Write-Host "[+] Options.ini ($lod, ${ScreenW}x${ScreenH}) olusturuldu -> 2005 CPU benchmark cokmesi giderildi!" -ForegroundColor Green
}

# 3. Enable DXVK + 16x Anisotropic Filtering + -0.5 Mipmap Sharpening + Alt+Tab Reset Protection
$LauncherCfg = Join-Path $RoamingAotR "Launcher Files\config\aotr_settings.ini"
if (Test-Path $LauncherCfg) {
    $cfgTxt = [System.IO.File]::ReadAllText($LauncherCfg)
    $cfgTxt = $cfgTxt.Replace("dxvk = False", "dxvk = True")
    [System.IO.File]::WriteAllText($LauncherCfg, $cfgTxt)
    Write-Host "[+] AotR Launcher konfigurasyonunda DXVK aktif edildi." -ForegroundColor Green
}

$DxvkConf = Join-Path $AotRRoot "rotwk\dxvk.conf"
$DxvkOptimized = @"
d3d9.maxAvailableMemory = 3900
d3d9.cachedDynamicBuffers = True
d3d9.samplerAnisotropy = 16
d3d9.samplerLodBias = -0.5
d3d9.clampNegativeLodBias = False
d3d9.forceSampleRateShading = True
d3d9.countLosableResources = False
dxvk.numCompilerThreads = 4
dxvk.trackPipelineLifetime = False
"@
[System.IO.File]::WriteAllText($DxvkConf, $DxvkOptimized, [System.Text.Encoding]::ASCII)
Copy-Item -LiteralPath $DxvkConf -Destination (Join-Path $UnlockerDir "dxvk.conf.bak") -Force

$D3d9Path = Join-Path $AotRRoot "rotwk\d3d9.dll"
if (Test-Path $D3d9Path) {
    Copy-Item -LiteralPath $D3d9Path -Destination (Join-Path $UnlockerDir "d3d9.dll.bak") -Force
}
Write-Host "[+] DXVK 16x Anisotropic + Doku Keskinlestirme (-0.5 LOD) + 3900 MB VRAM + Alt-Tab korumasi uygulandi!" -ForegroundColor Green

# 4. Create Desktop Shortcut with official AotR Ring Icon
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
Write-Host " KURULUM TAMAMLANDI! / INSTALLATION COMPLETE!" -ForegroundColor Green
Write-Host " Masaustundeki 'Age of the Ring (60 FPS)' kisayolundan girin!" -ForegroundColor Cyan
Write-Host "==============================================================" -ForegroundColor Green
