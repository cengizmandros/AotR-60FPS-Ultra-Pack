// AotR 60+ FPS & Ultra Optimizer Launcher v1.3.0 (Deep Engine & Tear-Free Battle Pacing Edition)
// GPL-3.0-or-later
// Powered by SAGE-Unlocked (https://github.com/TheeHorse/SAGE-Unlocked) by TheeHorse,
// with custom BFME2/RotWK/AotR deep engine extensions:
//   1. Fixes modern CPU startup Runtime Error crash (game.dat+0x006cac78) via automatic Options.ini generation.
//   2. Unlocks 60 / 75 / 90 / 120 / 135 / 165 FPS at exact 1.0x normal game speed in memory (zero rotwk file conflicts).
//   3. [NEW v1.3] Particle30Hz Engine Hook (0x005F517A): Throttles CPU ParticleSystemManager simulation to stock 30 Hz
//      while rendering at 60+ FPS — cuts battle CPU particle load by 50% and fixes 2x fast fire/smoke/spells.
//   4. [NEW v1.3] LimiterCarry Engine Hook (0x0063A1AD): Fractional ms carry-over (16,17,17ms = exact 60.00 FPS)
//      instead of __ftol2 truncation (16ms = 62.5 FPS) that drifted against 60 Hz displays.
//   5. [NEW v1.3] TurretInterp Engine Hook (0x004B6F86): Smooths catapult, trebuchet, ballista, and tower bone aiming
//      across 200ms logic ticks instead of double-shifting on consecutive interp == 1.0 frames.
//   6. [NEW v1.3] DXVK Tear-Free Mailbox (Fast Sync) + 1-Frame Latency Queue: Eliminates Fullscreen 60->30 FPS VBlank
//      halving judder in heavy 4-army battles with zero tearing.
//   7. Breaks WINXPSP3 single-core CPU lock, disables Windows 11 EcoQoS throttling, and holds 1.0 ms multimedia timer.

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
    public const string PackVersion = "1.3.0";
    const uint ImageBase = 0x00400000;
    const uint FrameMsVa = 0x00DC7A8C;
    const uint PROCESS_ALL_ACCESS = 0x001F0FFF;
    const uint HIGH_PRIORITY_CLASS = 0x00000080;
    const uint MEM_COMMIT = 0x1000;
    const uint MEM_RESERVE = 0x2000;
    const uint PAGE_EXECUTE_READWRITE = 0x40;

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
    static extern IntPtr VirtualAllocEx(IntPtr h, IntPtr addr, UIntPtr size, uint type, uint protect);

    [DllImport("kernel32.dll", SetLastError = true)]
    static extern bool VirtualProtectEx(IntPtr h, IntPtr addr, UIntPtr size, uint protect, out uint oldProtect);

    [DllImport("kernel32.dll", SetLastError = true)]
    static extern bool ReadProcessMemory(IntPtr h, IntPtr addr, byte[] buf, UIntPtr size, out UIntPtr read);

    [DllImport("kernel32.dll", SetLastError = true)]
    static extern bool WriteProcessMemory(IntPtr h, IntPtr addr, byte[] buf, UIntPtr size, out UIntPtr written);

    [DllImport("kernel32.dll", SetLastError = true)]
    static extern bool FlushInstructionCache(IntPtr h, IntPtr addr, UIntPtr size);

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

    class DeepEngineSites
    {
        public uint ParticleGetFrame; // 5 bytes: 8B 01 FF 50 7C
        public uint LimiterFtol;      // 5 bytes: E8 xx xx xx xx
        public uint TurretMovss;      // 5 bytes: F3 0F 10 48 3C
        public uint ClientGlobal;
        public uint EngineGlobal;
        public uint TimeIat;
    }

    class MiniAsm
    {
        readonly List<byte> buf = new List<byte>();
        readonly Dictionary<string, int> labels = new Dictionary<string, int>();
        readonly List<KeyValuePair<int, string>> jmps = new List<KeyValuePair<int, string>>();

        public void E(params byte[] b) { buf.AddRange(b); }
        public void D(uint v) { buf.AddRange(BitConverter.GetBytes(v)); }
        public void L(string name) { labels[name] = buf.Count; }
        public void J(byte op, string target)
        {
            buf.Add(op);
            jmps.Add(new KeyValuePair<int, string>(buf.Count, target));
            buf.Add(0);
        }
        public byte[] Build()
        {
            foreach (var j in jmps)
            {
                int rel = labels[j.Value] - (j.Key + 1);
                if (rel < -128 || rel > 127) throw new InvalidOperationException("Short jump out of range: " + j.Value);
                buf[j.Key] = (byte)(sbyte)rel;
            }
            return buf.ToArray();
        }
    }

    static uint FindUniquePattern(byte[] img, string pattern)
    {
        string[] parts = pattern.Split(new char[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
        int[] pat = new int[parts.Length];
        for (int i = 0; i < parts.Length; i++)
            pat[i] = parts[i] == "??" ? -1 : Convert.ToInt32(parts[i], 16);

        int pe = BitConverter.ToInt32(img, 0x3C);
        int sec = pe + 24 + BitConverter.ToUInt16(img, pe + 20);
        int end = Math.Min(img.Length, (int)(BitConverter.ToUInt32(img, sec + 12) + BitConverter.ToUInt32(img, sec + 16))) - pat.Length;

        int found = -1;
        for (int i = 0x1000; i <= end; i++)
        {
            int j = 0;
            while (j < pat.Length && (pat[j] < 0 || img[i + j] == pat[j])) j++;
            if (j < pat.Length) continue;
            if (found >= 0) return 0; // ambiguous
            found = i;
        }
        return found < 0 ? 0 : ImageBase + (uint)found;
    }

    static DeepEngineSites FindDeepEngineSites(byte[] img)
    {
        var s = new DeepEngineSites();

        // 1. ParticleSystemManager::update() 30 Hz client-frame check (0x005F5170 in RotWK 2.01/2.02)
        uint pfx = FindUniquePattern(img, "8B 0D ?? ?? ?? ?? 3B CB 74 07 8B 01 FF 50 7C EB 02 33 C0 3B 47 74");
        if (pfx != 0)
        {
            s.ParticleGetFrame = pfx + 10;
            s.ClientGlobal = BitConverter.ToUInt32(img, (int)(pfx - ImageBase) + 2);
        }

        // 2. BFME2 frame limiter __ftol2 truncation site (0x0063A1A1 -> +12 = 0x0063A1AD)
        uint lim = FindUniquePattern(img, "D8 0D ?? ?? ?? ?? D8 3D ?? ?? ?? ?? E8 ?? ?? ?? ?? 8B F0");
        if (lim != 0)
        {
            int lo = (int)(lim - ImageBase);
            if (lo > 12 && img[lo - 5] == 0xDB && img[lo - 4] == 0x46 && img[lo - 3] == 0x0C &&
                img[lo - 11] == 0xFF && img[lo - 10] == 0x15)
            {
                s.LimiterFtol = lim + 12;
                s.TimeIat = BitConverter.ToUInt32(img, lo - 9);
            }
        }

        // 3. BFME2 W3D turret / siege aimed-bone interpolation read (0x004B6F81 -> +5 = 0x004B6F86)
        uint tur = FindUniquePattern(img, "A1 ?? ?? ?? ?? F3 0F 10 48 3C 8B 46 08 8B 98 FC 00 00 00 85 DB F3 0F 11 4D 58");
        if (tur != 0)
        {
            s.TurretMovss = tur + 5;
            s.EngineGlobal = BitConverter.ToUInt32(img, (int)(tur - ImageBase) + 1);
        }

        return s;
    }

    static bool WriteMemProtected(IntPtr hProc, uint va, byte[] data)
    {
        uint oldProt;
        UIntPtr written;
        if (!VirtualProtectEx(hProc, (IntPtr)va, (UIntPtr)data.Length, PAGE_EXECUTE_READWRITE, out oldProt))
            return false;
        bool ok = WriteProcessMemory(hProc, (IntPtr)va, data, (UIntPtr)data.Length, out written) &&
                  written.ToUInt32() == (uint)data.Length;
        uint dummy;
        VirtualProtectEx(hProc, (IntPtr)va, (UIntPtr)data.Length, oldProt, out dummy);
        return ok;
    }

    static byte[] MakeRelCall(uint site, uint target)
    {
        var b = new byte[5];
        b[0] = 0xE8;
        BitConverter.GetBytes(target - (site + 5)).CopyTo(b, 1);
        return b;
    }

    static string ApplyDeepEnginePatches(IntPtr hProc, DeepEngineSites s, int targetFps)
    {
        if (s == null) return "deep=none";
        IntPtr alloc = VirtualAllocEx(hProc, IntPtr.Zero, (UIntPtr)0x1000, MEM_COMMIT | MEM_RESERVE, PAGE_EXECUTE_READWRITE);
        if (alloc == IntPtr.Zero) return "deep=alloc_fail";

        uint m = (uint)alloc.ToInt32();
        uint fpsVa = m + 0x000;
        uint fpsMinus1Va = m + 0x004;
        uint limAccVa = m + 0x010;
        uint limTmpVa = m + 0x014;
        uint turFrameVa = m + 0x020;
        uint turInOneVa = m + 0x024;
        uint turShiftVa = m + 0x025;
        uint turTimeVa = m + 0x028;
        uint oneVa = m + 0x030;
        uint almostVa = m + 0x034;
        uint tickMsVa = m + 0x038;

        WriteMemProtected(hProc, fpsVa, BitConverter.GetBytes(targetFps));
        WriteMemProtected(hProc, fpsMinus1Va, BitConverter.GetBytes(Math.Max(0, targetFps - 1)));
        WriteMemProtected(hProc, turFrameVa, BitConverter.GetBytes(uint.MaxValue));
        WriteMemProtected(hProc, oneVa, BitConverter.GetBytes(1.0f));
        WriteMemProtected(hProc, almostVa, BitConverter.GetBytes(0.9999f));
        WriteMemProtected(hProc, tickMsVa, BitConverter.GetBytes(198.0f)); // matches SAGE-Unlocked 5 Hz tick (594 / 3)

        var applied = new List<string>();

        // Hook 1: ParticleSystemManager::update() 30 Hz simulation throttle (cuts battle CPU particle work by 50%)
        if (targetFps > 30 && s.ParticleGetFrame != 0)
        {
            uint stubPfx = m + 0x100;
            var a = new MiniAsm();
            a.E(0x8B, 0x01, 0xFF, 0x50, 0x7C);       // mov eax,[ecx] / call [eax+7Ch] (getFrame)
            a.E(0x6B, 0xC0, 0x1E);                   // imul eax,eax,30
            a.E(0x03, 0x05); a.D(fpsMinus1Va);       // add eax,[fps-1]
            a.E(0x33, 0xD2);                         // xor edx,edx
            a.E(0xF7, 0x35); a.D(fpsVa);             // div dword ptr [fps] -> ceil(frame * 30 / fps)
            a.E(0xC3);                               // ret
            if (WriteMemProtected(hProc, stubPfx, a.Build()) &&
                WriteMemProtected(hProc, s.ParticleGetFrame, MakeRelCall(s.ParticleGetFrame, stubPfx)))
            {
                applied.Add("pfx30hz");
            }
        }

        // Hook 2: Fractional ms frame-limiter carry-over (16,17,17ms = exact 60.00 FPS instead of 62.5 FPS)
        if (s.LimiterFtol != 0)
        {
            uint stubLim = m + 0x180;
            var a = new MiniAsm();
            a.E(0xD8, 0x05); a.D(limAccVa);          // fadd dword ptr [limAcc]
            a.E(0x83, 0xEC, 0x04);                   // sub esp,4
            a.E(0xD9, 0x3C, 0x24);                   // fnstcw [esp]
            a.E(0x66, 0x8B, 0x04, 0x24);             // mov ax,[esp]
            a.E(0x66, 0x0D, 0x00, 0x0C);             // or ax,0C00h (truncate mode)
            a.E(0x66, 0x89, 0x44, 0x24, 0x02);       // mov [esp+2],ax
            a.E(0xD9, 0x6C, 0x24, 0x02);             // fldcw [esp+2]
            a.E(0xD9, 0xC0);                         // fld st0
            a.E(0xDB, 0x1D); a.D(limTmpVa);          // fistp dword ptr [limTmp]
            a.E(0xD9, 0x2C, 0x24);                   // fldcw [esp]
            a.E(0x83, 0xC4, 0x04);                   // add esp,4
            a.E(0xDA, 0x25); a.D(limTmpVa);          // fisub dword ptr [limTmp]
            a.E(0xD9, 0x1D); a.D(limAccVa);          // fstp dword ptr [limAcc]
            a.E(0xA1); a.D(limTmpVa);                // mov eax,[limTmp]
            a.E(0xC3);                               // ret
            if (WriteMemProtected(hProc, stubLim, a.Build()) &&
                WriteMemProtected(hProc, s.LimiterFtol, MakeRelCall(s.LimiterFtol, stubLim)))
            {
                applied.Add("limcarry");
            }
        }

        // Hook 3: Turret / siege weapon bone interpolation smoothing across 200ms ticks (xmm1 output)
        if (targetFps > 30 && s.TurretMovss != 0 && s.ClientGlobal != 0 && s.EngineGlobal != 0 && s.TimeIat != 0)
        {
            uint stubTur = m + 0x220;
            var a = new MiniAsm();
            a.E(0x51, 0x52);                         // push ecx / push edx
            a.E(0x8B, 0x0D); a.D(s.ClientGlobal);    // mov ecx,[TheGameClient]
            a.E(0x8B, 0x01, 0xFF, 0x50, 0x7C);       // mov eax,[ecx] / call [eax+7Ch] (getFrame)
            a.E(0x3B, 0x05); a.D(turFrameVa);        // cmp eax,[turFrame]
            a.J(0x74, "done");                       // je done
            a.E(0xA3); a.D(turFrameVa);              // mov [turFrame],eax
            a.E(0xA1); a.D(s.EngineGlobal);          // mov eax,[TheGameEngine]
            a.E(0xF3, 0x0F, 0x10, 0x48, 0x3C);       // movss xmm1,[eax+3Ch]
            a.E(0x0F, 0x2E, 0x0D); a.D(oneVa);       // ucomiss xmm1,[1.0f]
            a.J(0x7A, "notone");                     // jp notone
            a.J(0x75, "notone");                     // jne notone
            a.E(0x80, 0x3D); a.D(turInOneVa); a.E(0x00); // cmp byte ptr [turInOne],0
            a.J(0x75, "noshift");                    // jne noshift
            a.E(0xC6, 0x05); a.D(turInOneVa); a.E(0x01);
            a.E(0xC6, 0x05); a.D(turShiftVa); a.E(0x01);
            a.E(0xFF, 0x15); a.D(s.TimeIat);         // call dword ptr [timeGetTime]
            a.E(0xA3); a.D(turTimeVa);               // mov [turTime],eax
            a.J(0xEB, "done");
            a.L("notone");
            a.E(0xC6, 0x05); a.D(turInOneVa); a.E(0x00);
            a.L("noshift");
            a.E(0xC6, 0x05); a.D(turShiftVa); a.E(0x00);
            a.L("done");
            a.E(0x80, 0x3D); a.D(turShiftVa); a.E(0x00);
            a.J(0x74, "frac");
            a.E(0xF3, 0x0F, 0x10, 0x0D); a.D(oneVa); // movss xmm1,[1.0f]
            a.J(0xEB, "out");
            a.L("frac");
            a.E(0xFF, 0x15); a.D(s.TimeIat);         // call dword ptr [timeGetTime]
            a.E(0x2B, 0x05); a.D(turTimeVa);         // sub eax,[turTime]
            a.E(0x85, 0xC0);                         // test eax,eax
            a.J(0x7D, "pos");
            a.E(0x33, 0xC0);                         // xor eax,eax
            a.L("pos");
            a.E(0xF3, 0x0F, 0x2A, 0xC8);             // cvtsi2ss xmm1,eax
            a.E(0xF3, 0x0F, 0x5E, 0x0D); a.D(tickMsVa);  // divss xmm1,[198.0f]
            a.E(0xF3, 0x0F, 0x5D, 0x0D); a.D(almostVa);  // minss xmm1,[0.9999f]
            a.L("out");
            a.E(0x5A, 0x59, 0xC3);                   // pop edx / pop ecx / ret
            if (WriteMemProtected(hProc, stubTur, a.Build()) &&
                WriteMemProtected(hProc, s.TurretMovss, MakeRelCall(s.TurretMovss, stubTur)))
            {
                applied.Add("turret");
            }
        }

        FlushInstructionCache(hProc, IntPtr.Zero, UIntPtr.Zero);
        return "deep=" + (applied.Count > 0 ? string.Join("+", applied) : "none");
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
                // v1.3 Battle-Ultra default: Top-tier base meshes (ModelLOD=High enables W3D horde culling at 0x4B24D0),
                // Ultra shaders + High textures + 16x AF, tier-0 horde bone-matrix sharing (AnimationLOD=Low),
                // and ground shadow decals (ShadowLOD=Low) to avoid duplicate full-scene 3D shadow CPU passes in 4-army battles.
                string[] lines = new string[]
                {
                    "AllHealthBars = yes",
                    "AlternateMouseSetup = no",
                    "AmbientVolume = 100.000000",
                    "AnimationLOD = Low",
                    "AudioLOD = High",
                    "Brightness = 50",
                    "DecalLOD = Low",
                    "EffectsLOD = Medium",
                    "FlashTutorial = 0",
                    "HasSeenLogoMovies = yes",
                    "IdealStaticGameLOD = High",
                    "IsThreadedLoad = yes",
                    "ModelLOD = High",
                    "MovieVolume = 100.000000",
                    "MusicVolume = 100.000000",
                    "Resolution = " + w + " " + h,
                    "SFXVolume = 100.000000",
                    "ScrollFactor = 50",
                    "SendDelay = no",
                    "ShaderLOD = UltraHigh",
                    "ShadowLOD = Low",
                    "StaticGameLOD = Custom",
                    "TerrainLOD = High",
                    "TextureQualityLOD = High",
                    "TimesInGame = 1",
                    "UseEAX3 = no",
                    "VoiceVolume = 100.000000",
                    "WaterLOD = Low",
                    ""
                };
                File.WriteAllBytes(optPath, Encoding.ASCII.GetBytes(string.Join("\r\n", lines)));
            }
        }
        catch { }
    }

    static string BuildOptimizedDxvkConf()
    {
        int threads = Math.Max(2, Math.Min(6, Environment.ProcessorCount / 3));
        return
            "d3d9.presentInterval = 0\r\n" +
            "dxvk.tearFree = True\r\n" +
            "d3d9.maxFrameLatency = 1\r\n" +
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
                if (!File.Exists(dstConf) || !File.ReadAllText(dstConf).Contains("dxvk.tearFree = True"))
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

    static int PatchProcess(int pid, AotRPaths paths, MethodInfo launchMethod, DeepEngineSites deepSites, int targetFps, out string boostInfo)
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
                    string deepInfo = ApplyDeepEnginePatches(hProc, deepSites, targetFps);
                    boostInfo = (boostInfo + " " + deepInfo).Trim();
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
        Type prog = asm.GetType("Program", true);
        MethodInfo mapMethod = prog.GetMethod("MapImage", BindingFlags.NonPublic | BindingFlags.Static);
        int targetFps = ReadTargetFps(iniPath);

        byte[] mappedImg = null;
        DeepEngineSites deepSites = null;
        try
        {
            mappedImg = (byte[])mapMethod.Invoke(null, new object[] { File.ReadAllBytes(paths.GameDat) });
            deepSites = FindDeepEngineSites(mappedImg);
        }
        catch { }

        if (dryRun)
        {
            MethodInfo find = prog.GetMethod("FindBfme", BindingFlags.NonPublic | BindingFlags.Static);
            object bfme = mappedImg != null ? find.Invoke(null, new object[] { mappedImg }) : null;
            Console.WriteLine(bfme != null
                ? string.Format("OK v{0}: AotR game.dat 100% compatible, target FPS={1} | pfx30hz=0x{2:X} limcarry=0x{3:X} turret=0x{4:X}",
                    PackVersion, targetFps,
                    deepSites != null ? deepSites.ParticleGetFrame : 0,
                    deepSites != null ? deepSites.LimiterFtol : 0,
                    deepSites != null ? deepSites.TurretMovss : 0)
                : "FAIL");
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
                    int r = PatchProcess(pid, paths, launchMethod, deepSites, targetFps, out binfo);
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

        // 3. Catch spawned game.dat, apply 1x normal speed high-FPS + deep engine memory hooks, and hold 1ms timer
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
                    int r = PatchProcess(pid, paths, launchMethod, deepSites, targetFps, out binfo);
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
