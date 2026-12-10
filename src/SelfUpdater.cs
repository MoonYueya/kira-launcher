using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Net;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

namespace Kira
{
    // Self-update for the launcher itself. Version lives here and is shown in
    // the footer ("KIRA v…"); releases are the vX.Y.Z tags of this repository.
    static class SelfUpdater
    {
        // Bump this together with the release tag (release process step).
        public const string Version = "1.3.0";
        const string Repo = "MoonYueya/kira-launcher";
        const string UserAgent = "Kira-Launcher";

        public class UpdateInfo
        {
            public string Tag { get; set; }
            public string AssetUrl { get; set; }
            public string AssetName { get; set; }
            public long Size { get; set; }
        }

        public static string MarkerPath
        {
            get { return Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "update.log"); }
        }

        static int[] ParseVersion(string tag)
        {
            var m = Regex.Match(tag != null ? tag : "", @"^v(\d+)\.(\d+)\.(\d+)$");
            if (!m.Success) return null;
            return new int[]
            {
                int.Parse(m.Groups[1].Value),
                int.Parse(m.Groups[2].Value),
                int.Parse(m.Groups[3].Value)
            };
        }

        static int[] LocalVersion()
        {
            return ParseVersion("v" + Version);
        }

        static bool IsNewer(string tag)
        {
            int[] remote = ParseVersion(tag);
            int[] local = LocalVersion();
            if (remote == null) return false;
            if (local == null) return true;
            for (int i = 0; i < 3; i++)
            {
                if (remote[i] > local[i]) return true;
                if (remote[i] < local[i]) return false;
            }
            return false;
        }

        // done(info, error): info != null → newer release available;
        // info == null && error == null → already up to date.
        public static void CheckAsync(Action<UpdateInfo, string> done)
        {
            Task.Run(delegate
            {
                UpdateInfo info = null;
                string error = null;
                try
                {
                    try { ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12; } catch { }
                    var req = (HttpWebRequest)WebRequest.Create("https://api.github.com/repos/" + Repo + "/releases?per_page=30");
                    req.UserAgent = UserAgent;
                    req.Accept = "application/vnd.github+json";
                    req.Timeout = 15000;
                    string json = null;
                    using (var resp = req.GetResponse())
                    using (var s = resp.GetResponseStream())
                    using (var r = new StreamReader(s))
                        json = r.ReadToEnd();

                    var ser = new JavaScriptSerializer();
                    ser.MaxJsonLength = 8 * 1024 * 1024;
                    var arr = ser.Deserialize<List<Dictionary<string, object>>>(json);
                    if (arr != null)
                    {
                        foreach (var o in arr)
                        {
                            bool pre = o.ContainsKey("prerelease") && Convert.ToBoolean(o["prerelease"]);
                            if (pre) continue;
                            string tag = o.ContainsKey("tag_name") ? Convert.ToString(o["tag_name"]) : "";
                            if (ParseVersion(tag) == null) continue;
                            if (!IsNewer(tag)) continue;
                            var assets = o.ContainsKey("assets") ? o["assets"] as System.Collections.IList : null;
                            if (assets == null) continue;
                            foreach (var ao in assets)
                            {
                                var ad = ao as Dictionary<string, object>;
                                if (ad == null) continue;
                                string name = ad.ContainsKey("name") ? Convert.ToString(ad["name"]) : "";
                                if (!name.StartsWith("Kira-Launcher-", StringComparison.OrdinalIgnoreCase)) continue;
                                if (!name.EndsWith(".zip", StringComparison.OrdinalIgnoreCase)) continue;
                                var u = new UpdateInfo();
                                u.Tag = tag;
                                u.AssetName = name;
                                u.AssetUrl = ad.ContainsKey("browser_download_url") ? Convert.ToString(ad["browser_download_url"]) : "";
                                u.Size = ad.ContainsKey("size") ? Convert.ToInt64(ad["size"]) : 0;
                                if (u.AssetUrl.Length > 0) { info = u; break; }
                            }
                            if (info != null) break;
                        }
                    }
                }
                catch (Exception ex)
                {
                    error = ex.Message;
                }
                if (done != null)
                {
                    try { done(info, error); } catch { }
                }
            });
        }

        public static void DownloadAsync(UpdateInfo info, string dest, Action<int, long, long> progress, Action<string> done)
        {
            try
            {
                var wc = new WebClient();
                wc.Headers[HttpRequestHeader.UserAgent] = UserAgent;
                if (progress != null)
                    wc.DownloadProgressChanged += delegate(object s, DownloadProgressChangedEventArgs e)
                    {
                        progress(e.ProgressPercentage, e.BytesReceived, e.TotalBytesToReceive);
                    };
                wc.DownloadFileCompleted += delegate(object s, System.ComponentModel.AsyncCompletedEventArgs e)
                {
                    try { wc.Dispose(); } catch { }
                    if (done != null) done(e.Error != null ? e.Error.Message : null);
                };
                wc.DownloadFileAsync(new Uri(info.AssetUrl), dest);
            }
            catch (Exception ex)
            {
                if (done != null) done(ex.Message);
            }
        }

        // Extracts Kira-Launcher.exe from the release zip to "<exe>.new" and
        // refreshes fonts\; returns an error string or null.
        public static string PrepareFromZip(string zipPath)
        {
            try
            {
                string exe = CurrentExePath();
                string fonts = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "fonts");
                using (var zip = ZipFile.OpenRead(zipPath))
                {
                    bool foundExe = false;
                    foreach (var e in zip.Entries)
                    {
                        string n = e.FullName.Replace('\\', '/');
                        if (n.EndsWith("/")) continue;
                        if (n.IndexOf("..", StringComparison.Ordinal) >= 0) continue;
                        string file = n.Substring(n.LastIndexOf('/') + 1);
                        if (file.Equals("Kira-Launcher.exe", StringComparison.OrdinalIgnoreCase))
                        {
                            e.ExtractToFile(exe + ".new", true);
                            foundExe = true;
                        }
                        else if (n.StartsWith("fonts/", StringComparison.OrdinalIgnoreCase))
                        {
                            Directory.CreateDirectory(fonts);
                            e.ExtractToFile(Path.Combine(fonts, file), true);
                        }
                    }
                    if (!foundExe) return "package has no Kira-Launcher.exe";
                }
                var fi = new FileInfo(exe + ".new");
                if (!fi.Exists || fi.Length < 64 * 1024) return "downloaded launcher looks invalid";
                return null;
            }
            catch (Exception ex) { return ex.Message; }
        }

        static string CurrentExePath()
        {
            try { return Process.GetCurrentProcess().MainModule.FileName; }
            catch { return Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Kira-Launcher.exe"); }
        }

        // Renames the running exe aside, puts the new one in place and starts it.
        // The caller must shut the current process down on success.
        public static bool ApplyAndRestart(string tag, out string error)
        {
            error = null;
            string exe = CurrentExePath();
            string old = exe + ".old";
            string fresh = exe + ".new";
            try
            {
                try { if (File.Exists(old)) File.Delete(old); } catch { }
                File.Move(exe, old);
                try
                {
                    File.Move(fresh, exe);
                }
                catch (Exception ex)
                {
                    try { File.Move(old, exe); } catch { }
                    error = ex.Message;
                    return false;
                }
                try
                {
                    File.WriteAllText(MarkerPath, tag + "\r\n");
                }
                catch { }
                var psi = new ProcessStartInfo { FileName = exe, WorkingDirectory = AppDomain.CurrentDomain.BaseDirectory, UseShellExecute = true };
                Process.Start(psi);
                return true;
            }
            catch (Exception ex)
            {
                error = ex.Message;
                return false;
            }
        }

        // On startup: reports and clears a marker left by the previous update.
        // Returns the tag of the last update, or null.
        public static string ConsumeMarker(out bool succeeded)
        {
            succeeded = false;
            try
            {
                if (!File.Exists(MarkerPath)) return null;
                string tag = File.ReadAllText(MarkerPath).Trim();
                File.Delete(MarkerPath);
                succeeded = string.Equals(tag, "v" + Version, StringComparison.OrdinalIgnoreCase);
                string old = CurrentExePath() + ".old";
                try { if (File.Exists(old)) File.Delete(old); } catch { }
                return tag;
            }
            catch { return null; }
        }
    }
}
