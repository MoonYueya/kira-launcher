using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Win32;

namespace Kira
{
    public class LaunchPlan
    {
        public string Exe = "";
        public string Args = "";
        public string WorkDir = "";
        public string LogPath = "";
        public string ErrPath = "";
        public List<KeyValuePair<string, string>> Env = new List<KeyValuePair<string, string>>();

        public string Text()
        {
            var sb = new StringBuilder();
            sb.AppendLine("exe: " + Exe);
            sb.AppendLine("workdir: " + WorkDir);
            sb.AppendLine("args: " + Args);
            sb.AppendLine("env:");
            foreach (var kv in Env) sb.AppendLine("  " + kv.Key + "=" + kv.Value);
            return sb.ToString();
        }
    }

    public class LauncherCore
    {
        public readonly string RootDir;
        public readonly string LarpDir;
        public readonly string BinDir;
        public readonly string AssetsDir;
        public readonly string FontsDir;
        public readonly SettingsStore Store;

        public LauncherCore(string rootDir)
        {
            RootDir = rootDir.TrimEnd('\\', '/');
            LarpDir = ResolveLarpDir(RootDir);
            BinDir = Path.Combine(LarpDir, "bin");
            AssetsDir = Path.Combine(RootDir, "assets");
            FontsDir = Path.Combine(RootDir, "fonts");
            Store = new SettingsStore(RootDir, LarpDir);
        }

        public string LarpExe { get { return Path.Combine(BinDir, "larp.exe"); } }
        public string GameDirFile { get { return Path.Combine(LarpDir, "game-dir.txt"); } }
        public string GameExeFromDir(string dir) { return Path.Combine(dir, "game_scarlett_master.exe"); }

        static string ResolveLarpDir(string root)
        {
            var candidates = new List<string>();
            try
            {
                var parent = Directory.GetParent(root);
                if (parent != null)
                {
                    candidates.Add(Path.Combine(parent.FullName, "Larp"));
                    candidates.Add(parent.FullName);
                }
            }
            catch { }
            candidates.Add(Path.Combine(root, "Larp"));
            try
            {
                var d = new DirectoryInfo(root);
                for (int i = 0; i < 4 && d != null; i++)
                {
                    candidates.Add(d.FullName);
                    d = d.Parent;
                }
            }
            catch { }
            foreach (var c in candidates)
            {
                try { if (File.Exists(Path.Combine(c, "bin", "larp.exe"))) return c; } catch { }
            }
            return candidates.Count > 0 ? candidates[0] : root;
        }

        public string ReadGameDir()
        {
            try
            {
                if (!File.Exists(GameDirFile)) return "";
                foreach (var line in File.ReadAllLines(GameDirFile))
                {
                    var t = line.Trim();
                    if (t.Length > 0) return t;
                }
            }
            catch { }
            return "";
        }

        public void WriteGameDir(string dir)
        {
            try
            {
                Directory.CreateDirectory(LarpDir);
                File.WriteAllText(GameDirFile, dir.Trim() + "\r\n", new UTF8Encoding(false));
            }
            catch { }
        }

        public string QuickFindGame()
        {
            try
            {
                var fromFile = ReadGameDir();
                if (fromFile.Length > 0 && File.Exists(GameExeFromDir(fromFile))) return fromFile;

                var guesses = new List<string>();
                guesses.Add(Path.Combine(LarpDir, "game"));
                try
                {
                    var p = Directory.GetParent(LarpDir);
                    if (p != null)
                    {
                        guesses.Add(Path.Combine(p.FullName, "game"));
                        var pp = p.Parent;
                        if (pp != null) guesses.Add(Path.Combine(pp.FullName, "game"));
                    }
                }
                catch { }

                foreach (var g in guesses)
                    if (File.Exists(GameExeFromDir(g))) return g;

                try
                {
                    foreach (var drive in DriveInfo.GetDrives())
                    {
                        if (!drive.IsReady) continue;
                        var g = Path.Combine(drive.RootDirectory.FullName, "game");
                        if (File.Exists(GameExeFromDir(g))) return g;
                    }
                }
                catch { }

                var extra = new List<string>();
                try
                {
                    string steam = Registry.GetValue(@"HKEY_CURRENT_USER\Software\Valve\Steam", "SteamPath", null) as string;
                    if (steam != null)
                    {
                        string vdf = Path.Combine(steam, "steamapps", "libraryfolders.vdf");
                        if (File.Exists(vdf))
                        {
                            foreach (var line in File.ReadAllLines(vdf))
                            {
                                int i = line.IndexOf("\"path\"", StringComparison.OrdinalIgnoreCase);
                                if (i < 0) continue;
                                int a = line.IndexOf('"', i + 6);
                                int b = a >= 0 ? line.IndexOf('"', a + 1) : -1;
                                if (a >= 0 && b > a) extra.Add(line.Substring(a + 1, b - a - 1).Replace("\\\\", "\\"));
                            }
                        }
                        extra.Add(Path.Combine(steam, "steamapps", "common"));
                    }
                }
                catch { }
                extra.Add(@"C:\Program Files\Rockstar Games");
                extra.Add(@"C:\XboxGames");
                extra.Add(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Games"));
                foreach (var e in extra)
                {
                    if (File.Exists(GameExeFromDir(e))) return e;
                    try
                    {
                        if (!Directory.Exists(e)) continue;
                        foreach (var sub in Directory.GetDirectories(e))
                            if (File.Exists(GameExeFromDir(sub))) return sub;
                    }
                    catch { }
                }
            }
            catch { }
            return "";
        }

        public string ScanForGame(Action<string> progress, CancellationToken ct, out long scanned)
        {
            long dirs = 0;
            var skip = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            {
                "Windows", "ProgramData", "$Recycle.Bin", "System Volume Information", "AppData",
                "node_modules", ".git", ".svn", "WindowsApps", "Recovery", "PerfLogs", "MSOCache",
                "Config.Msi", "System32", "SysWOW64", "WinSxS"
            };
            var drives = new List<string>();
            try
            {
                foreach (var d in DriveInfo.GetDrives())
                {
                    if (!d.IsReady) continue;
                    if (d.DriveType == DriveType.Fixed || d.DriveType == DriveType.Removable)
                        drives.Add(d.RootDirectory.FullName);
                }
            }
            catch { }
            drives.Sort(delegate(string a, string b)
            {
                bool ca = a.StartsWith("C:", StringComparison.OrdinalIgnoreCase);
                bool cb = b.StartsWith("C:", StringComparison.OrdinalIgnoreCase);
                if (ca != cb) return ca ? 1 : -1;
                return string.Compare(a, b, StringComparison.OrdinalIgnoreCase);
            });
            var started = DateTime.UtcNow;
            foreach (var root in drives)
            {
                var q = new Queue<KeyValuePair<string, int>>();
                q.Enqueue(new KeyValuePair<string, int>(root, 0));
                while (q.Count > 0)
                {
                    if (ct.IsCancellationRequested) { scanned = dirs; return ""; }
                    var cur = q.Dequeue();
                    string dir = cur.Key;
                    int depth = cur.Value;
                    dirs++;
                    if (progress != null && (dirs % 150 == 0 || (DateTime.UtcNow - started).TotalMilliseconds < 50))
                        progress(dir);
                    try
                    {
                        if (File.Exists(GameExeFromDir(dir))) { scanned = dirs; return dir; }
                        if (depth >= 7 || dirs > 400000) continue;
                        foreach (var sub in Directory.EnumerateDirectories(dir))
                        {
                            try
                            {
                                var name = Path.GetFileName(sub);
                                if (skip.Contains(name)) continue;
                                var attrs = File.GetAttributes(sub);
                                if ((attrs & FileAttributes.ReparsePoint) != 0) continue;
                                q.Enqueue(new KeyValuePair<string, int>(sub, depth + 1));
                            }
                            catch { }
                        }
                    }
                    catch { }
                }
            }
            scanned = dirs;
            return "";
        }

        public static string HashFile(string path)
        {
            using (var sha = SHA256.Create())
            using (var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 1024 * 1024))
            {
                byte[] hash = sha.ComputeHash(fs);
                var sb = new StringBuilder(hash.Length * 2);
                foreach (byte b in hash) sb.Append(b.ToString("X2"));
                return sb.ToString();
            }
        }

        public string GameExe { get { return GameExeFromDir(Store == null ? "" : ReadGameDir()); } }

        public LaunchPlan BuildPlan(string gameDir)
        {
            var plan = new LaunchPlan();
            plan.Exe = LarpExe;
            plan.WorkDir = LarpDir;
            plan.LogPath = Path.Combine(LarpDir, "logs", "play.log");
            plan.ErrPath = plan.LogPath + ".err";

            var s = Store;
            string gameExe = GameExeFromDir(gameDir);
            var args = new StringBuilder();
            args.Append("run ").Append(Quote(gameExe)).Append(" --execute");
            if (s.Config.console == "series-s") args.Append(" --console series-s");
            string budget = s.Get("stream_budget");
            int budgetN;
            if (budget != "default" && int.TryParse(budget, out budgetN) && budgetN > 0)
                args.Append(" --stream-budget ").Append(budgetN.ToString());
            args.Append(" --");
            if (s.Config.skipIntro) args.Append(" -skipToIIS");
            plan.Args = args.ToString();

            var env = plan.Env;
            Action<string, string> set = delegate(string k, string v)
            {
                for (int i = 0; i < env.Count; i++)
                {
                    if (string.Equals(env[i].Key, k, StringComparison.OrdinalIgnoreCase))
                    {
                        env[i] = new KeyValuePair<string, string>(k, v);
                        return;
                    }
                }
                env.Add(new KeyValuePair<string, string>(k, v));
            };
            set("LARP_CACHE_DIR", Path.Combine(LarpDir, "cache"));
            set("LARP_DATA_DIR", Path.Combine(LarpDir, "data"));
            // options.ini is read by launch.ps1 only; the launcher starts larp.exe
            // directly, so the two keys must be handed over here too.
            set("LARP_FRAME_RATE", s.Get("frame_rate"));
            set("LARP_REFLEX_SLEEP", s.Get("reflex_sleep"));
            set("LARP_DLSS_PATH", Path.Combine(BinDir, "dlss"));
            set("LARP_FSR_PATH", Path.Combine(BinDir, "fsr"));
            set("LARP_DS_TRIGGERS", s.Get("ds_triggers"));
            set("LARP_TRAINER", "0");
            set("LARP_DISPLAY_MODE", s.Get("display_mode"));
            if (s.Get("display_mode") == "borderless") set("LARP_BORDERLESS_EXACT", "1");
            set("LARP_RESIDENCY_PRIORITY", s.Get("residency"));
            set("LARP_LOG", s.Get("log_level"));
            set("LARP_CARD_TIMES", s.Get("card_times"));
            set("LARP_FRAME_GENERATOR", s.Get("frame_generator"));
            set("LARP_FRAME_GENERATION", s.Get("frame_generation"));
            if (s.Get("no_tearing") == "1") set("LARP_NO_TEARING", "1");
            set("LARP_FG_BACKEND", s.Get("fg_backend"));
            set("LARP_MFG_UNLOCKER", s.Get("mfg_unlocker"));
            set("LARP_COPY_MERGE", s.Get("copy_merge"));
            set("LARP_D3D12_DRED", s.Get("dred"));
            set("LARP_FRAME_RING", s.Get("frame_ring"));
            set("LARP_KEEP_DRAWN_PIPELINES", s.Get("keep_drawn"));

            if (s.Config.nativeInput)
            {
                set("LARP_PROMPTS", s.Get("prompts"));
                set("LARP_NATIVE_KBM", "1");
                set("LARP_NATIVE_KEYMAP", "1");
                set("LARP_NATIVE_KBM_MOUSE", "1");
                set("LARP_MENU_MAPPINGS", "1");
                set("LARP_NATIVE_MOUSE_LOOK", "1");
                set("LARP_LAST_INPUT", "1");
                set("LARP_PROMPT_ICONS", s.Get("prompt_icons"));
                set("LARP_PROMPT_DEVICE", "auto");
            }
            else
            {
                set("LARP_PROMPTS", "auto");
            }

            foreach (var d in s.Defs)
            {
                if (d.Env == null) continue;
                if (d.Id == "prompts" || d.Id == "prompt_icons") continue;
                string v = s.Get(d.Id);
                if (v == null || v.Length == 0) continue;
                if (d.OmitWhenDefault) { if (v == d.Default) continue; }
                if (d.Kind == "toggle" && v == d.OffValue && d.OffValue.Length == 0) continue;
                set(d.Env, v);
            }
            return plan;
        }

        public static string Quote(string s)
        {
            if (s == null) return "\"\"";
            if (s.IndexOf(' ') < 0 && s.IndexOf('\t') < 0 && s.IndexOf('"') < 0) return s;
            var sb = new StringBuilder("\"");
            int backslashes = 0;
            foreach (char c in s)
            {
                if (c == '\\') { backslashes++; sb.Append(c); continue; }
                if (c == '"')
                {
                    sb.Append('\\', backslashes + 1);
                    sb.Append('"');
                }
                else
                {
                    backslashes = 0;
                    sb.Append(c);
                }
            }
            sb.Append('"');
            return sb.ToString();
        }

        public Process FindRunningLarp()
        {
            try
            {
                foreach (var name in new[] { "larp", "larp-diagnostics" })
                {
                    var ps = Process.GetProcessesByName(name);
                    foreach (var p in ps)
                    {
                        try { if (!p.HasExited) return p; } catch { }
                    }
                }
            }
            catch { }
            return null;
        }

        public Process StartGame(string gameDir, Action<string> onLine, Action<int> onExit)
        {
            var plan = BuildPlan(gameDir);
            Directory.CreateDirectory(Path.Combine(LarpDir, "cache"));
            Directory.CreateDirectory(Path.Combine(LarpDir, "data"));
            Directory.CreateDirectory(Path.Combine(LarpDir, "logs"));
            var psi = new ProcessStartInfo
            {
                FileName = plan.Exe,
                Arguments = plan.Args,
                WorkingDirectory = plan.WorkDir,
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                StandardOutputEncoding = Encoding.UTF8,
                StandardErrorEncoding = Encoding.UTF8
            };
            var toRemove = new List<string>();
            foreach (string k in psi.EnvironmentVariables.Keys)
                if (k.StartsWith("LARP_", StringComparison.OrdinalIgnoreCase)) toRemove.Add(k);
            foreach (var k in toRemove) psi.EnvironmentVariables.Remove(k);
            foreach (var kv in plan.Env) psi.EnvironmentVariables[kv.Key] = kv.Value;

            var proc = new Process { StartInfo = psi, EnableRaisingEvents = true };
            FileStream logFs = new FileStream(plan.LogPath, FileMode.Create, FileAccess.Write, FileShare.Read);
            FileStream errFs = new FileStream(plan.ErrPath, FileMode.Create, FileAccess.Write, FileShare.Read);
            var logWriter = new StreamWriter(logFs, new UTF8Encoding(false));
            var errWriter = new StreamWriter(errFs, new UTF8Encoding(false));
            var lockObj = new object();

            proc.Start();
            // Readers must start only after Start(): reading StandardOutput before the
            // process exists throws and the task dies silently, leaving the pipe
            // unread, which blocks larp.exe once it fills the pipe buffer.
            Task outTask = Task.Run(delegate
            {
                try
                {
                    string line;
                    while ((line = proc.StandardOutput.ReadLine()) != null)
                    {
                        lock (lockObj) { logWriter.WriteLine(line); logWriter.Flush(); }
                        if (onLine != null) { try { onLine(line); } catch { } }
                    }
                }
                catch { }
            });
            Task errTask = Task.Run(delegate
            {
                try
                {
                    string line;
                    while ((line = proc.StandardError.ReadLine()) != null)
                    {
                        lock (lockObj) { errWriter.WriteLine(line); errWriter.Flush(); }
                    }
                }
                catch { }
            });

            proc.Exited += delegate
            {
                try { proc.WaitForExit(); } catch { }
                try { outTask.Wait(3000); } catch { }
                try { errTask.Wait(3000); } catch { }
                lock (lockObj)
                {
                    try { logWriter.Flush(); logWriter.Close(); } catch { }
                    try { errWriter.Flush(); errWriter.Close(); } catch { }
                }
                try
                {
                    if (File.Exists(plan.ErrPath))
                    {
                        string err = File.ReadAllText(plan.ErrPath, Encoding.UTF8);
                        if (err.Length > 0) File.AppendAllText(plan.LogPath, err, new UTF8Encoding(false));
                        File.Delete(plan.ErrPath);
                    }
                }
                catch { }
                int code = -1;
                try { code = proc.ExitCode; } catch { }
                if (onExit != null) { try { onExit(code); } catch { } }
            };

            return proc;
        }
    }
}
