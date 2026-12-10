using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Management;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace Kira
{
    // Per-machine performance defaults for options.ini.
    //
    // Rules (measured on a 10 GB RTX 3080, see README):
    //   GPU >= 10 GB and RTX 30/40-class            -> frame_rate 40, stream_budget 4800, reflex on
    //   8 GB <= VRAM < 10 GB (or unknown VRAM)      -> frame_rate 30, stream_budget 4800, reflex on
    //   VRAM < 8 GB                                 -> frame_rate 30, stream_budget 3800, reflex on
    // Frame generation stays off everywhere (2x measured unstable, eats ~600 MB VRAM).
    // Values the user edited in options.ini are never overwritten (see TryApply).
    static class AutoConfig
    {
        public class Machine
        {
            public string GpuName = "";
            public long VramMB;
            public int Cores;
            public long RamMB;
            public string Driver = "";
        }

        public class Plan
        {
            public int FrameRate;
            public int StreamBudget;
            public string ReflexSleep = "on";
            public string Tier = "";
            public bool LowVram;
            public bool VramKnown;
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Auto)]
        class MEMORYSTATUSEX
        {
            public uint dwLength;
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
        static extern bool GlobalMemoryStatusEx([In, Out] MEMORYSTATUSEX buffer);

        static long TotalRamMB()
        {
            try
            {
                var st = new MEMORYSTATUSEX();
                st.dwLength = (uint)Marshal.SizeOf(st);
                if (GlobalMemoryStatusEx(st)) return (long)(st.ullTotalPhys / (1024 * 1024));
            }
            catch { }
            return 0;
        }

        // Dedicated VRAM is a QWORD in the display adapter class key; the WMI
        // AdapterRAM field overflows at 4 GB, so it is only a fallback.
        static long RegistryVramMB()
        {
            long best = 0;
            try
            {
                using (var key = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Control\Class\{4d36e968-e325-11ce-bfc1-08002be10318}"))
                {
                    if (key == null) return 0;
                    foreach (string sub in key.GetSubKeyNames())
                    {
                        if (!Regex.IsMatch(sub, @"^\d{4}$")) continue;
                        try
                        {
                            using (var k = key.OpenSubKey(sub))
                            {
                                if (k == null) continue;
                                object qw = k.GetValue("HardwareInformation.qwMemorySize");
                                if (qw == null) continue;
                                long bytes = Convert.ToInt64(qw, CultureInfo.InvariantCulture);
                                if (bytes > best) best = bytes;
                            }
                        }
                        catch { }
                    }
                }
            }
            catch { }
            return best / (1024 * 1024);
        }

        static bool LooksLikeGpu(string name)
        {
            if (string.IsNullOrEmpty(name)) return false;
            string n = name.ToLowerInvariant();
            if (n.Contains("basic display") || n.Contains("remote") || n.Contains("virtual")) return false;
            return n.Contains("nvidia") || n.Contains("amd") || n.Contains("radeon") || n.Contains("intel") || n.Contains("arc");
        }

        public static bool IsRtx30OrNewer(string name)
        {
            var m = Regex.Match(name != null ? name : "", @"RTX\s*(\d{4})", RegexOptions.IgnoreCase);
            if (!m.Success) return false;
            int model = int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture);
            return model >= 3000; // RTX 30xx and newer (3080 = 3080, 4070 = 4070)
        }

        public static Machine Probe(bool fake, long fakeVramGB, string fakeGpu)
        {
            var m = new Machine();
            m.Cores = Environment.ProcessorCount;
            m.RamMB = TotalRamMB();
            if (fake)
            {
                m.VramMB = fakeVramGB > 0 ? fakeVramGB * 1024 : 0;
                m.GpuName = fakeGpu != null ? fakeGpu : "";
                return m;
            }
            try
            {
                using (var searcher = new ManagementObjectSearcher("SELECT Name, DriverVersion FROM Win32_VideoController"))
                {
                    foreach (ManagementBaseObject o in searcher.Get())
                    {
                        string name = Convert.ToString(o["Name"]);
                        if (!LooksLikeGpu(name)) continue;
                        // prefer a real GPU name over the first generic adapter
                        if (m.GpuName.Length == 0 || (!IsRtx30OrNewer(m.GpuName) && IsRtx30OrNewer(name)))
                        {
                            m.GpuName = name;
                            m.Driver = Convert.ToString(o["DriverVersion"]);
                        }
                    }
                }
            }
            catch { }
            m.VramMB = RegistryVramMB();
            return m;
        }

        public static Plan Compute(Machine m)
        {
            var p = new Plan();
            p.VramKnown = m.VramMB > 0;
            double vramGb = m.VramMB / 1024.0;
            bool capable = m.VramMB > 0 && vramGb >= 10.0 && IsRtx30OrNewer(m.GpuName);
            p.FrameRate = capable ? 40 : 30;
            p.LowVram = m.VramMB > 0 && vramGb < 8.0;
            p.StreamBudget = p.LowVram ? 3800 : 4800;
            p.ReflexSleep = "on";
            if (capable) p.Tier = "rtx-10gb+";
            else if (!p.VramKnown) p.Tier = "unknown";
            else if (p.LowVram) p.Tier = "low-vram";
            else p.Tier = "standard";
            return p;
        }

        public static string Mode(SettingsStore store)
        {
            string mode = (store.Get("auto_tune") != null ? store.Get("auto_tune") : "auto").Trim().ToLowerInvariant();
            if (mode != "30" && mode != "40") mode = "auto";
            return mode;
        }

        // A key may be auto-written when options.ini has no entry yet, still holds
        // the shipped default, or holds exactly what this launcher wrote last time.
        static bool IsAutoOwned(SettingsStore store, SettingDef def)
        {
            string raw = def.Ini != null ? store.RawIni(def.Ini) : null;
            if (raw == null) return true;
            if (string.Equals(raw, def.Default, StringComparison.OrdinalIgnoreCase)) return true;
            var written = store.Config.autoWritten;
            if (written != null)
            {
                string ours;
                if (written.TryGetValue(def.Id, out ours) && string.Equals(raw, ours, StringComparison.OrdinalIgnoreCase)) return true;
            }
            return false;
        }

        public static string Apply(SettingsStore store, bool write)
        {
            return Apply(store, write, Probe(false, 0, null));
        }

        public static string Apply(SettingsStore store, bool write, Machine m)
        {
            var p = Compute(m);
            string mode = Mode(store);
            if (mode == "30") p.FrameRate = 30;
            if (mode == "40") p.FrameRate = 40;

            bool changed = false;
            var log = new List<string>();
            var targets = new string[][] {
                new string[] { "frame_rate", p.FrameRate.ToString(CultureInfo.InvariantCulture) },
                new string[] { "stream_budget", p.StreamBudget.ToString(CultureInfo.InvariantCulture) },
                new string[] { "reflex_sleep", "on" }
            };
            foreach (var pair in targets)
            {
                bool force = mode != "auto" && pair[0] == "frame_rate";
                string id = pair[0];
                var def = store.Def(id);
                if (def == null) continue;
                if (!force && !IsAutoOwned(store, def))
                {
                    log.Add(id + "=skip(user:" + (store.RawIni(def.Ini) ?? store.Get(id)) + ")");
                    continue;
                }
                string cur = store.Get(id);
                if (string.Equals(cur, pair[1], StringComparison.OrdinalIgnoreCase)) { log.Add(id + "=kept(" + pair[1] + ")"); continue; }
                store.Set(id, pair[1]);
                if (store.Config.autoWritten == null) store.Config.autoWritten = new Dictionary<string, string>();
                store.Config.autoWritten[id] = pair[1];
                changed = true;
                log.Add(id + "=write(" + pair[1] + (force ? ",forced" : "") + ")");
            }
            if (write && changed)
            {
                try { store.Save(); } catch { }
            }
            try
            {
                string line = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture)
                    + " gpu=\"" + m.GpuName + "\" vram=" + m.VramMB + "MB cores=" + m.Cores + " ram=" + m.RamMB + "MB driver=" + m.Driver
                    + " mode=" + mode + " plan=" + p.Tier + " " + string.Join(" ", log.ToArray()) + "\r\n";
                File.AppendAllText(Path.Combine(store.RootDir, "auto-config.log"), line, new UTF8Encoding(false));
            }
            catch { }
            return p.FrameRate.ToString(CultureInfo.InvariantCulture) + " FPS · " + p.StreamBudget + " MB";
        }

        // Human-readable explanation for the CLI probe (no writes).
        public static string Explain(SettingsStore store, Machine m)
        {
            var p = Compute(m);
            string mode = Mode(store);
            var sb = new StringBuilder();
            sb.AppendLine("gpu=" + m.GpuName);
            sb.AppendLine("vramMB=" + m.VramMB);
            sb.AppendLine("cores=" + m.Cores);
            sb.AppendLine("ramMB=" + m.RamMB);
            sb.AppendLine("driver=" + m.Driver);
            sb.AppendLine("mode=" + mode);
            sb.AppendLine("tier=" + p.Tier);
            sb.AppendLine("plan.frame_rate=" + (mode == "30" ? 30 : mode == "40" ? 40 : p.FrameRate));
            sb.AppendLine("plan.stream_budget=" + p.StreamBudget);
            sb.AppendLine("plan.reflex_sleep=on");
            sb.AppendLine("plan.frame_generation=off");
            string[][] targets = new string[][] {
                new string[] { "frame_rate", (mode == "30" ? 30 : mode == "40" ? 40 : p.FrameRate).ToString(CultureInfo.InvariantCulture) },
                new string[] { "stream_budget", p.StreamBudget.ToString(CultureInfo.InvariantCulture) },
                new string[] { "reflex_sleep", "on" }
            };
            foreach (var pair in targets)
            {
                var def = store.Def(pair[0]);
                bool force = mode != "auto" && pair[0] == "frame_rate";
                string raw = def != null && def.Ini != null ? store.RawIni(def.Ini) : null;
                if (!force && def != null && !IsAutoOwned(store, def))
                    sb.AppendLine("would." + pair[0] + "=skip(user:" + raw + ")");
                else
                    sb.AppendLine("would." + pair[0] + "=" + pair[1]);
            }
            return sb.ToString();
        }
    }
}
