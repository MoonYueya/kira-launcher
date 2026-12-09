using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;

namespace Kira
{
    public class MaintItem
    {
        public string Id = "";
        public string LabelKey = "";
        public string DescKey = "";
        public bool DefaultOn;
        public bool Cache;
        public bool Measured;
        public long Bytes;
        public int Files;
        public readonly List<string> FilesToDelete = new List<string>();
        public readonly List<string> DirsToDelete = new List<string>();

        public bool Selected;
    }

    public class MaintCleanResult
    {
        public long Freed;
        public int Deleted;
        public int Skipped;
    }

    public class MaintenanceService
    {
        readonly string _larpDir;
        readonly string _launcherDir;

        public MaintenanceService(string larpDir, string launcherDir)
        {
            _larpDir = larpDir;
            _launcherDir = launcherDir;
        }

        public List<MaintItem> ScanLight()
        {
            var items = new List<MaintItem>();
            var runLogs = Item("runLogs", "maint.item.runLogs", "maint.item.runLogs.desc", true, false);
            AddFiles(runLogs, Path.Combine(_larpDir, "logs"), "*.log", false);
            AddFiles(runLogs, Path.Combine(_larpDir, "logs"), "*.log.err", false);
            items.Add(runLogs);

            var captures = Item("captures", "maint.item.captures", "maint.item.captures.desc", true, false);
            AddDirs(captures, Path.Combine(_larpDir, "logs"), "cap-*");
            AddDirs(captures, Path.Combine(_larpDir, "logs"), "targets-*");
            AddDirs(captures, Path.Combine(_larpDir, "logs"), "_crop_tmp");
            AddDirs(captures, Path.Combine(_larpDir, "logs"), "_zoom_tmp");
            AddFiles(captures, Path.Combine(_larpDir, "logs"), "*.png", false);
            items.Add(captures);

            var tests = Item("testFiles", "maint.item.tests", "maint.item.tests.desc", true, false);
            AddTestArtifacts(tests);
            items.Add(tests);

            var cache = Item("cache", "maint.item.cache", "maint.item.cache.desc", false, true);
            AddDirChildren(cache, Path.Combine(_larpDir, "cache"));
            items.Add(cache);

            var launcher = Item("launcher", "maint.item.launcher", "maint.item.launcher.desc", true, false);
            AddFiles(launcher, Path.Combine(_launcherDir, "shots"), "*", false);
            AddFile(launcher, Path.Combine(_launcherDir, "debug.log"));
            AddFile(launcher, Path.Combine(_launcherDir, "crash.log"));
            items.Add(launcher);

            var binLogs = Item("binLogs", "maint.item.binLogs", "maint.item.binLogs.desc", true, false);
            AddFiles(binLogs, Path.Combine(_larpDir, "bin"), "*.log", false);
            items.Add(binLogs);

            foreach (var it in items)
            {
                if (it.Cache) continue;
                Measure(it);
                it.Measured = true;
            }
            return items;
        }

        public void MeasureItem(MaintItem it)
        {
            Measure(it);
            it.Measured = true;
        }

        public List<MaintItem> Scan()
        {
            var items = ScanLight();
            foreach (var it in items)
            {
                if (!it.Measured) { Measure(it); it.Measured = true; }
            }
            return items;
        }

        static MaintItem Item(string id, string label, string desc, bool def, bool cache)
        {
            return new MaintItem { Id = id, LabelKey = label, DescKey = desc, DefaultOn = def, Cache = cache };
        }

        void AddTestArtifacts(MaintItem it)
        {
            try
            {
                foreach (var f in Directory.GetFiles(_larpDir))
                {
                    string n = Path.GetFileName(f).ToLowerInvariant();
                    if (n.Contains("cache-shared")) continue;
                    bool hit = n.StartsWith("baseline.") || n.StartsWith("mfg2x.") || n.StartsWith("pacing2x.") ||
                               n.StartsWith("selftest.") || Regex.IsMatch(n, @"^clip\d+\.(log|txt|json)$");
                    if (hit) AddFile(it, f);
                }
            }
            catch { }
        }

        static void AddFile(MaintItem it, string path)
        {
            try
            {
                if (!File.Exists(path)) return;
                if (path.IndexOf("cache-shared", StringComparison.OrdinalIgnoreCase) >= 0) return;
                it.FilesToDelete.Add(path);
            }
            catch { }
        }

        static void AddFiles(MaintItem it, string dir, string pattern, bool recursive)
        {
            try
            {
                if (!Directory.Exists(dir)) return;
                foreach (var f in Directory.GetFiles(dir, pattern, recursive ? SearchOption.AllDirectories : SearchOption.TopDirectoryOnly))
                {
                    if (f.IndexOf("cache-shared", StringComparison.OrdinalIgnoreCase) >= 0) continue;
                    it.FilesToDelete.Add(f);
                }
            }
            catch { }
        }

        static void AddDirs(MaintItem it, string dir, string pattern)
        {
            try
            {
                if (!Directory.Exists(dir)) return;
                foreach (var d in Directory.GetDirectories(dir, pattern))
                {
                    if (d.IndexOf("cache-shared", StringComparison.OrdinalIgnoreCase) >= 0) continue;
                    it.DirsToDelete.Add(d);
                }
            }
            catch { }
        }

        static void AddDirChildren(MaintItem it, string dir)
        {
            try
            {
                if (!Directory.Exists(dir)) return;
                foreach (var f in Directory.GetFiles(dir)) AddFile(it, f);
                foreach (var d in Directory.GetDirectories(dir))
                {
                    if (Path.GetFileName(d).IndexOf("cache-shared", StringComparison.OrdinalIgnoreCase) >= 0) continue;
                    it.DirsToDelete.Add(d);
                }
            }
            catch { }
        }

        static void Measure(MaintItem it)
        {
            long bytes = 0;
            int files = 0;
            foreach (var f in it.FilesToDelete)
            {
                try { var fi = new FileInfo(f); if (fi.Exists) { bytes += fi.Length; files++; } } catch { }
            }
            foreach (var d in it.DirsToDelete)
            {
                try
                {
                    foreach (var f in Directory.GetFiles(d, "*", SearchOption.AllDirectories))
                    {
                        try { var fi = new FileInfo(f); bytes += fi.Length; files++; } catch { }
                    }
                }
                catch { }
            }
            it.Bytes = bytes;
            it.Files = files;
        }

        public MaintCleanResult Clean(List<MaintItem> selected, bool gameRunning)
        {
            var r = new MaintCleanResult();
            foreach (var it in selected)
            {
                if (it.Cache && gameRunning) { r.Skipped++; continue; }
                foreach (var f in it.FilesToDelete)
                {
                    try
                    {
                        if (!File.Exists(f)) continue;
                        long len = new FileInfo(f).Length;
                        File.Delete(f);
                        r.Freed += len;
                        r.Deleted++;
                    }
                    catch { r.Skipped++; }
                }
                foreach (var d in it.DirsToDelete)
                {
                    try
                    {
                        if (!Directory.Exists(d)) continue;
                        long len = DirSize(d);
                        Directory.Delete(d, true);
                        r.Freed += len;
                        r.Deleted++;
                    }
                    catch { r.Skipped++; }
                }
            }
            return r;
        }

        static long DirSize(string dir)
        {
            long b = 0;
            try
            {
                foreach (var f in Directory.GetFiles(dir, "*", SearchOption.AllDirectories))
                {
                    try { b += new FileInfo(f).Length; } catch { }
                }
            }
            catch { }
            return b;
        }
    }
}
