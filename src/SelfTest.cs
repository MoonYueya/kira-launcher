using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Threading;

namespace Kira
{
    static class SelfTest
    {
        public static int Run(LauncherCore core, string outPath)
        {
            var sb = new StringBuilder();
            bool pass = true;
            Action<string, bool, string> check = delegate(string name, bool ok, string detail)
            {
                if (!ok) pass = false;
                sb.AppendLine((ok ? "PASS  " : "FAIL  ") + name + (detail.Length > 0 ? "  [" + detail + "]" : ""));
            };

            var store = core.Store;
            string iniPath = core.Store.OptionsPath;
            string origRate = store.Get("frame_rate");
            string origBudget = store.Get("stream_budget");
            string origReflex = store.Get("reflex_sleep");
            string origBink = store.Get("skip_bink");
            string beforeText = File.Exists(iniPath) ? File.ReadAllText(iniPath, Encoding.UTF8) : "";
            int beforeLines = beforeText.Length == 0 ? 0 : beforeText.Split('\n').Length;

            check("larp dir", File.Exists(core.LarpExe), core.LarpDir);
            check("options.ini exists", File.Exists(iniPath), iniPath);
            string gameDir = core.QuickFindGame();
            check("game-dir found", gameDir.Length > 0, gameDir);
            if (gameDir.Length > 0)
            {
                core.WriteGameDir(gameDir);
                check("game-dir written", core.ReadGameDir() == gameDir, core.ReadGameDir());
            }

            try
            {
                store.Set("frame_rate", "60");
                store.Set("stream_budget", "4500");
                store.Set("reflex_sleep", "on");
                store.Set("skip_bink", "all");
                store.Save();

                string after = File.ReadAllText(iniPath, Encoding.UTF8);
                check("ini frame_rate written", after.Contains("frame_rate = 60"), "frame_rate = 60");
                check("ini stream_budget written", after.Contains("stream_budget = 4500"), "stream_budget = 4500");
                check("ini reflex_sleep written", after.Contains("reflex_sleep = on"), "reflex_sleep = on");
                check("ini comments kept", after.Contains("Frames a second") || after.Contains("frame-rate cap"), "");
                int afterLines = after.Split('\n').Length;
                check("ini line count kept", afterLines >= beforeLines, beforeLines + " -> " + afterLines);

                var reload = new SettingsStore(core.RootDir, core.LarpDir);
                check("reload frame_rate", reload.Get("frame_rate") == "60", reload.Get("frame_rate"));
                check("reload stream_budget", reload.Get("stream_budget") == "4500", reload.Get("stream_budget"));
                check("reload reflex_sleep", reload.Get("reflex_sleep") == "on", reload.Get("reflex_sleep"));
                check("json skip_bink", reload.Get("skip_bink") == "all", reload.Get("skip_bink"));

                var plan = core.BuildPlan(core.QuickFindGame());
                check("plan args budget", plan.Args.Contains("--stream-budget 4500"), plan.Args);
                check("plan args skip intro", plan.Args.Contains("-skipToIIS"), "");
                int cacheDir = 0, nativeKbm = 0;
                var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                bool dup = false;
                foreach (var kv in plan.Env)
                {
                    if (kv.Key == "LARP_CACHE_DIR") cacheDir++;
                    if (kv.Key == "LARP_NATIVE_KBM" && kv.Value == "1") nativeKbm++;
                    if (!seen.Add(kv.Key)) dup = true;
                }
                check("plan cache dir", cacheDir == 1, core.LarpDir);
                check("plan native input", nativeKbm == 1, "LARP_NATIVE_KBM=1");
                check("plan env unique", !dup, "");
            }
            catch (Exception ex)
            {
                check("settings round-trip", false, ex.Message);
            }
            finally
            {
                try
                {
                    store.Set("frame_rate", origRate);
                    store.Set("stream_budget", origBudget);
                    store.Set("reflex_sleep", origReflex);
                    store.Set("skip_bink", origBink);
                    store.Save();
                    var restored = new SettingsStore(core.RootDir, core.LarpDir);
                    check("restore frame_rate", restored.Get("frame_rate") == origRate, restored.Get("frame_rate"));
                    check("restore stream_budget", restored.Get("stream_budget") == origBudget, restored.Get("stream_budget"));
                    check("restore reflex_sleep", restored.Get("reflex_sleep") == origReflex, restored.Get("reflex_sleep"));
                }
                catch (Exception ex) { check("restore", false, ex.Message); }
            }

            try
            {
                string g = core.QuickFindGame();
                if (g.Length > 0)
                {
                    string h2 = LauncherCore.HashFile(core.GameExeFromDir(g));
                    check("game hash", h2.Length == 64, h2);
                }
            }
            catch (Exception ex) { check("hash", false, ex.Message); }

            try
            {
                string dir = Path.GetDirectoryName(Path.GetFullPath(outPath));
                if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
                File.WriteAllText(outPath, (pass ? "ALL PASS\r\n\r\n" : "FAILURES\r\n\r\n") + sb.ToString(), new UTF8Encoding(false));
            }
            catch { }
            return pass ? 0 : 1;
        }

        public static int RunManifest(string launcherRoot, string outPath)
        {
            var sb = new StringBuilder();
            bool pass = true;
            Action<string, bool, string> check = delegate(string name, bool ok, string detail)
            {
                if (!ok) pass = false;
                sb.AppendLine((ok ? "PASS  " : "FAIL  ") + name + (detail.Length > 0 ? "  [" + detail + "]" : ""));
            };

            string root = Path.Combine(launcherRoot, "devtest", "mt-root");
            string game = Path.Combine(root, "game");
            try { if (Directory.Exists(root)) Directory.Delete(root, true); } catch { }
            try { Directory.CreateDirectory(Path.Combine(game, "sub")); } catch { }

            try
            {
                WritePattern(Path.Combine(game, "a.bin"), 2 * 1024 * 1024);
                WritePattern(Path.Combine(game, "sub", "b.bin"), 3 * 1024 * 1024);
                File.WriteAllText(Path.Combine(game, "c.txt"), new string('x', 100000));

                var svc = new GameManifestService(root);
                var m = svc.Build(game);
                check("manifest build count", m.Files.Count == 3, m.Files.Count.ToString());
                svc.Save(m);
                var loaded = svc.Load();
                check("manifest load", loaded != null && loaded.Files.Count == 3, loaded == null ? "null" : loaded.Files.Count.ToString());
                var c0 = svc.Check(loaded, game);
                check("manifest metadata ok", c0.Ok, "missing=" + c0.Missing + " changed=" + c0.Changed + " added=" + c0.Added);

                bool progressSeen = false;
                var r1 = svc.Verify(loaded, false, delegate(VerifyProgress p) { progressSeen = true; }, CancellationToken.None);
                check("quick baseline ok", r1.Ok, "mismatch=" + r1.Mismatched);
                check("quick progress", progressSeen, "");
                check("quick hashes built", r1.Updated != null && r1.Updated.HashCount(false) == 3,
                    r1.Updated == null ? "no update" : r1.Updated.HashCount(false).ToString());
                svc.Save(r1.Updated);
                var m2 = svc.Load();
                check("quick hashes saved", m2.HashCount(false) == 3, m2.HashCount(false).ToString());
                var r2 = svc.Verify(m2, false, null, CancellationToken.None);
                check("quick match", r2.Ok, "mismatch=" + r2.Mismatched);

                var r3 = svc.Verify(m2, true, null, CancellationToken.None);
                check("deep baseline ok", r3.Ok, "mismatch=" + r3.Mismatched);
                check("deep hashes built", r3.Updated != null && r3.Updated.HashCount(true) == 3,
                    r3.Updated == null ? "no update" : r3.Updated.HashCount(true).ToString());
                svc.Save(r3.Updated);
                var m3 = svc.Load();
                var r4 = svc.Verify(m3, true, null, CancellationToken.None);
                check("deep match", r4.Ok, "mismatch=" + r4.Mismatched);

                string a = Path.Combine(game, "a.bin");
                using (var fs = new FileStream(a, FileMode.Open, FileAccess.ReadWrite))
                {
                    int b = fs.ReadByte();
                    fs.Seek(1000, SeekOrigin.Begin);
                    fs.WriteByte((byte)(b ^ 0xFF));
                }
                File.SetLastWriteTimeUtc(a, DateTime.UtcNow.AddSeconds(2));

                var c2 = svc.Check(m3, game);
                check("metadata flags change", !c2.Ok && c2.Changed >= 1, "changed=" + c2.Changed);
                var r5 = svc.Verify(m3, true, null, CancellationToken.None);
                check("deep detects change", !r5.Ok && r5.Mismatched >= 1, "mismatch=" + r5.Mismatched + " missing=" + r5.Missing);

                var cts = new CancellationTokenSource();
                cts.Cancel();
                bool canceled = false;
                try { svc.Verify(m3, true, null, cts.Token); }
                catch (OperationCanceledException) { canceled = true; }
                check("cancel honored", canceled, "");
            }
            catch (Exception ex)
            {
                check("manifest test", false, ex.Message);
            }
            finally
            {
                try { if (Directory.Exists(root)) Directory.Delete(root, true); } catch { }
            }

            try
            {
                string dir = Path.GetDirectoryName(Path.GetFullPath(outPath));
                if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
                File.WriteAllText(outPath, (pass ? "ALL PASS\r\n\r\n" : "FAILURES\r\n\r\n") + sb.ToString(), new UTF8Encoding(false));
            }
            catch { }
            return pass ? 0 : 1;
        }

        public static int RunMaint(string launcherRoot, string outPath)
        {
            var sb = new StringBuilder();
            bool pass = true;
            Action<string, bool, string> check = delegate(string name, bool ok, string detail)
            {
                if (!ok) pass = false;
                sb.AppendLine((ok ? "PASS  " : "FAIL  ") + name + (detail.Length > 0 ? "  [" + detail + "]" : ""));
            };

            string root = Path.Combine(launcherRoot, "devtest", "maint-test-" + Environment.TickCount);
            string larp = Path.Combine(root, "larp");
            string launcher = Path.Combine(root, "launcher");
            try
            {
                Directory.CreateDirectory(Path.Combine(larp, "logs", "cap-1"));
                Directory.CreateDirectory(Path.Combine(larp, "data"));
                Directory.CreateDirectory(Path.Combine(larp, "cache", "pipelines"));
                Directory.CreateDirectory(Path.Combine(larp, "cache", "cache-shared-keep"));
                Directory.CreateDirectory(Path.Combine(larp, "bin"));
                Directory.CreateDirectory(Path.Combine(launcher, "shots"));
                File.WriteAllText(Path.Combine(larp, "logs", "play.log"), new string('a', 1000));
                File.WriteAllText(Path.Combine(larp, "logs", "cap-1", "a.png"), new string('b', 2000));
                File.WriteAllText(Path.Combine(larp, "logs", "keep.txt"), "keep");
                File.WriteAllText(Path.Combine(larp, "baseline.log"), "baseline");
                File.WriteAllText(Path.Combine(larp, "options.ini"), "frame_rate = 30\r\n");
                File.WriteAllText(Path.Combine(larp, "game-dir.txt"), @"C:\game\r\n");
                File.WriteAllText(Path.Combine(larp, "data", "save.bin"), "save");
                File.WriteAllText(Path.Combine(larp, "bin", "RTXMFG-x.log"), "log");
                File.WriteAllText(Path.Combine(larp, "cache", "pipelines", "x.bin"), new string('c', 3000));
                File.WriteAllText(Path.Combine(larp, "cache", "cache-shared-keep", "keep.bin"), "keep");
                File.WriteAllText(Path.Combine(launcher, "shots", "s.png"), "png");
                File.WriteAllText(Path.Combine(launcher, "debug.log"), "dbg");
                File.WriteAllText(Path.Combine(launcher, "keep.txt"), "keep");

                var svc = new MaintenanceService(larp, launcher);
                var items = svc.ScanLight();
                check("items found", items.Count == 6, items.Count.ToString());
                var selected = new List<MaintItem>();
                MaintItem cache = null;
                foreach (var it in items)
                {
                    if (it.Id == "cache") { cache = it; continue; }
                    selected.Add(it);
                }
                check("cache not measured yet", cache != null && !cache.Measured, "");
                if (cache != null) svc.MeasureItem(cache);
                check("cache measured", cache != null && cache.Measured && cache.Bytes > 0, cache == null ? "" : cache.Bytes.ToString());

                var res = svc.Clean(selected, false);
                check("clean freed", res.Freed > 0, res.Freed.ToString());
                check("clean skipped none", res.Skipped == 0, res.Skipped.ToString());
                check("run log removed", !File.Exists(Path.Combine(larp, "logs", "play.log")), "");
                check("capture removed", !Directory.Exists(Path.Combine(larp, "logs", "cap-1")), "");
                check("test artifact removed", !File.Exists(Path.Combine(larp, "baseline.log")), "");
                check("bin log removed", !File.Exists(Path.Combine(larp, "bin", "RTXMFG-x.log")), "");
                check("launcher debug removed", !File.Exists(Path.Combine(launcher, "debug.log")), "");
                check("logs keep.txt kept", File.Exists(Path.Combine(larp, "logs", "keep.txt")), "");
                check("options.ini kept", File.Exists(Path.Combine(larp, "options.ini")), "");
                check("game-dir.txt kept", File.Exists(Path.Combine(larp, "game-dir.txt")), "");
                check("data kept", File.Exists(Path.Combine(larp, "data", "save.bin")), "");
                check("cache kept before its clean", File.Exists(Path.Combine(larp, "cache", "pipelines", "x.bin")), "");
                check("cache-shared kept", File.Exists(Path.Combine(larp, "cache", "cache-shared-keep", "keep.bin")), "");

                if (cache != null)
                {
                    var onlyCache = new List<MaintItem>();
                    onlyCache.Add(cache);
                    var res2 = svc.Clean(onlyCache, false);
                    check("cache clean", res2.Freed > 0 && res2.Skipped == 0, res2.Freed + "/" + res2.Skipped);
                    check("cache pipelines removed", !Directory.Exists(Path.Combine(larp, "cache", "pipelines")), "");
                    check("cache-shared still kept", File.Exists(Path.Combine(larp, "cache", "cache-shared-keep", "keep.bin")), "");
                }
            }
            catch (Exception ex)
            {
                check("maintenance test", false, ex.Message);
            }
            finally
            {
                try { if (Directory.Exists(root)) Directory.Delete(root, true); } catch { }
            }

            try
            {
                string dir = Path.GetDirectoryName(Path.GetFullPath(outPath));
                if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
                File.WriteAllText(outPath, (pass ? "ALL PASS\r\n\r\n" : "FAILURES\r\n\r\n") + sb.ToString(), new UTF8Encoding(false));
            }
            catch { }
            return pass ? 0 : 1;
        }

        static void WritePattern(string path, int len)
        {
            var b = new byte[len];
            for (int i = 0; i < len; i++) b[i] = (byte)((i * 31 + 7) & 0xFF);
            File.WriteAllBytes(path, b);
        }
    }
}
