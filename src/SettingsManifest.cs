using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

namespace Kira
{
    public class ManifestSetting
    {
        public string Key = "";
        public string Env = "";
        public string Kind = "string";       // bool / int / float / choice / string
        public List<string> Choices = new List<string>();
        public string Default;               // null: layer default (do not write)
        public double? Min;
        public double? Max;
        public double? Step;
        public string Unit = "";
        public string Page = "advanced";
        public string Label = "";            // i18n key, fallback to Key
    }

    public class SettingsManifest
    {
        public string Exe = "";
        public List<ManifestSetting> Settings = new List<ManifestSetting>();
    }

    // Reads `larp.exe settings --json`, caches it per larp.exe hash in
    // Launcher\settings-cache.json, and never blocks the UI for more than the
    // probe timeout. Older exes without the subcommand fall back to the
    // built-in settings list.
    static class SettingsManifestService
    {
        public const string CacheName = "settings-cache.json";
        public static string LastError = "";

        static string CachePath(LauncherCore core)
        {
            return Path.Combine(core.RootDir, CacheName);
        }

        static string ExeHash(LauncherCore core)
        {
            try { return LauncherCore.HashFile(core.LarpExe); }
            catch { return ""; }
        }

        public static SettingsManifest LoadCached(LauncherCore core)
        {
            try
            {
                LastError = "";
                string p = CachePath(core);
                if (!File.Exists(p)) { LastError = "no cache"; return null; }
                var m = Parse(File.ReadAllText(p, Encoding.UTF8));
                if (m == null || m.Settings.Count == 0) { LastError = "parse"; return null; }
                string hash = ExeHash(core);
                LastError = "hash file=" + m.Exe + " exe=" + hash;
                if (hash.Length == 0 || !string.Equals(m.Exe, hash, StringComparison.OrdinalIgnoreCase)) return null;
                return m;
            }
            catch (Exception ex) { LastError = "cache ex: " + ex.Message; return null; }
        }

        // Returns a manifest matching the current larp.exe, from cache when the
        // hash matches, else from a bounded `settings --json` probe. Null means
        // "fall back to the built-in list".
        public static SettingsManifest Refresh(LauncherCore core, int timeoutMs)
        {
            try
            {
                var cached = LoadCached(core);
                if (cached != null) return cached;
                string hash = ExeHash(core);
                if (hash.Length == 0 || !File.Exists(core.LarpExe)) return null;

                string json = Probe(core, timeoutMs);
                if (json == null) return null;
                var m = Parse(json);
                if (m == null || m.Settings.Count == 0) return null;
                m.Exe = hash;
                try
                {
                    var ser = new JavaScriptSerializer();
                    ser.MaxJsonLength = 8 * 1024 * 1024;
                    File.WriteAllText(CachePath(core), ser.Serialize(m), new UTF8Encoding(false));
                }
                catch { }
                return m;
            }
            catch { return null; }
        }

        public static Task<SettingsManifest> RefreshAsync(LauncherCore core, int timeoutMs)
        {
            return Task.Run(delegate { return Refresh(core, timeoutMs); });
        }

        static string Probe(LauncherCore core, int timeoutMs)
        {
            Process p = null;
            try
            {
                var psi = new ProcessStartInfo
                {
                    FileName = core.LarpExe,
                    Arguments = "settings --json",
                    WorkingDirectory = core.LarpDir,
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    StandardOutputEncoding = Encoding.UTF8
                };
                p = new Process { StartInfo = psi };
                p.Start();
                // Readers must start after Start() (a pipe nobody drains blocks
                // the child once its buffer fills).
                Task<string> outTask = p.StandardOutput.ReadToEndAsync();
                Task<string> errTask = p.StandardError.ReadToEndAsync();
                if (!p.WaitForExit(Math.Max(500, timeoutMs)))
                {
                    try { p.Kill(); } catch { }
                    return null;
                }
                try { outTask.Wait(1000); } catch { }
                try { errTask.Wait(1000); } catch { }
                if (p.ExitCode != 0) return null;
                string text = outTask.Status == TaskStatus.RanToCompletion ? outTask.Result : null;
                return string.IsNullOrEmpty(text) ? null : text;
            }
            catch { return null; }
            finally { try { if (p != null) p.Dispose(); } catch { } }
        }

        public static SettingsManifest Parse(string json)
        {
            try
            {
                var ser = new JavaScriptSerializer();
                ser.MaxJsonLength = 8 * 1024 * 1024;
                var root = ser.Deserialize<Dictionary<string, object>>(json);
                if (root == null) return null;
                var m = new SettingsManifest();
                m.Exe = root.ContainsKey("exe") ? Convert.ToString(root["exe"]) : "";
                var arr = root.ContainsKey("settings") ? root["settings"] as System.Collections.IList : null;
                if (arr == null) return null;
                foreach (var o in arr)
                {
                    var d = o as Dictionary<string, object>;
                    if (d == null) continue;
                    var s = new ManifestSetting();
                    s.Key = d.ContainsKey("key") ? Convert.ToString(d["key"]) : "";
                    s.Env = d.ContainsKey("env") ? Convert.ToString(d["env"]) : "";
                    string kind = d.ContainsKey("kind") ? Convert.ToString(d["kind"]) : "string";
                    s.Kind = NormalizeKind(kind);
                    s.Page = d.ContainsKey("page") ? Convert.ToString(d["page"]) : "advanced";
                    s.Label = d.ContainsKey("label") ? Convert.ToString(d["label"]) : "";
                    s.Unit = d.ContainsKey("unit") ? Convert.ToString(d["unit"]) : "";
                    if (d.ContainsKey("default") && d["default"] != null) s.Default = ValueText(d["default"]);
                    if (d.ContainsKey("min") && d["min"] != null) s.Min = ToDouble(d["min"]);
                    if (d.ContainsKey("max") && d["max"] != null) s.Max = ToDouble(d["max"]);
                    if (d.ContainsKey("step") && d["step"] != null) s.Step = ToDouble(d["step"]);
                    var choices = d.ContainsKey("choices") ? d["choices"] as System.Collections.IList : null;
                    if (choices != null)
                        foreach (var c in choices) s.Choices.Add(ValueText(c));
                    if (s.Key.Length == 0 && s.Env.Length == 0) continue;
                    if (s.Key.Length == 0) s.Key = s.Env.Replace("LARP_", "").ToLowerInvariant();
                    m.Settings.Add(s);
                }
                return m;
            }
            catch (Exception ex)
            {
                LastError = "parse ex: " + ex.Message;
                return null;
            }
        }

        public static string NormalizeKind(string kind)
        {
            string k = (kind ?? "").Trim().ToLowerInvariant();
            if (k == "bool" || k == "boolean") return "bool";
            if (k == "int" || k == "integer") return "int";
            if (k == "float" || k == "double" || k == "number") return "float";
            if (k == "choice" || k == "enum") return "choice";
            return "string";
        }

        public static string ValueText(object v)
        {
            if (v is bool) return (bool)v ? "1" : "0";
            if (v is double || v is float) return Convert.ToDouble(v, CultureInfo.InvariantCulture).ToString("0.######", CultureInfo.InvariantCulture);
            if (v is int || v is long) return Convert.ToString(v, CultureInfo.InvariantCulture);
            return Convert.ToString(v, CultureInfo.InvariantCulture) ?? "";
        }

        static double? ToDouble(object v)
        {
            try
            {
                if (v is double) return (double)v;
                if (v is int) return (int)v;
                if (v is long) return (long)v;
                string s = Convert.ToString(v, CultureInfo.InvariantCulture);
                double d;
                if (double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out d)) return d;
            }
            catch { }
            return null;
        }
    }
}
