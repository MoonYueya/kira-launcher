using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;

namespace Kira
{
    public class ManifestEntry
    {
        public string Path = "";
        public long Size;
        public long Mtime;
        public string Sha = "";
        public string Quick = "";
    }

    public class GameManifestFile
    {
        public int Version;
        public string GameDir = "";
        public string CreatedAt = "";
        public string DeepAt = "";
        public string QuickAt = "";
        public List<ManifestEntry> Files = new List<ManifestEntry>();

        public long TotalBytes()
        {
            long t = 0;
            foreach (var f in Files) t += f.Size;
            return t;
        }

        public int HashCount(bool deep)
        {
            int n = 0;
            foreach (var f in Files)
            {
                if (deep ? !string.IsNullOrEmpty(f.Sha) : !string.IsNullOrEmpty(f.Quick)) n++;
            }
            return n;
        }
    }

    public class ManifestCheck
    {
        public int Missing;
        public int Changed;
        public int Added;
        public bool Ok { get { return Missing == 0 && Changed == 0 && Added == 0; } }
    }

    public class VerifyProgress
    {
        public int FileIndex;
        public int FileCount;
        public string CurrentFile = "";
        public long BytesDone;
        public long BytesTotal;
        public int Percent;
    }

    public class VerifyResult
    {
        public bool Ok;
        public int Mismatched;
        public int Missing;
        public List<string> ChangedPaths = new List<string>();
        public GameManifestFile Updated;
        public long BytesRead;
        public bool Deep;
    }

    public class GameManifestService
    {
        public readonly string ManifestPath;

        public GameManifestService(string launcherDir)
        {
            ManifestPath = Path.Combine(launcherDir, "game-manifest.json");
        }

        public GameManifestFile Load()
        {
            try
            {
                if (!File.Exists(ManifestPath)) return null;
                var ser = new JavaScriptSerializer();
                var m = ser.Deserialize<GameManifestFile>(File.ReadAllText(ManifestPath, Encoding.UTF8));
                if (m == null || m.Files == null) return null;
                return m;
            }
            catch { return null; }
        }

        public void Save(GameManifestFile m)
        {
            try
            {
                var ser = new JavaScriptSerializer();
                File.WriteAllText(ManifestPath, ser.Serialize(m), new UTF8Encoding(false));
            }
            catch { }
        }

        public GameManifestFile Build(string gameDir)
        {
            var m = new GameManifestFile();
            m.Version = 2;
            m.GameDir = gameDir;
            m.CreatedAt = DateTime.Now.ToString("s");
            var files = EnumerateFilesSafe(gameDir);
            files.Sort(StringComparer.OrdinalIgnoreCase);
            foreach (var p in files)
            {
                try
                {
                    var fi = new FileInfo(p);
                    m.Files.Add(new ManifestEntry
                    {
                        Path = Relative(gameDir, p),
                        Size = fi.Length,
                        Mtime = fi.LastWriteTimeUtc.Ticks
                    });
                }
                catch { }
            }
            return m;
        }

        static string Relative(string root, string file)
        {
            string r = root.TrimEnd('\\', '/');
            if (file.StartsWith(r + "\\", StringComparison.OrdinalIgnoreCase))
                return file.Substring(r.Length + 1);
            return file;
        }

        static List<string> EnumerateFilesSafe(string root)
        {
            var list = new List<string>();
            var visited = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var stack = new Stack<string>();
            stack.Push(root);
            int dirs = 0;
            while (stack.Count > 0 && dirs < 20000)
            {
                string dir = stack.Pop();
                string real;
                try
                {
                    var attrs = File.GetAttributes(dir);
                    real = (attrs & FileAttributes.ReparsePoint) != 0 ? ResolvePath(dir) : Path.GetFullPath(dir);
                }
                catch { real = dir; }
                if (!visited.Add(real)) continue;
                dirs++;
                try
                {
                    foreach (var f in Directory.GetFiles(dir)) list.Add(f);
                    foreach (var d in Directory.GetDirectories(dir)) stack.Push(d);
                }
                catch { }
            }
            return list;
        }

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        static extern IntPtr CreateFileW(string lpFileName, uint dwDesiredAccess, uint dwShareMode,
            IntPtr lpSecurityAttributes, uint dwCreationDisposition, uint dwFlagsAndAttributes, IntPtr hTemplateFile);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        static extern uint GetFinalPathNameByHandleW(IntPtr hFile, StringBuilder lpszFilePath, uint cchFilePath, uint dwFlags);
        [DllImport("kernel32.dll")]
        static extern bool CloseHandle(IntPtr hObject);

        static string ResolvePath(string path)
        {
            const uint share = 1 | 2 | 4; // read | write | delete
            IntPtr h = CreateFileW(path, 0, share, IntPtr.Zero, 3, 0x02000000, IntPtr.Zero);
            if (h == IntPtr.Zero || h == new IntPtr(-1)) return Path.GetFullPath(path);
            try
            {
                var sb = new StringBuilder(1024);
                uint n = GetFinalPathNameByHandleW(h, sb, (uint)sb.Capacity, 0);
                if (n == 0) return Path.GetFullPath(path);
                string s = sb.ToString();
                if (s.StartsWith(@"\\?\")) s = s.Substring(4);
                return s;
            }
            finally { CloseHandle(h); }
        }

        public ManifestCheck Check(GameManifestFile m, string gameDir)
        {
            var c = new ManifestCheck();
            if (m == null) { c.Missing = 1; return c; }
            if (!string.Equals(m.GameDir.TrimEnd('\\'), gameDir.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase))
            {
                c.Changed = 1;
                return c;
            }
            var current = new Dictionary<string, FileInfo>(StringComparer.OrdinalIgnoreCase);
            foreach (var p in EnumerateFilesSafe(gameDir))
            {
                try
                {
                    var fi = new FileInfo(p);
                    current[Relative(gameDir, p)] = fi;
                }
                catch { }
            }
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var e in m.Files)
            {
                seen.Add(e.Path);
                FileInfo fi;
                if (!current.TryGetValue(e.Path, out fi)) { c.Missing++; continue; }
                if (fi.Length != e.Size || fi.LastWriteTimeUtc.Ticks != e.Mtime) c.Changed++;
            }
            foreach (var kv in current)
                if (!seen.Contains(kv.Key)) c.Added++;
            return c;
        }

        public VerifyResult Verify(GameManifestFile m, bool deep, Action<VerifyProgress> progress, CancellationToken ct)
        {
            var result = new VerifyResult();
            result.Deep = deep;
            if (m == null) { result.Missing = 1; return result; }

            var updated = new GameManifestFile();
            updated.Version = 2;
            updated.GameDir = m.GameDir;
            updated.CreatedAt = m.CreatedAt;
            updated.DeepAt = m.DeepAt;
            updated.QuickAt = m.QuickAt;
            foreach (var e in m.Files)
            {
                updated.Files.Add(new ManifestEntry { Path = e.Path, Size = e.Size, Mtime = e.Mtime, Sha = e.Sha, Quick = e.Quick });
            }

            long total = 0;
            foreach (var e in m.Files) total += deep ? e.Size : QuickBytes(e.Size);
            long done = 0;
            var lastReport = DateTime.MinValue;
            var started = DateTime.UtcNow;

            Action<int> report = delegate(int idx)
            {
                if (progress == null) return;
                var now = DateTime.UtcNow;
                if (idx < m.Files.Count && (now - lastReport).TotalMilliseconds < 180 && idx != 0) return;
                lastReport = now;
                var p = new VerifyProgress
                {
                    FileIndex = idx,
                    FileCount = m.Files.Count,
                    CurrentFile = idx < m.Files.Count ? m.Files[idx].Path : "",
                    BytesDone = done,
                    BytesTotal = total
                };
                p.Percent = total > 0 ? (int)Math.Min(100, done * 100 / total) : 0;
                progress(p);
            };

            for (int i = 0; i < m.Files.Count; i++)
            {
                ct.ThrowIfCancellationRequested();
                var e = m.Files[i];
                var ue = updated.Files[i];
                string full = Path.Combine(m.GameDir, e.Path);
                if (!File.Exists(full))
                {
                    result.Missing++;
                    result.ChangedPaths.Add(e.Path + " (missing)");
                    done += deep ? e.Size : QuickBytes(e.Size);
                    report(i + 1);
                    continue;
                }
                string hash;
                long before = done;
                Action<long> advance = delegate(long n) { done += n; };
                try
                {
                    if (deep) hash = HashFull(full, advance, ct);
                    else hash = HashQuick(full, e.Size, advance, ct);
                }
                catch (OperationCanceledException) { throw; }
                catch (Exception)
                {
                    result.Mismatched++;
                    result.ChangedPaths.Add(e.Path + " (read error)");
                    report(i + 1);
                    continue;
                }
                result.BytesRead += done - before;
                string expected = deep ? e.Sha : e.Quick;
                if (!string.IsNullOrEmpty(expected) && !string.Equals(expected, hash, StringComparison.OrdinalIgnoreCase))
                {
                    result.Mismatched++;
                    if (result.ChangedPaths.Count < 20) result.ChangedPaths.Add(e.Path);
                    report(i + 1);
                    continue;
                }
                if (deep) ue.Sha = hash; else ue.Quick = hash;
                try
                {
                    var fi = new FileInfo(full);
                    ue.Size = fi.Length;
                    ue.Mtime = fi.LastWriteTimeUtc.Ticks;
                }
                catch { }
                report(i + 1);
            }

            result.Ok = result.Mismatched == 0 && result.Missing == 0;
            if (result.Ok)
            {
                if (deep) updated.DeepAt = DateTime.Now.ToString("s"); else updated.QuickAt = DateTime.Now.ToString("s");
                result.Updated = updated;
            }
            return result;
        }

        static long QuickBytes(long size)
        {
            if (size <= 6L * 1024 * 1024) return size;
            return 6L * 1024 * 1024;
        }

        static string Hex(byte[] b)
        {
            var sb = new StringBuilder(b.Length * 2);
            foreach (byte x in b) sb.Append(x.ToString("X2"));
            return sb.ToString();
        }

        static string HashFull(string path, Action<long> advance, CancellationToken ct)
        {
            using (var sha = SHA256.Create())
            using (var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite, 1024 * 1024, FileOptions.SequentialScan))
            {
                var buf = new byte[1024 * 1024];
                int n;
                while ((n = fs.Read(buf, 0, buf.Length)) > 0)
                {
                    ct.ThrowIfCancellationRequested();
                    sha.TransformBlock(buf, 0, n, buf, 0);
                    if (advance != null) advance(n);
                }
                sha.TransformFinalBlock(buf, 0, 0);
                return Hex(sha.Hash);
            }
        }

        static string HashQuick(string path, long size, Action<long> advance, CancellationToken ct)
        {
            const int chunk = 2 * 1024 * 1024;
            var offsets = new List<long>();
            offsets.Add(0);
            if (size > chunk)
            {
                offsets.Add(Math.Max(0, size - chunk));
                if (size > 2L * chunk) offsets.Add(Math.Max(0, (size - chunk) / 2));
            }
            offsets.Sort();
            using (var sha = SHA256.Create())
            using (var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite, 1024 * 1024, FileOptions.RandomAccess))
            {
                var sizeBytes = BitConverter.GetBytes(size);
                sha.TransformBlock(sizeBytes, 0, sizeBytes.Length, sizeBytes, 0);
                var buf = new byte[chunk];
                long lastEnd = -1;
                foreach (long off in offsets)
                {
                    ct.ThrowIfCancellationRequested();
                    if (off <= lastEnd) continue;
                    long want = Math.Min(chunk, size - off);
                    if (want <= 0) continue;
                    fs.Seek(off, SeekOrigin.Begin);
                    int read = 0;
                    while (read < want)
                    {
                        int n = fs.Read(buf, read, (int)(want - read));
                        if (n <= 0) break;
                        read += n;
                    }
                    if (read > 0)
                    {
                        sha.TransformBlock(buf, 0, read, buf, 0);
                        if (advance != null) advance(read);
                    }
                    lastEnd = off + read;
                }
                sha.TransformFinalBlock(buf, 0, 0);
                return Hex(sha.Hash);
            }
        }

        public static string FormatSize(long bytes)
        {
            double b = bytes;
            if (b >= 1024.0 * 1024 * 1024) return (b / (1024.0 * 1024 * 1024)).ToString("0.##", CultureInfo.InvariantCulture) + " GB";
            if (b >= 1024.0 * 1024) return (b / (1024.0 * 1024)).ToString("0.#", CultureInfo.InvariantCulture) + " MB";
            if (b >= 1024) return (b / 1024.0).ToString("0.#", CultureInfo.InvariantCulture) + " KB";
            return bytes + " B";
        }
    }
}
