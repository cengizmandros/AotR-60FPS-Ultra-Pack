// AotR 60+ FPS & Ultra Optimizer Launcher v1.4.0 (Zero-Hitch Adaptive VSync, Pathfinder & 64-Bit RAM Cache Edition)
// GPL-3.0-or-later
// Powered by SAGE-Unlocked (https://github.com/TheeHorse/SAGE-Unlocked) by TheeHorse,
// with custom BFME2/RotWK/AotR deep engine extensions:
//   1. Fixes modern CPU startup Runtime Error crash (game.dat+0x006cac78) via automatic Options.ini generation.
//   2. Unlocks 60..180 FPS at exact 1.0x normal game speed in memory (zero rotwk file conflicts).
//   3. [v1.3] Particle30Hz Hook (0x005F517A) & TurretInterp Hook (0x004B6F86): Throttles CPU particle simulation
//      to stock 30 Hz (-50% battle CPU particle load) and smooths siege/turret bone aiming across 200ms ticks.
//   4. [NEW v1.4] Coarse 1ms Spin-Limiter Bypass (0x0063A194) + DXVK Adaptive VSync (VK_PRESENT_MODE_FIFO_RELAXED_KHR):
//      Eliminates EA's 1ms Sleep(0) CPU spin-loop & 16ms/17ms MAILBOX beat-frequency micro-stutter while preventing
//      60->30 FPS VBlank halving drops in heavy battles.
//   5. [NEW v1.4] Live Single-Player/Skirmish RAM Pathfinder & AnimationSharing Tuner: Smooths AotR's 25,000-cell
//      choke-point A* pathfinding stalls in Phase 2 and raises horde AnimationSharingCap from 100 -> 500 (auto-restores
//      stock values if LAN/Online multiplayer is entered).
//   6. [NEW v1.4] 64-Bit Windows Standby RAM Cache Pre-Warmer: Pre-caches AotR's 56,500+ unpacked loose .w3d, .dds,
//      .tga, and .wav files into unused 64-bit system RAM so mid-battle unit/spell/voice spawns never stall on disk I/O.
//   7. [NEW v1.4] Fixes 32-bit 4096 MiB GetAvailableTextureMem integer overflow (1792 MiB safe ceiling) and removes
//      synchronous CPU memcpy overhead (cachedDynamicBuffers = False).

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
    public const string PackVersion = "1.4.0";
    const uint ImageBase = 0x00400000;
    const uint FrameMsVa = 0x00DC7A8C;
    const uint FallbackGlobalDataVa = 0x00DE4364;
    const uint FallbackNetworkVa = 0x00DE4468;

    // Verified GlobalData struct offsets in RotWK 2.01 / 2.02 / AotR game.dat
    const uint OffAnimSharingCap = 0x0C40;          // stock AotR: 100
    const uint OffMaxPathfindCellsFrame = 0x11E8;   // stock AotR: 4000
    const uint OffMaxCellsPatchPath = 0x120C;       // stock AotR: 2000
    const uint OffMaxCellsFindPathLimit = 0x1210;   // stock AotR: 15000
    const uint OffMaxCellsFindAttack = 0x1214;      // stock AotR: 2500
    const uint OffMaxCellsFindAttackSide = 0x1218;  // stock AotR: 2500
    const uint OffMaxCellsToExamineGoal = 0x121C;   // stock AotR: 25000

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

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Auto)]
    class MEMORYSTATUSEX
    {
        public uint dwLength = (uint)Marshal.SizeOf(typeof(MEMORYSTATUSEX));
        public uint dwMemoryLoad;
        public ulong ullTotalPhys;
        public ulong ullAvailPhys;
        public ulong ullTotalPageFile;
        public ulong ullAvailPageFile;
        public ulong ullTotalVirtual;
        public ulong ullAvailVirtual;
        public ulong ullAvailExtendedVirtual;
    }

    [DllImport("kernel32.dll", CharSet = CharSet.Auto, SetLastError = true)]
    static extern bool GlobalMemoryStatusEx([In, Out] MEMORYSTATUSEX lpBuffer);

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

    static volatile int s_targetPid = 0;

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
        public uint ParticleGetFrame; // 5 bytes: 8B 01 FF 50 7C (0x005F517A)
        public uint LimiterBypassJe;  // 1 byte:  74 -> EB at 0x0063A194 (bypasses 1ms Sleep(0) spin-loop)
        public uint TurretMovss;      // 5 bytes: F3 0F 10 48 3C (0x004B6F86)
        public uint ClientGlobal;
        public uint EngineGlobal;
        public uint GlobalDataGlobal;
        public uint NetworkGlobal;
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
            if (found >= 0) return 0;
            found = i;
        }
        return found < 0 ? 0 : ImageBase + (uint)found;
    }

    static DeepEngineSites FindDeepEngineSites(byte[] img)
    {
        var s = new DeepEngineSites
        {
            GlobalDataGlobal = FallbackGlobalDataVa,
            NetworkGlobal = FallbackNetworkVa
        };

        // 1. ParticleSystemManager::update() 30 Hz client-frame check (0x005F5170)
        uint pfx = FindUniquePattern(img, "8B 0D ?? ?? ?? ?? 3B CB 74 07 8B 01 FF 50 7C EB 02 33 C0 3B 47 74");
        if (pfx != 0)
        {
            s.ParticleGetFrame = pfx + 10;
            s.ClientGlobal = BitConverter.ToUInt32(img, (int)(pfx - ImageBase) + 2);
        }

        // 2. BFME2 coarse 1ms Sleep(0) spin-limiter branch (0x0063A188 -> +12 = 0x0063A194: 74 6A)
        uint lim = FindUniquePattern(img, "88 1D ?? ?? ?? ?? 38 1D ?? ?? ?? ?? 74 6A FF 15 ?? ?? ?? ?? DB 46 0C 8B F8");
        if (lim != 0)
        {
            s.LimiterBypassJe = lim + 12;
            s.TimeIat = BitConverter.ToUInt32(img, (int)(lim - ImageBase) + 16);
        }

        // 3. BFME2 W3D turret / siege aimed-bone interpolation read (0x004B6F81 -> +5 = 0x004B6F86)
        uint tur = FindUniquePattern(img, "A1 ?? ?? ?? ?? F3 0F 10 48 3C 8B 46 08 8B 98 FC 00 00 00 85 DB F3 0F 11 4D 58");
        if (tur != 0)
        {
            s.TurretMovss = tur + 5;
            s.EngineGlobal = BitConverter.ToUInt32(img, (int)(tur - ImageBase) + 1);
        }

        // 4. Dynamic GlobalData & TheNetwork globals discovery
        uint gd = FindUniquePattern(img, "8B 46 08 8B 0D ?? ?? ?? ?? 89 81 C8 0A 00 00");
        if (gd != 0) s.GlobalDataGlobal = BitConverter.ToUInt32(img, (int)(gd - ImageBase) + 5);

        uint net = FindUniquePattern(img, "83 FF 01 59 0F 85 AC 00 00 00 8B 0D ?? ?? ?? ?? 53 E8 ?? ?? ?? ?? 8B 0D ?? ?? ?? ?? 8A D8");
        if (net != 0) s.NetworkGlobal = BitConverter.ToUInt32(img, (int)(net - ImageBase) + 24);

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

    static bool TryReadInt32(IntPtr hProc, uint va, out int val)
    {
        val = 0;
        byte[] buf = new byte[4];
        UIntPtr nRead;
        if (!ReadProcessMemory(hProc, (IntPtr)va, buf, (UIntPtr)4, out nRead) || nRead.ToUInt32() != 4)
            return false;
        val = BitConverter.ToInt32(buf, 0);
        return true;
    }

    static bool TryWriteInt32(IntPtr hProc, uint va, int val)
    {
        UIntPtr nWritten;
        byte[] buf = BitConverter.GetBytes(val);
        return WriteProcessMemory(hProc, (IntPtr)va, buf, (UIntPtr)4, out nWritten) && nWritten.ToUInt32() == 4;
    }

    static byte[] MakeRelCall(uint site, uint target)
    {
        var b = new byte[5];
        b[0] = 0xE8;
        BitConverter.GetBytes(target - (site + 5)).CopyTo(b, 1);
        return b;
    }

    static string ApplyDeepEnginePatches(IntPtr hProc, DeepEngineSites s, int targetFps, bool dxvkPresent)
    {
        if (s == null) return "deep=none";
        IntPtr alloc = VirtualAllocEx(hProc, IntPtr.Zero, (UIntPtr)0x1000, MEM_COMMIT | MEM_RESERVE, PAGE_EXECUTE_READWRITE);
        if (alloc == IntPtr.Zero) return "deep=alloc_fail";

        uint m = (uint)alloc.ToInt32();
        uint fpsVa = m + 0x000;
        uint fpsMinus1Va = m + 0x004;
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
        WriteMemProtected(hProc, tickMsVa, BitConverter.GetBytes(198.0f));

        var applied = new List<string>();

        // Hook 1: ParticleSystemManager::update() 30 Hz simulation throttle (-50% battle CPU particle load)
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

        // Hook 2: Bypass EA's coarse 1ms timeGetTime()+Sleep(0) spin-wait limiter when DXVK handles precision pacing
        if (dxvkPresent && s.LimiterBypassJe != 0)
        {
            if (WriteMemProtected(hProc, s.LimiterBypassJe, new byte[] { 0xEB }))
            {
                applied.Add("dxvkpacer");
            }
        }

        // Hook 3: Turret / siege weapon bone interpolation smoothing across 200ms ticks (xmm1 output)
        if (targetFps > 30 && s.TurretMovss != 0 && s.ClientGlobal != 0 && s.EngineGlobal != 0 && s.TimeIat != 0)
        {
            uint stubTur = m + 0x200;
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
            a.E(0x80, 0x3D); a.D(turInOneVa); a.E(0x00);
            a.J(0x75, "noshift");
            a.E(0xC6, 0x05); a.D(turInOneVa); a.E(0x01);
            a.E(0xC6, 0x05); a.D(turShiftVa); a.E(0x01);
            a.E(0xFF, 0x15); a.D(s.TimeIat);         // call dword ptr [timeGetTime]
            a.E(0xA3); a.D(turTimeVa);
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
            a.E(0x2B, 0x05); a.D(turTimeVa);
            a.E(0x85, 0xC0);
            a.J(0x7D, "pos");
            a.E(0x33, 0xC0);
            a.L("pos");
            a.E(0xF3, 0x0F, 0x2A, 0xC8);             // cvtsi2ss xmm1,eax
            a.E(0xF3, 0x0F, 0x5E, 0x0D); a.D(tickMsVa);
            a.E(0xF3, 0x0F, 0x5D, 0x0D); a.D(almostVa);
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

    // Tunes Phase-2 A* Pathfinder budgets & horde AnimationSharingCap in RAM for Single-Player/Skirmish only.
    // Automatically restores stock AotR values if TheNetwork != null (LAN/Online multiplayer).
    static string SyncSinglePlayerBattleTuning(IntPtr hProc, DeepEngineSites s, ref bool spTuned)
    {
        if (s == null || s.GlobalDataGlobal == 0) return null;
        int gdInt, netInt;
        if (!TryReadInt32(hProc, s.GlobalDataGlobal, out gdInt) || gdInt == 0) return null;
        if (!TryReadInt32(hProc, s.NetworkGlobal, out netInt)) netInt = 0;

        uint gd = (uint)gdInt;
        if (netInt == 0)
        {
            if (spTuned) return null;
            int animCap, pfFrame, pfGoal;
            if (!TryReadInt32(hProc, gd + OffAnimSharingCap, out animCap) ||
                !TryReadInt32(hProc, gd + OffMaxPathfindCellsFrame, out pfFrame) ||
                !TryReadInt32(hProc, gd + OffMaxCellsToExamineGoal, out pfGoal))
                return null;

            // Strict value validation: only write if exact AotR gamedata.ini values are present
            if (animCap == 100 && pfFrame == 4000 && pfGoal == 25000)
            {
                TryWriteInt32(hProc, gd + OffAnimSharingCap, 500);
                TryWriteInt32(hProc, gd + OffMaxPathfindCellsFrame, 1600);
                TryWriteInt32(hProc, gd + OffMaxCellsPatchPath, 1000);
                TryWriteInt32(hProc, gd + OffMaxCellsFindPathLimit, 5000);
                TryWriteInt32(hProc, gd + OffMaxCellsFindAttack, 1000);
                TryWriteInt32(hProc, gd + OffMaxCellsFindAttackSide, 1000);
                TryWriteInt32(hProc, gd + OffMaxCellsToExamineGoal, 5000);
                spTuned = true;
                return "spTune=ON(pf=1600/5000,animShare=500)";
            }
        }
        else if (spTuned)
        {
            // Player entered LAN/Online session -> restore exact stock AotR values to prevent desync
            TryWriteInt32(hProc, gd + OffAnimSharingCap, 100);
            TryWriteInt32(hProc, gd + OffMaxPathfindCellsFrame, 4000);
            TryWriteInt32(hProc, gd + OffMaxCellsPatchPath, 2000);
            TryWriteInt32(hProc, gd + OffMaxCellsFindPathLimit, 15000);
            TryWriteInt32(hProc, gd + OffMaxCellsFindAttack, 2500);
            TryWriteInt32(hProc, gd + OffMaxCellsFindAttackSide, 2500);
            TryWriteInt32(hProc, gd + OffMaxCellsToExamineGoal, 25000);
            spTuned = false;
            return "spTune=RESTORED_FOR_MP";
        }
        return null;
    }

    static ulong GetAvailablePhysicalRamMB()
    {
        try
        {
            var mem = new MEMORYSTATUSEX();
            if (GlobalMemoryStatusEx(mem)) return mem.ullAvailPhys / (1024UL * 1024UL);
        }
        catch { }
        return 0;
    }

    // Warms AotR's unpacked loose .w3d, .dds, .tga, .ini, .bse, and .wav files into Windows 64-bit Standby RAM Cache
    // on high-RAM machines so synchronous render-thread CreateFileA/ReadFile calls never hitch during battle spawns.
    static void StartRamAssetPrewarmer(AotRPaths paths)
    {
        ulong availMB = GetAvailablePhysicalRamMB();
        if (availMB < 6144) return;

        bool warmAudioToo = availMB >= 20480; // >= 20 GB free RAM -> cache all 31,784 loose .wav audio files too!
        var worker = new Thread(() =>
        {
            try
            {
                Thread.Sleep(5000); // Let game.dat finish initial startup I/O without contention
                var dirs = new List<string>();
                string artDir = Path.Combine(paths.AotrDir, "art");
                string iniDir = Path.Combine(paths.AotrDir, @"data\ini");
                string audDir = Path.Combine(paths.AotrDir, @"data\audio");
                if (Directory.Exists(iniDir)) dirs.Add(iniDir);
                if (Directory.Exists(artDir)) dirs.Add(artDir);
                if (warmAudioToo && Directory.Exists(audDir)) dirs.Add(audDir);

                byte[] buf = new byte[262144];
                long totalBytes = 0;
                int fileCount = 0;

                foreach (string dir in dirs)
                {
                    foreach (string file in Directory.EnumerateFiles(dir, "*", SearchOption.AllDirectories))
                    {
                        if (s_targetPid != 0)
                        {
                            try { if (Process.GetProcessById(s_targetPid).HasExited) return; }
                            catch { return; }
                        }
                        if ((fileCount & 255) == 0 && GetAvailablePhysicalRamMB() < 6144) return;

                        string ext = Path.GetExtension(file);
                        if (string.IsNullOrEmpty(ext)) continue;
                        if (!ext.Equals(".w3d", StringComparison.OrdinalIgnoreCase) &&
                            !ext.Equals(".dds", StringComparison.OrdinalIgnoreCase) &&
                            !ext.Equals(".tga", StringComparison.OrdinalIgnoreCase) &&
                            !ext.Equals(".wav", StringComparison.OrdinalIgnoreCase) &&
                            !ext.Equals(".ini", StringComparison.OrdinalIgnoreCase) &&
                            !ext.Equals(".bse", StringComparison.OrdinalIgnoreCase))
                            continue;

                        try
                        {
                            using (var fs = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete, 262144, FileOptions.SequentialScan))
                            {
                                int r;
                                while ((r = fs.Read(buf, 0, buf.Length)) > 0) totalBytes += r;
                            }
                            fileCount++;
                        }
                        catch { }
                    }
                }

                try
                {
                    File.AppendAllText(Path.Combine(paths.UnlockerDir, "last_status.txt"),
                        string.Format(" [ramCache={0}MB/{1}files]", totalBytes / (1024 * 1024), fileCount));
                }
                catch { }
            }
            catch { }
        });
        worker.IsBackground = true;
        worker.Priority = ThreadPriority.Lowest;
        worker.Start();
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

    static int GetMonitorRefreshRate()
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
        return hz;
    }

    static int DetectRecommendedFps()
    {
        int hz = GetMonitorRefreshRate();
        int snapped = (hz / 15) * 15;
        if (snapped < 60) snapped = 60;
        if (snapped > 180) snapped = 180;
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

    static string BuildOptimizedDxvkConf(int targetFps)
    {
        int threads = Math.Max(2, Math.Min(6, Environment.ProcessorCount / 3));
        int hz = GetMonitorRefreshRate();

        // When monitor Hz matches targetFps (e.g. 60Hz @ 60FPS or 180Hz @ 180FPS), use Vulkan Adaptive VSync
        // (VK_PRESENT_MODE_FIFO_RELAXED_KHR: presentInterval=1 + tearFree=False + maxFrameRate=0) for exact
        // VBlank pacing with ZERO beat-frequency micro-stutter and ZERO 60->30 FPS halving drops.
        // When monitor Hz > targetFps (e.g. 180Hz @ 120FPS), use Tear-Free Mailbox + DXVK QPC maxFrameRate.
        bool useAdaptiveVsync = hz <= targetFps + 2;
        string syncBlock = useAdaptiveVsync
            ? "d3d9.presentInterval = 1\r\ndxvk.tearFree = False\r\nd3d9.maxFrameRate = 0\r\n"
            : "d3d9.presentInterval = 0\r\ndxvk.tearFree = True\r\nd3d9.maxFrameRate = " + targetFps + "\r\n";

        return
            "# AotR 60+ FPS Ultra Pack v1.4.0\r\n" +
            syncBlock +
            "d3d9.maxFrameLatency = 1\r\n" +
            "d3d9.maxAvailableMemory = 1792\r\n" +
            "d3d9.cachedDynamicBuffers = False\r\n" +
            "d3d9.deferSurfaceCreation = True\r\n" +
            "d3d9.lenientClear = True\r\n" +
            "d3d9.floatEmulation = True\r\n" +
            "d3d9.samplerAnisotropy = 16\r\n" +
            "d3d9.samplerLodBias = -0.5\r\n" +
            "d3d9.clampNegativeLodBias = False\r\n" +
            "d3d9.countLosableResources = False\r\n" +
            "dxvk.enableGraphicsPipelineLibrary = True\r\n" +
            "dxvk.enableStateCache = True\r\n" +
            "dxvk.numCompilerThreads = " + threads + "\r\n";
    }

    static void EnsureOptimizedDxvkAndPalantir(AotRPaths p, int targetFps)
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
                string optConf = BuildOptimizedDxvkConf(targetFps);
                if (!File.Exists(dstConf) || !File.ReadAllText(dstConf).Contains("v1.4.0"))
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
                    "; fps: multiple of 15 (30, 45, 60, 75, 90, 120, 135, 165, 180)\r\n" +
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
                StateMask = 0
            };
            if (SetProcessInformation(hProc, ProcessPowerThrottling, ref throttle, Marshal.SizeOf(typeof(PROCESS_POWER_THROTTLING_STATE))))
                sb.Append(" ecoQoS=OFF");
        }
        catch { }

        return sb.ToString().Trim();
    }

    static void KeepTimerAndAffinityActive(int pid, AotRPaths paths, DeepEngineSites deepSites)
    {
        s_targetPid = pid;
        StartRamAssetPrewarmer(paths);
        bool spTuned = false;

        try { timeBeginPeriod(1); } catch { }
        try
        {
            for (int i = 0; i < 15; i++)
            {
                Thread.Sleep(1000);
                IntPtr hProc = OpenProcess(PROCESS_ALL_ACCESS, false, pid);
                if (hProc == IntPtr.Zero) return;
                try
                {
                    string info = ApplyOsCpuAndPowerBoost(hProc);
                    string spMsg = SyncSinglePlayerBattleTuning(hProc, deepSites, ref spTuned);
                    if (i == 3)
                    {
                        try { File.AppendAllText(Path.Combine(paths.UnlockerDir, "last_status.txt"), " [" + info + ", timer=1ms]"); } catch { }
                    }
                    if (!string.IsNullOrEmpty(spMsg))
                    {
                        try { File.AppendAllText(Path.Combine(paths.UnlockerDir, "last_status.txt"), " [" + spMsg + "]"); } catch { }
                    }
                }
                finally { CloseHandle(hProc); }
            }

            while (true)
            {
                Thread.Sleep(3000);
                IntPtr hProc = OpenProcess(PROCESS_ALL_ACCESS, false, pid);
                if (hProc == IntPtr.Zero) break;
                try
                {
                    string spMsg = SyncSinglePlayerBattleTuning(hProc, deepSites, ref spTuned);
                    if (!string.IsNullOrEmpty(spMsg))
                    {
                        try { File.AppendAllText(Path.Combine(paths.UnlockerDir, "last_status.txt"), " [" + spMsg + "]"); } catch { }
                    }
                }
                finally { CloseHandle(hProc); }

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

            bool dxvkPresent = File.Exists(Path.Combine(paths.RotwkDir, "d3d9.dll"));

            NtSuspendProcess(hProc);
            try
            {
                int res = (int)launchMethod.Invoke(null, new object[] { hProc, paths.GameDat, paths.UnlockerDir });
                if (res == 1)
                {
                    int frameMs = Math.Max(1, 1000 / targetFps);
                    UIntPtr nWritten;
                    WriteProcessMemory(hProc, (IntPtr)FrameMsVa, BitConverter.GetBytes(frameMs), (UIntPtr)4, out nWritten);
                    string deepInfo = ApplyDeepEnginePatches(hProc, deepSites, targetFps, dxvkPresent);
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
                ? string.Format("OK v{0}: AotR game.dat 100% compatible, target FPS={1}, availRAM={2}MB | pfx30hz=0x{3:X} dxvkpacer=0x{4:X} turret=0x{5:X} gd=0x{6:X} net=0x{7:X}",
                    PackVersion, targetFps, GetAvailablePhysicalRamMB(),
                    deepSites != null ? deepSites.ParticleGetFrame : 0,
                    deepSites != null ? deepSites.LimiterBypassJe : 0,
                    deepSites != null ? deepSites.TurretMovss : 0,
                    deepSites != null ? deepSites.GlobalDataGlobal : 0,
                    deepSites != null ? deepSites.NetworkGlobal : 0)
                : "FAIL");
            return bfme != null ? 0 : 2;
        }

        EnsureOptionsIni(paths);
        EnsureOptimizedDxvkAndPalantir(paths, targetFps);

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
                    if (r == 1 || r == 2) KeepTimerAndAffinityActive(pid, paths, deepSites);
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

        // 3. Catch spawned game.dat, apply 1x normal speed high-FPS + deep engine memory hooks, and hold 1ms timer + RAM cache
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
                        KeepTimerAndAffinityActive(pid, paths, deepSites);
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
