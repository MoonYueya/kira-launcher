using System.Collections.Generic;
using System.IO;

namespace Kira
{
    // Housekeeping for the larp builds and backups left in Larp\bin. The
    // download itself lives in BuildDownloader.cs; this only frees the space.
    static class LarpBuilds
    {
        public static List<string> OldBuilds(LauncherCore core)
        {
            var list = new List<string>();
            string bin = Path.Combine(core.LarpDir, "bin");
            try
            {
                if (!Directory.Exists(bin)) return list;
                foreach (string f in Directory.GetFiles(bin))
                {
                    string n = Path.GetFileName(f).ToLowerInvariant();
                    if (!n.StartsWith("larp")) continue;
                    if (n == "larp.exe") continue;
                    if (n.EndsWith(".exe") || n.IndexOf(".exe.") >= 0) list.Add(f);
                }
            }
            catch { }
            return list;
        }

        public static long DeleteOldBuilds(LauncherCore core, out int count)
        {
            count = 0;
            long bytes = 0;
            foreach (string f in OldBuilds(core))
            {
                try
                {
                    bytes += new FileInfo(f).Length;
                    File.Delete(f);
                    count++;
                }
                catch { }
            }
            return bytes;
        }
    }
}
