using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Threading;
using System.Windows;

namespace Kira
{
    static class Program
    {
        [STAThread]
        static int Main(string[] args)
        {
            try
            {
                return Run(args);
            }
            catch (Exception ex)
            {
                try { File.WriteAllText(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "crash.log"), ex.ToString()); } catch { }
                return 1;
            }
        }

        static void Dbg(string root, string msg)
        {
            try
            {
                if (Environment.GetEnvironmentVariable("KIRA_DEBUG") == "1")
                    File.AppendAllText(Path.Combine(root, "debug.log"), DateTime.Now.ToString("HH:mm:ss.fff") + " " + msg + "\r\n");
            }
            catch { }
        }

        static int Run(string[] args)
        {
            var opts = new StartOptions();
            string selfTest = null;
            string scanTest = null;
            string manifestTest = null;
            string buildManifest = null;
            string maintTest = null;
            string iconTest = null;
            string dlShot = null;
            string updateCheck = null;
            string autoConfigOut = null;
            string cmdTextOut = null;
            long fakeVram = 0;
            string fakeGpu = null;
            for (int i = 0; i < args.Length; i++)
            {
                string a = args[i];
                string next = i + 1 < args.Length ? args[i + 1] : null;
                if (a == "--shot" && next != null) { opts.Shot = true; opts.ShotPath = next; i++; }
                else if (a == "--selftest" && next != null) { selfTest = next; i++; }
                else if (a == "--scantest" && next != null) { scanTest = next; i++; }
                else if (a == "--manifesttest" && next != null) { manifestTest = next; i++; }
                else if (a == "--buildmanifest" && next != null) { buildManifest = next; i++; }
                else if (a == "--mainttest" && next != null) { maintTest = next; i++; }
                else if (a == "--icontest" && next != null) { iconTest = next; i++; }
                else if (a == "--dlshot" && next != null) { dlShot = next; i++; }
                else if (a == "--updatecheck" && next != null) { updateCheck = next; i++; }
                else if (a == "--autoconfig" && next != null) { autoConfigOut = next; i++; }
                else if (a == "--cmdtext" && next != null) { cmdTextOut = next; i++; }
                else if (a == "--fake-vram" && next != null) { long.TryParse(next, NumberStyles.Integer, CultureInfo.InvariantCulture, out fakeVram); i++; }
                else if (a == "--fake-gpu" && next != null) { fakeGpu = next; i++; }
                else if (a == "--plan" && next != null) { opts.PlanPath = next; i++; }
                else if (a == "--lang" && next != null) { opts.ShotLang = next; i++; }
                else if (a == "--tab" && next != null) { opts.ShotTab = next; i++; }
                else if (a == "--width" && next != null) { double.TryParse(next, NumberStyles.Float, CultureInfo.InvariantCulture, out opts.Width); i++; }
                else if (a == "--height" && next != null) { double.TryParse(next, NumberStyles.Float, CultureInfo.InvariantCulture, out opts.Height); i++; }
                else if (a == "--scale" && next != null) { double.TryParse(next, NumberStyles.Float, CultureInfo.InvariantCulture, out opts.Scale); i++; }
            }
            if (opts.Width < 900) opts.Width = 1400;
            if (opts.Height < 600) opts.Height = 880;
            if (opts.Scale <= 0.1) opts.Scale = 1.5;

            string root = AppDomain.CurrentDomain.BaseDirectory;
            Dbg(root, "start " + string.Join(" ", args));
            var core = new LauncherCore(root);
            Dbg(root, "core larp=" + core.LarpDir);
            Dbg(root, "kira v" + SelfUpdater.Version);

            if (!string.IsNullOrEmpty(cmdTextOut))
            {
                string gameDir = core.ReadGameDir();
                if (string.IsNullOrEmpty(gameDir))
                {
                    File.WriteAllText(cmdTextOut, "error=no game dir\r\n", new System.Text.UTF8Encoding(false));
                    return 1;
                }
                string title = Path.Combine(gameDir.Trim(), "game_scarlett_master.exe");
                string launchArgs = "run \"" + title + "\" --execute --";
                if (core.Store.Config.skipIntro) launchArgs += " -skipToIIS";
                string text = "exe=" + core.LarpExe + "\r\nworkdir=" + core.LarpDir + "\r\nargs=" + launchArgs + "\r\n"
                    + "@echo off\r\ncd /d \"" + core.LarpDir + "\"\r\n\"" + core.LarpExe + "\" " + launchArgs + "\r\n";
                string dir = Path.GetDirectoryName(Path.GetFullPath(cmdTextOut));
                if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
                File.WriteAllText(cmdTextOut, text, new System.Text.UTF8Encoding(false));
                return 0;
            }

            if (!string.IsNullOrEmpty(autoConfigOut))
            {
                bool fake = fakeVram > 0 || !string.IsNullOrEmpty(fakeGpu);
                var m = AutoConfig.Probe(fake, fakeVram, fakeGpu);
                string text = AutoConfig.Explain(core.Store, m);
                string dir = Path.GetDirectoryName(Path.GetFullPath(autoConfigOut));
                if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
                File.WriteAllText(autoConfigOut, text, new System.Text.UTF8Encoding(false));
                return 0;
            }

            if (!string.IsNullOrEmpty(selfTest))
                return SelfTest.Run(core, selfTest);

            if (!string.IsNullOrEmpty(manifestTest))
                return SelfTest.RunManifest(core.RootDir, manifestTest);

            if (!string.IsNullOrEmpty(maintTest))
                return SelfTest.RunMaint(core.RootDir, maintTest);

            if (!string.IsNullOrEmpty(iconTest))
            {
                string dir = Path.Combine(core.RootDir, "devtest", "icon-test");
                Directory.CreateDirectory(dir);
                string copy = Path.Combine(dir, "larp.exe");
                string src = Path.Combine(core.RootDir, "tools", "IconTool.exe");
                if (!File.Exists(src)) src = Path.Combine(core.RootDir, "Kira-Launcher.exe");
                File.Copy(src, copy, true);
                IconEmbedder.ApplyIcon(copy, Path.Combine(core.AssetsDir, "vi-original.ico"));
                bool ok = IconEmbedder.HasIcon(copy);
                string outDir = Path.GetDirectoryName(Path.GetFullPath(iconTest));
                if (!string.IsNullOrEmpty(outDir)) Directory.CreateDirectory(outDir);
                File.WriteAllText(iconTest, (ok ? "ALL PASS" : "FAIL") + "\r\n", new System.Text.UTF8Encoding(false));
                return ok ? 0 : 1;
            }
            if (!string.IsNullOrEmpty(updateCheck))
            {
                var done = new ManualResetEvent(false);
                SelfUpdater.UpdateInfo found = null;
                string err = null;
                SelfUpdater.CheckAsync(delegate(SelfUpdater.UpdateInfo info, string e)
                {
                    found = info;
                    err = e;
                    done.Set();
                });
                done.WaitOne(30000);
                string text = "current=" + SelfUpdater.Version + "\r\n";
                if (err != null) text += "error=" + err + "\r\n";
                else if (found == null) text += "latest=none\r\n";
                else text += "latest=" + found.Tag + "\r\nasset=" + found.AssetName + "\r\nurl=" + found.AssetUrl + "\r\nsize=" + found.Size + "\r\n";
                string dir = Path.GetDirectoryName(Path.GetFullPath(updateCheck));
                if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
                File.WriteAllText(updateCheck, text, new System.Text.UTF8Encoding(false));
                return err != null ? 1 : 0;
            }

            if (!string.IsNullOrEmpty(dlShot))
            {
                var dlg = new BuildDownloaderWindow(null, core, null);
                string dir = Path.GetDirectoryName(Path.GetFullPath(dlShot));
                if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
                dlg.RenderForShot(dlShot);
                return 0;
            }

            if (!string.IsNullOrEmpty(buildManifest))
            {
                string g = core.QuickFindGame();
                var svc = new GameManifestService(core.RootDir);
                var m = svc.Build(g);
                svc.Save(m);
                string dir = Path.GetDirectoryName(Path.GetFullPath(buildManifest));
                if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
                File.WriteAllText(buildManifest,
                    "game=" + g + "\r\nfiles=" + m.Files.Count + "\r\nbytes=" + m.TotalBytes() +
                    "\r\nsize=" + GameManifestService.FormatSize(m.TotalBytes()) + "\r\n",
                    new System.Text.UTF8Encoding(false));
                return 0;
            }

            if (!string.IsNullOrEmpty(scanTest))
            {
                var sw = Stopwatch.StartNew();
                long scanned = 0;
                string found = core.ScanForGame(null, CancellationToken.None, out scanned);
                string dir = Path.GetDirectoryName(Path.GetFullPath(scanTest));
                if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
                File.WriteAllText(scanTest, "found=" + found + "\r\nscanned=" + scanned + "\r\nms=" + sw.ElapsedMilliseconds + "\r\n", new System.Text.UTF8Encoding(false));
                return found.Length > 0 ? 0 : 1;
            }

            if (!string.IsNullOrEmpty(opts.PlanPath))
            {
                try
                {
                    var man = SettingsManifestService.Refresh(core, 3000);
                    Dbg(root, "manifest " + (man == null ? "null (" + SettingsManifestService.LastError + ")" : man.Settings.Count + " settings"));
                    if (man != null) core.Store.ApplyManifest(man);
                    Dbg(root, "defs " + core.Store.Defs.Count + " test_pref=" + core.Store.Get("test_pref"));
                }
                catch (Exception ex) { Dbg(root, "manifest failed: " + ex.Message); }
                string game = core.QuickFindGame();
                string text = core.BuildPlan(game).Text();
                string dir = Path.GetDirectoryName(Path.GetFullPath(opts.PlanPath));
                if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
                File.WriteAllText(opts.PlanPath, text, new System.Text.UTF8Encoding(false));
                return 0;
            }

            AppDomain.CurrentDomain.UnhandledException += delegate(object s, UnhandledExceptionEventArgs e)
            {
                try { File.WriteAllText(Path.Combine(root, "crash.log"), Convert.ToString(e.ExceptionObject)); } catch { }
            };

            // GUI start: apply per-machine defaults once (never overrides user-edited values).
            try { AutoConfig.Apply(core.Store, true); } catch { }

            var app = new Application();
            app.ShutdownMode = ShutdownMode.OnMainWindowClose;
            app.DispatcherUnhandledException += delegate(object s, System.Windows.Threading.DispatcherUnhandledExceptionEventArgs e)
            {
                try { File.WriteAllText(Path.Combine(root, "crash.log"), e.Exception.ToString()); } catch { }
                e.Handled = true;
                app.Shutdown(1);
            };
            Dbg(root, "before window");
            var win = new MainWindow(core, opts);
            Dbg(root, "window built");
            if (!string.IsNullOrEmpty(opts.ShotPath))
            {
                Dbg(root, "prepare shot");
                win.PrepareShot();
                Dbg(root, "prepared");
                string dir = Path.GetDirectoryName(Path.GetFullPath(opts.ShotPath));
                if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
                win.RenderShot(opts.ShotPath, opts.Scale);
                Dbg(root, "rendered " + opts.ShotPath);
                return 0;
            }
            app.MainWindow = win;
            app.Run(win);
            return 0;
        }
    }
}
