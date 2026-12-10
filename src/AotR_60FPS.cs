// AotR 60+ FPS & Ultra Optimizer Launcher v1.2.0 (Extreme Battle Performance Edition)
// GPL-3.0-or-later
// Powered by SAGE-Unlocked (https://github.com/TheeHorse/SAGE-Unlocked) by TheeHorse.
// Features:
//   1. Fixes modern CPU startup Runtime Error crash (game.dat+0x006cac78) via automatic Options.ini generation.
//   2. Unlocks 60 / 75 / 90 / 120 / 135 / 165 FPS at exact 1.0x normal game speed in memory (zero rotwk file conflicts).
//   3. Breaks WINXPSP3 single-core CPU lock (SingleProcAffinity), unlocking all CPU threads + High CPU Priority.
//   4. Disables Windows 11 EcoQoS / Power Throttling on game.dat so CPU cores maintain maximum boost clocks in big battles.
//   5. Locks 1.0 ms high-resolution Windows multimedia timer while launching for micro-stutter-free frame pacing.
//   6. Applies DXVK Vulkan fastpath, 4096 MB memory ceiling, 16x Anisotropic Filtering, -0.5 LOD sharpening, and Alt+Tab fix.

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

class AotR60FpsLauncher
{
    public const string PackVersion = "1.2.0";
    const uint FrameMsVa = 0x00DC7A8C;
    const uint PROCESS_ALL_ACCESS = 0x001F0FFF;
    const uint HIGH_PRIORITY_CLASS = 0x00000080;

    // Windows 10/11 ProcessPowerThrottling (ProcessInformationClass = 4)
    const int ProcessPowerThrottling = 4;
    const uint PROCESS_POWER_THROTTLING_CURRENT_VERSION = 1;
    const uint PROCESS_POWER_THROTTLING_EXECUTION_SPEED = 0x1;
    const uint PROCESS_POWER_THROTTLING_IGNORE_TIMER_RESOLUTION = 0x4;

    [StructLayout(LayoutKind.Sequential)]
    struct PROCESS_POWER_THROTTLING_STATE
    {
        public uint Version;
        public uint ControlMask;
        public uint StateMask;
    }

    [DllImport("user32.dll")] static extern bool SetProcessDPIAware();
    [DllImport("user32.dll")] static extern int GetSystemMetrics(int nIndex);
    [DllImport("user32.dll")] static extern IntPtr GetDC(IntPtr hWnd);
    [DllImport("user32.dll")] static extern int ReleaseDC(IntPtr hWnd, IntPtr hDC);
    [DllImport("gdi32.dll")] static extern int GetDeviceCaps(IntPtr hdc, int nIndex);
    [DllImport("winmm.dll")] static extern uint timeBeginPeriod(uint uPeriod);
    [DllImport("winmm.dll")] static extern uint timeEndPeriod(uint uPeriod);

    [DllImport("kernel32.dll", SetLastError = true)]
    static extern IntPtr OpenProcess(uint access, bool inherit, int pid);

    [DllImport("kernel32.dll", SetLastError = true)]
    static extern bool CloseHandle(IntPtr h);

    [DllImport("kernel32.dll", SetLastError = true)]
    static extern bool ReadProcessMemory(IntPtr h, IntPtr addr, byte[] buf, UIntPtr size, out UIntPtr read);

    [DllImport("kernel32.dll", SetLastError = true)]
    static extern bool WriteProcessMemory(IntPtr h, IntPtr addr, byte[] buf, UIntPtr size, out UIntPtr written);

    [DllImport("kernel32.dll", SetLastError = true)]
    static extern bool GetProcessAffinityMask(IntPtr hProcess, out IntPtr lpProcessAffinityMask, out IntPtr lpSystemAffinityMask);

    [DllImport("kernel32.dll", SetLastError = true)]
    static extern bool SetProcessAffinityMask(IntPtr hProcess, IntPtr dwProcessAffinityMask);

    [DllImport("kernel32.dll", SetLastError = true)]
    static extern bool SetPriorityClass(IntPtr hProcess, uint dwPriorityClass);

    [DllImport("kernel32.dll", SetLastError = true)]
    static extern bool SetProcessInformation(IntPtr hProcess, int ProcessInformationClass, ref PROCESS_POWER_THROTTLING_STATE ProcessInformation, int ProcessInformationSize);

    [DllImport("ntdll.dll")]
    static extern int NtSuspendProcess(IntPtr processHandle);

    [DllImport("ntdll.dll")]
    static extern int NtResumeProcess(IntPtr processHandle);

    class AotRPaths
    {
        public string RootDir;
        public string RotwkDir;
        public string AotrDir;
        public string UnlockerDir;
        public string LotrExe;
        public string GameDat;
        public string RoamingAotrDir;
    }

    static string ReadRegStr(string subKey, string valueName)
    {
        try
        {
            using (RegistryKey k = Registry.LocalMachine.OpenSubKey(subKey))
            {
                if (k != null)
                {
                    object v = k.GetValue(valueName);
                    if (v != null) return v.ToString();
                }
            }
        }
        catch { }
        return null;
    }

    static AotRPaths ResolvePaths()
    {
        var candidates = new List<string>();
        string exeDir = AppDomain.CurrentDomain.BaseDirectory.TrimEnd('\\', '/');
        candidates.Add(exeDir);
        candidates.Add(Directory.GetParent(exeDir) != null ? Directory.GetParent(exeDir).FullName : "");

        string regStandalone = ReadRegStr(@"SOFTWARE\WOW6432Node\AotR", "StandalonePath")
                            ?? ReadRegStr(@"SOFTWARE\AotR", "StandalonePath");
        if (!string.IsNullOrEmpty(regStandalone)) candidates.Add(regStandalone);

        candidates.Add(@"C:\Age of the Ring");
        candidates.Add(@"D:\Age of the Ring");
        candidates.Add(@"C:\Games\Age of the Ring");
        candidates.Add(@"D:\Games\Age of the Ring");

        string root = null;
        foreach (string c in candidates)
        {
            if (string.IsNullOrEmpty(c)) continue;
            if (File.Exists(Path.Combine(c, @"rotwk\game.dat")) && Directory.Exists(Path.Combine(c, "aotr")))
            {
                root = c;
                break;
            }
        }
        if (root == null) return null;

        string leaf = ReadRegStr(@"SOFTWARE\WOW6432Node\AotR\Standalone\The Lord of the Rings, The Rise of the Witch-king", "UserDataLeafName")
                   ?? "Age of the Ring";
        string appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
        string roaming = ReadRegStr(@"SOFTWARE\WOW6432Node\AotR", "AppDataPath")
                      ?? Path.Combine(appData, leaf);

        string unlockerDir = Path.Combine(root, "FPS_Unlocker");
        if (!File.Exists(Path.Combine(unlockerDir, "CnCFpsUnlocker.dll")) &&
            File.Exists(Path.Combine(exeDir, "CnCFpsUnlocker.dll")))
        {
            unlockerDir = exeDir;
        }

        return new AotRPaths
        {
            RootDir = root,
            RotwkDir = Path.Combine(root, "rotwk"),
            AotrDir = Path.Combine(root, "aotr"),
            UnlockerDir = unlockerDir,
            LotrExe = Path.Combine(root, @"rotwk\lotrbfme2ep1.exe"),
            GameDat = Path.Combine(root, @"rotwk\game.dat"),
            RoamingAotrDir = roaming
        };
    }

    static int DetectRecommendedFps()
    {
        int hz = 60;
        try
        {
            IntPtr hdc = GetDC(IntPtr.Zero);
            if (hdc != IntPtr.Zero)
            {
                int v = GetDeviceCaps(hdc, 116);
                ReleaseDC(IntPtr.Zero, hdc);
                if (v >= 30) hz = v;
            }
        }
        catch { }
        int snapped = (hz / 15) * 15;
        if (snapped < 60) snapped = 60;
        if (snapped > 165) snapped = 165;
        return snapped;
    }

    static void EnsureOptionsIni(AotRPaths p)
    {
        try
        {
            Directory.CreateDirectory(p.RoamingAotrDir);
            Directory.CreateDirectory(Path.Combine(p.RoamingAotrDir, "maps"));
            string optPath = Path.Combine(p.RoamingAotrDir, "Options.ini");
            if (!File.Exists(optPath))
            {
                int w = GetSystemMetrics(0);
                int h = GetSystemMetrics(1);
                if (w < 800 || h < 600) { w = 1920; h = 1080; }
                // Battle-Ultra default: Ultra models/shaders/textures on GPU, while offloading shadows to GPU
                // and avoiding duplicate CPU water-mirror & excessive particle/offscreen-bone bottlenecks.
                string[] lines = new string[]
                {
                    "AllHealthBars = yes",
                    "AlternateMouseSetup = no",
                    "AmbientVolume = 100.000000",
                    "AnimationLOD = Medium",
                    "AudioLOD = High",
                    "Brightness = 50",
                    "DecalLOD = High",
                    "EffectsLOD = Medium",
                    "FlashTutorial = 0",
                    "HasSeenLogoMovies = yes",
                    "IdealStaticGameLOD = High",
                    "IsThreadedLoad = yes",
                    "ModelLOD = UltraHigh",
                    "MovieVolume = 100.000000",
                    "MusicVolume = 100.000000",
                    "Resolution = " + w + " " + h,
                    "SFXVolume = 100.000000",
                    "ScrollFactor = 50",
                    "SendDelay = no",
                    "ShaderLOD = UltraHigh",
                    "ShadowLOD = High",
                    "StaticGameLOD = Custom",
                    "TerrainLOD = High",
                    "TextureQualityLOD = High",
                    "TimesInGame = 1",
                    "UseEAX3 = no",
                    "VoiceVolume = 100.000000",
                    "WaterLOD = Medium",
                    ""
                };
                File.WriteAllBytes(optPath, Encoding.ASCII.GetBytes(string.Join("\r\n", lines)));
            }
        }
        catch { }
    }

    static string BuildOptimizedDxvkConf()
    {
        int threads = Math.Max(2, Math.Min(8, Environment.ProcessorCount / 2));
        return
            "d3d9.maxAvailableMemory = 4096\r\n" +
            "d3d9.cachedDynamicBuffers = True\r\n" +
            "d3d9.lenientClear = True\r\n" +
            "d3d9.floatEmulation = True\r\n" +
            "d3d9.samplerAnisotropy = 16\r\n" +
            "d3d9.samplerLodBias = -0.5\r\n" +
            "d3d9.clampNegativeLodBias = False\r\n" +
            "d3d9.forceSampleRateShading = True\r\n" +
            "d3d9.countLosableResources = False\r\n" +
            "dxvk.numCompilerThreads = " + threads + "\r\n" +
            "dxvk.trackPipelineLifetime = False\r\n";
    }

    static void EnsureOptimizedDxvkAndPalantir(AotRPaths p)
    {
        string bakD3d9 = Path.Combine(p.UnlockerDir, "d3d9.dll.bak");
        string bakConf = Path.Combine(p.UnlockerDir, "dxvk.conf.bak");
        string dstD3d9 = Path.Combine(p.RotwkDir, "d3d9.dll");
        string dstConf = Path.Combine(p.RotwkDir, "dxvk.conf");
        try
        {
            if (File.Exists(bakD3d9) && !File.Exists(dstD3d9)) File.Copy(bakD3d9, dstD3d9, true);
            if (File.Exists(dstD3d9))
            {
                if (!File.Exists(bakD3d9)) File.Copy(dstD3d9, bakD3d9, true);
                string optConf = BuildOptimizedDxvkConf();
                if (!File.Exists(dstConf) || !File.ReadAllText(dstConf).Contains("d3d9.lenientClear = True"))
                {
                    File.WriteAllText(dstConf, optConf, Encoding.ASCII);
                    File.WriteAllText(bakConf, optConf, Encoding.ASCII);
                }
            }
        }
        catch { }

        string activePal = Path.Combine(p.AotrDir, "AOTRPalantirActive.big");
        string stockPal = Path.Combine(p.AotrDir, @"Palantir\AOTRPalantir.big");
        try
        {
            if (!File.Exists(activePal) && File.Exists(stockPal)) File.Copy(stockPal, activePal, true);
        }
        catch { }
    }

    static int ReadTargetFps(string iniPath)
    {
        try
        {
            if (!File.Exists(iniPath))
            {
                int rec = DetectRecommendedFps();
                File.WriteAllText(iniPath,
                    "; SAGE Unlocked - Age of the Ring (1x Normal Game Speed)\r\n" +
                    "; fps: multiple of 15 (30, 45, 60, 75, 90, 120, 135, 165)\r\n" +
                    "fps=" + rec + "\r\n", Encoding.ASCII);
                return rec;
            }
            foreach (string raw in File.ReadAllLines(iniPath))
            {
                string line = raw.Trim();
                if (line.StartsWith(";") || line.StartsWith("#")) continue;
                int eq = line.IndexOf('=');
                if (eq > 0 && line.Substring(0, eq).Trim().Equals("fps", StringComparison.OrdinalIgnoreCase))
                {
                    int v;
                    if (int.TryParse(line.Substring(eq + 1).Trim(), out v) && v >= 30 && v <= 240 && v % 15 == 0)
                        return v;
                }
            }
        }
        catch { }
        return 60;
    }

    // Unlocks all logical processors, sets High CPU priority, and disables Windows 11 EcoQoS & timer throttling
    static string ApplyOsCpuAndPowerBoost(IntPtr hProc)
    {
        var sb = new StringBuilder();
        try
        {
            IntPtr procMask, sysMask;
            if (GetProcessAffinityMask(hProc, out procMask, out sysMask) && sysMask != IntPtr.Zero)
            {
                SetProcessAffinityMask(hProc, sysMask);
                sb.AppendFormat("affinity=0x{0:X}->0x{1:X}", procMask.ToInt64(), sysMask.ToInt64());
            }
        }
        catch { }

        try
        {
            if (SetPriorityClass(hProc, HIGH_PRIORITY_CLASS))
                sb.Append(" priority=HIGH");
        }
        catch { }

        try
        {
            var throttle = new PROCESS_POWER_THROTTLING_STATE
            {
                Version = PROCESS_POWER_THROTTLING_CURRENT_VERSION,
                ControlMask = PROCESS_POWER_THROTTLING_EXECUTION_SPEED | PROCESS_POWER_THROTTLING_IGNORE_TIMER_RESOLUTION,
                StateMask = 0 // 0 = Disable all power & timer throttling -> Max Boost Clocks!
            };
            if (SetProcessInformation(hProc, ProcessPowerThrottling, ref throttle, Marshal.SizeOf(typeof(PROCESS_POWER_THROTTLING_STATE))))
                sb.Append(" ecoQoS=OFF");
        }
        catch { }

        return sb.ToString().Trim();
    }

    static void KeepTimerAndAffinityActive(int pid, string unlockerDir)
    {
        try { timeBeginPeriod(1); } catch { }
        try
        {
            for (int i = 0; i < 6; i++)
            {
                Thread.Sleep(1000);
                IntPtr hProc = OpenProcess(PROCESS_ALL_ACCESS, false, pid);
                if (hProc == IntPtr.Zero) return;
                try
                {
                    string info = ApplyOsCpuAndPowerBoost(hProc);
                    if (i == 3)
                    {
                        try { File.AppendAllText(Path.Combine(unlockerDir, "last_status.txt"), " [" + info + ", timer=1ms]"); } catch { }
                    }
                }
                finally { CloseHandle(hProc); }
            }

            // Hold 1ms multimedia timer gently until game.dat exits (0.00% CPU, sleeps 3s per check)
            while (true)
            {
                Thread.Sleep(3000);
                Process gp = null;
                try
                {
                    gp = Process.GetProcessById(pid);
                    if (gp.HasExited) break;
                }
                catch { break; }
                finally { if (gp != null) gp.Dispose(); }
            }
        }
        finally
        {
            try { timeEndPeriod(1); } catch { }
        }
    }

    static int PatchProcess(int pid, AotRPaths paths, MethodInfo launchMethod, int targetFps, out string boostInfo)
    {
        boostInfo = "";
        IntPtr hProc = OpenProcess(PROCESS_ALL_ACCESS, false, pid);
        if (hProc == IntPtr.Zero) return -1;
        try
        {
            boostInfo = ApplyOsCpuAndPowerBoost(hProc);

            byte[] probe = new byte[4];
            UIntPtr nRead;
            bool ready = false;
            for (int attempt = 0; attempt < 200; attempt++)
            {
                if (ReadProcessMemory(hProc, (IntPtr)0x00D9F60C, probe, (UIntPtr)4, out nRead) &&
                    BitConverter.ToInt32(probe, 0) == 30)
                {
                    ready = true;
                    break;
                }
                Thread.Sleep(5);
            }
            if (!ready) return -2;

            NtSuspendProcess(hProc);
            try
            {
                int res = (int)launchMethod.Invoke(null, new object[] { hProc, paths.GameDat, paths.UnlockerDir });
                if (res == 1)
                {
                    int frameMs = Math.Max(1, 1000 / targetFps);
                    UIntPtr nWritten;
                    WriteProcessMemory(hProc, (IntPtr)FrameMsVa, BitConverter.GetBytes(frameMs), (UIntPtr)4, out nWritten);
                }
                return res;
            }
            finally
            {
                NtResumeProcess(hProc);
            }
        }
        finally
        {
            CloseHandle(hProc);
        }
    }

    [STAThread]
    static int Main(string[] args)
    {
        try { SetProcessDPIAware(); } catch { }

        bool silent = Array.Exists(args, a => a.Equals("--silent", StringComparison.OrdinalIgnoreCase));
        bool dryRun = Array.Exists(args, a => a.Equals("--check", StringComparison.OrdinalIgnoreCase));

        AotRPaths paths = ResolvePaths();
        if (paths == null)
        {
            if (!silent)
                MessageBox.Show("Age of the Ring Standalone kurulumu bulunamadi!\nLutfen AotR_60FPS.exe dosyasini oyunun kurulu oldugu ana klasore koyun.",
                    "AotR 60+ FPS Optimizer", MessageBoxButtons.OK, MessageBoxIcon.Error);
            return 1;
        }

        string dllPath = Path.Combine(paths.UnlockerDir, "CnCFpsUnlocker.dll");
        string iniPath = Path.Combine(paths.UnlockerDir, "SAGEUnlocked.ini");
        if (!File.Exists(dllPath))
        {
            if (!silent)
                MessageBox.Show("CnCFpsUnlocker.dll bulunamadi:\n" + dllPath,
                    "AotR 60+ FPS Optimizer", MessageBoxButtons.OK, MessageBoxIcon.Error);
            return 1;
        }

        Assembly asm = Assembly.LoadFile(dllPath);
        Type entryType = asm.GetType("DllEntry", true);
        MethodInfo launchMethod = entryType.GetMethod("Launch", BindingFlags.Public | BindingFlags.Static);
        int targetFps = ReadTargetFps(iniPath);

        if (dryRun)
        {
            Type prog = asm.GetType("Program", true);
            MethodInfo map = prog.GetMethod("MapImage", BindingFlags.NonPublic | BindingFlags.Static);
            MethodInfo find = prog.GetMethod("FindBfme", BindingFlags.NonPublic | BindingFlags.Static);
            byte[] img = (byte[])map.Invoke(null, new object[] { File.ReadAllBytes(paths.GameDat) });
            object bfme = find.Invoke(null, new object[] { img });
            Console.WriteLine(bfme != null ? "OK v" + PackVersion + ": AotR game.dat 100% compatible, target FPS=" + targetFps : "FAIL");
            return bfme != null ? 0 : 2;
        }

        EnsureOptionsIni(paths);
        EnsureOptimizedDxvkAndPalantir(paths);

        // 1. If game.dat is already running, patch it live!
        Process[] existingGame = Process.GetProcessesByName("game.dat");
        if (existingGame.Length == 0) existingGame = Process.GetProcessesByName("game");
        foreach (Process p in existingGame)
        {
            try
            {
                if (p.MainModule != null && p.MainModule.FileName.Equals(paths.GameDat, StringComparison.OrdinalIgnoreCase))
                {
                    int pid = p.Id;
                    string binfo;
                    int r = PatchProcess(pid, paths, launchMethod, targetFps, out binfo);
                    File.WriteAllText(Path.Combine(paths.UnlockerDir, "last_status.txt"),
                        DateTime.Now + " v" + PackVersion + " Patched running game.dat PID=" + pid + " result=" + r + " (" + binfo + ")");
                    if (r == 1 || r == 2) KeepTimerAndAffinityActive(pid, paths.UnlockerDir);
                    return r == 1 || r == 2 ? 0 : 3;
                }
            }
            catch { }
            finally { p.Dispose(); }
        }

        // 2. If AotR_Launcher is not running, start lotrbfme2ep1.exe directly; otherwise wait for user to click LAUNCH GAME
        Process[] launcherProcs = Process.GetProcessesByName("AotR_Launcher");
        if (launcherProcs.Length == 0)
        {
            var psi = new ProcessStartInfo
            {
                FileName = paths.LotrExe,
                Arguments = "-mod \"" + paths.AotrDir + "\"",
                WorkingDirectory = paths.RotwkDir,
                UseShellExecute = true
            };
            Process.Start(psi);
        }

        // 3. Catch spawned game.dat, apply 1x normal speed high-FPS memory hooks, and hold 1ms timer + multi-core boost
        int maxWaitMs = launcherProcs.Length > 0 ? 600000 : 120000;
        var sw = Stopwatch.StartNew();
        while (sw.ElapsedMilliseconds < maxWaitMs)
        {
            foreach (Process p in Process.GetProcesses())
            {
                string pname = p.ProcessName;
                if (!pname.Equals("game.dat", StringComparison.OrdinalIgnoreCase) &&
                    !pname.Equals("game", StringComparison.OrdinalIgnoreCase))
                {
                    p.Dispose();
                    continue;
                }
                int pid = p.Id;
                p.Dispose();
                try
                {
                    string binfo;
                    int r = PatchProcess(pid, paths, launchMethod, targetFps, out binfo);
                    File.WriteAllText(Path.Combine(paths.UnlockerDir, "last_status.txt"),
                        DateTime.Now + " v" + PackVersion + " Patched spawned game.dat PID=" + pid + " result=" + r + " (" + binfo + ")");
                    if (r == 1 || r == 2)
                    {
                        KeepTimerAndAffinityActive(pid, paths.UnlockerDir);
                        return 0;
                    }
                }
                catch { }
            }
            if (launcherProcs.Length > 0 && sw.ElapsedMilliseconds > 3000 &&
                Process.GetProcessesByName("AotR_Launcher").Length == 0 &&
                Process.GetProcessesByName("lotrbfme2ep1").Length == 0)
                return 0;
            Thread.Sleep(15);
        }
        return 4;
    }
}
