using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Web.Script.Serialization;

namespace Kira
{
    public class ConfigData
    {
        public string language = "auto";
        public string console = "series-x";
        public Dictionary<string, string> settings = new Dictionary<string, string>();
        public string gameHash = "";
        public string gameHashDate = "";
        public bool minimizeOnLaunch = true;
        public bool skipIntro = true;
        public bool nativeInput = true;
        public bool autoFixIcon = true;
        public string dlSource = "MoonYueya/kira-launcher";
        public Dictionary<string, string> autoWritten = new Dictionary<string, string>();
        public double windowW = 1360;
        public double windowH = 860;
    }

    public class OptDef
    {
        public string Value;
        public string LabelKey;
        public OptDef(string value, string labelKey) { Value = value; LabelKey = labelKey; }
    }

    public class SettingDef
    {
        public string Id;
        public string Tab;
        public string Kind;          // combo, toggle, slider, budget, action, text
        public string Env;
        public string Ini;
        public string Default;
        public List<OptDef> Options = new List<OptDef>();
        public string OnValue = "1";
        public string OffValue = "0";
        public double Min;
        public double Max;
        public double Step;
        public bool OmitWhenDefault;
        public string Unit = "";
        public string NumberFormat = "0.##";
        public bool Numeric;
        // Filled from the larp settings manifest: hidden when the current exe
        // no longer advertises the setting; overrides for dynamic settings.
        public bool Hidden;
        public string LabelOverride;
        public string DescOverride;

        public string ValueText(string v)
        {
            if (Kind == "toggle") return v == OnValue ? L.T("opt.on") : L.T("opt.off");
            return v;
        }
    }

    public class SettingsStore
    {
        public readonly string RootDir;
        public readonly string LarpDir;
        public readonly string ConfigPath;
        public readonly string OptionsPath;
        public readonly ConfigData Config;
        public readonly List<SettingDef> Defs;

        readonly Dictionary<string, string> _values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        readonly Dictionary<string, string> _ini = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        public SettingsStore(string rootDir, string larpDir)
        {
            RootDir = rootDir;
            LarpDir = larpDir;
            ConfigPath = Path.Combine(rootDir, "kira.json");
            OptionsPath = Path.Combine(larpDir, "options.ini");
            Defs = CreateDefs();
            Config = LoadConfig();
            _ini = ReadIni(OptionsPath);
            foreach (var d in Defs)
            {
                string v = d.Default;
                string cfgValue;
                if (Config.settings != null && Config.settings.TryGetValue(d.Id, out cfgValue) && cfgValue != null)
                    v = cfgValue;
                if (d.Ini != null)
                {
                    string iniValue;
                    if (_ini.TryGetValue(d.Ini, out iniValue)) v = iniValue;
                }
                if (v == null) v = d.Default;
                _values[d.Id] = v;
            }
        }

        public string Get(string id)
        {
            string v;
            return _values.TryGetValue(id, out v) ? v : "";
        }

        // Raw options.ini value (lowercased) or null when absent; used to tell
        // a value the user edited apart from one the launcher wrote itself.
        public string RawIni(string iniKey)
        {
            string v;
            return _ini.TryGetValue(iniKey, out v) ? v : null;
        }

        public SettingDef Def(string id)
        {
            foreach (var d in Defs) if (d.Id == id) return d;
            return null;
        }

        public void Set(string id, string value)
        {
            _values[id] = value;
        }

        public void ResetTab(string tab)
        {
            foreach (var d in Defs)
                if (d.Tab == tab && d.Kind != "action")
                    _values[d.Id] = d.Default;
        }

        // Reconciles the built-in list with `larp settings --json`:
        //  - known settings: default and choices come from the manifest;
        //  - unknown settings become dynamic entries on the "advanced" page;
        //  - env settings the manifest no longer lists are hidden.
        // Returns true when anything changed (the caller rebuilds the UI).
        public bool ApplyManifest(SettingsManifest manifest)
        {
            if (manifest == null || manifest.Settings.Count == 0) return false;
            bool changed = false;
            var envSeen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var dynamicIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var s in manifest.Settings)
            {
                if (!string.IsNullOrEmpty(s.Env)) envSeen.Add(s.Env);
                SettingDef d = null;
                if (!string.IsNullOrEmpty(s.Env))
                    foreach (var cand in Defs)
                        if (cand.Env != null && string.Equals(cand.Env, s.Env, StringComparison.OrdinalIgnoreCase)) { d = cand; break; }
                if (d == null)
                    foreach (var cand in Defs)
                        if (string.Equals(cand.Id, s.Key, StringComparison.OrdinalIgnoreCase)) { d = cand; break; }

                if (d != null)
                {
                    if (s.Default != null && !string.Equals(d.Default, s.Default, StringComparison.OrdinalIgnoreCase))
                    {
                        d.Default = s.Default;
                        changed = true;
                    }
                    if (s.Kind == "choice" && s.Choices.Count > 0)
                    {
                        var opts = new List<OptDef>();
                        foreach (var c in s.Choices)
                        {
                            OptDef old = null;
                            foreach (var o in d.Options) if (string.Equals(o.Value, c, StringComparison.OrdinalIgnoreCase)) { old = o; break; }
                            opts.Add(old != null ? old : new OptDef(c, c.Length == 0 ? "opt.gameDefault" : c));
                        }
                        bool hadEmpty = false;
                        foreach (var o in d.Options) if (o.Value.Length == 0) hadEmpty = true;
                        bool hasEmpty = false;
                        foreach (var o in opts) if (o.Value.Length == 0) hasEmpty = true;
                        if (hadEmpty && !hasEmpty) opts.Insert(0, new OptDef("", "opt.gameDefault"));
                        if (!OptionsEqual(d.Options, opts))
                        {
                            d.Options = opts;
                            changed = true;
                        }
                    }
                    continue;
                }

                // Unknown to the launcher: render it on the advanced page.
                var nd = new SettingDef();
                nd.Id = UniqueId(s.Key);
                nd.Tab = "advanced";
                nd.Env = string.IsNullOrEmpty(s.Env) ? null : s.Env;
                string label = string.IsNullOrEmpty(s.Label) ? s.Key : L.T(s.Label);
                if (string.IsNullOrEmpty(label) || label == s.Label) label = string.IsNullOrEmpty(s.Key) ? s.Env : s.Key;
                nd.LabelOverride = label;
                nd.DescOverride = L.F("set.dynamic.desc", string.IsNullOrEmpty(s.Env) ? nd.Id : s.Env);
                nd.OmitWhenDefault = true;
                string def = s.Default;
                switch (s.Kind)
                {
                    case "bool":
                        nd.Kind = "toggle";
                        nd.OnValue = "1";
                        nd.OffValue = "0";
                        nd.Default = BoolDefault(def);
                        break;
                    case "choice":
                        nd.Kind = "combo";
                        foreach (var c in s.Choices)
                            nd.Options.Add(new OptDef(c, c.Length == 0 ? "opt.gameDefault" : c));
                        if (nd.Options.Count == 0) nd.Options.Add(new OptDef("", "opt.gameDefault"));
                        nd.Default = def ?? "";
                        break;
                    case "int":
                    case "float":
                        bool isInt = s.Kind == "int";
                        if (s.Min.HasValue && s.Max.HasValue)
                        {
                            nd.Kind = "slider";
                            nd.Min = s.Min.Value;
                            nd.Max = s.Max.Value;
                            nd.Step = s.Step.HasValue ? s.Step.Value : (isInt ? 1 : 0.05);
                            nd.Unit = s.Unit;
                            nd.NumberFormat = isInt ? "0" : "0.##";
                            nd.Default = def ?? s.Min.Value.ToString(isInt ? "0" : "0.###", CultureInfo.InvariantCulture);
                        }
                        else
                        {
                            nd.Kind = "text";
                            nd.Numeric = true;
                            nd.Default = def ?? "";
                        }
                        break;
                    default:
                        nd.Kind = "text";
                        nd.Default = def ?? "";
                        break;
                }
                if (def == null) nd.OmitWhenDefault = false;
                string value = nd.Default ?? "";
                string configured;
                if (Config.settings != null && Config.settings.TryGetValue(nd.Id, out configured) && configured != null)
                    value = configured;
                _values[nd.Id] = value;
                Defs.Add(nd);
                dynamicIds.Add(nd.Id);
                changed = true;
            }

            // Stale: env settings the current exe does not advertise.
            foreach (var d in Defs)
            {
                if (d.Env == null || d.Env.Length == 0) continue;
                if (dynamicIds.Contains(d.Id)) continue;
                bool hide = !envSeen.Contains(d.Env);
                if (d.Hidden != hide) { d.Hidden = hide; changed = true; }
            }
            return changed;
        }

        string UniqueId(string key)
        {
            string id = string.IsNullOrEmpty(key) ? "setting" : key;
            foreach (var d in Defs)
                if (string.Equals(d.Id, id, StringComparison.OrdinalIgnoreCase))
                {
                    int n = 2;
                    while (true)
                    {
                        string cand = id + "_" + n;
                        bool taken = false;
                        foreach (var x in Defs) if (string.Equals(x.Id, cand, StringComparison.OrdinalIgnoreCase)) { taken = true; break; }
                        if (!taken) return cand;
                        n++;
                    }
                }
            return id;
        }

        static bool OptionsEqual(List<OptDef> a, List<OptDef> b)
        {
            if (a.Count != b.Count) return false;
            for (int i = 0; i < a.Count; i++)
            {
                if (!string.Equals(a[i].Value, b[i].Value, StringComparison.OrdinalIgnoreCase)) return false;
                if (!string.Equals(a[i].LabelKey, b[i].LabelKey, StringComparison.OrdinalIgnoreCase)) return false;
            }
            return true;
        }

        static string BoolDefault(string def)
        {
            if (def == null) return "";
            string v = def.Trim().ToLowerInvariant();
            if (v == "1" || v == "true" || v == "on" || v == "yes") return "1";
            if (v == "0" || v == "false" || v == "off" || v == "no") return "0";
            return "";
        }

        public void Save()
        {
            SaveOptionsIni();
            SaveConfig();
        }

        void SaveOptionsIni()
        {
            try
            {
                var lines = new List<string>();
                if (File.Exists(OptionsPath))
                    lines.AddRange(File.ReadAllLines(OptionsPath, Encoding.UTF8));
                foreach (var d in Defs)
                {
                    if (d.Ini == null) continue;
                    string val = Get(d.Id);
                    if (d.Ini == "frame_rate" && val != "30" && val != "40" && val != "60") val = d.Default;
                    if (d.Ini == "reflex_sleep" && val != "on" && val != "off") val = d.Default;
                    if (d.Ini == "hit_distance" && val != "on" && val != "off") val = d.Default;
                    if (d.Ini == "upscaler" && val != "default" && val != "off" && val != "dlss" && val != "fsr" && val != "dittosr" && val != "dlss-rr") val = d.Default;
                    if (d.Ini == "stream_budget")
                    {
                        int n;
                        if (val != "default" && (!int.TryParse(val, out n) || n < 1)) val = "default";
                    }
                    bool found = false;
                    for (int i = 0; i < lines.Count; i++)
                    {
                        string t = lines[i].Trim();
                        if (t.Length == 0 || t.StartsWith(";") || t.StartsWith("#")) continue;
                        int eq = t.IndexOf('=');
                        if (eq <= 0) continue;
                        if (t.Substring(0, eq).Trim().Equals(d.Ini, StringComparison.OrdinalIgnoreCase))
                        {
                            lines[i] = d.Ini + " = " + val;
                            found = true;
                            break;
                        }
                    }
                    if (!found) { lines.Add(""); lines.Add(d.Ini + " = " + val); }
                }
                File.WriteAllLines(OptionsPath, lines.ToArray(), new UTF8Encoding(true));
            }
            catch { }
        }

        void SaveConfig()
        {
            try
            {
                var sb = new StringBuilder();
                sb.Append("{\r\n");
                sb.Append("  \"language\": ").Append(J(Config.language)).Append(",\r\n");
                sb.Append("  \"console\": ").Append(J(Config.console)).Append(",\r\n");
                sb.Append("  \"minimizeOnLaunch\": ").Append(Config.minimizeOnLaunch ? "true" : "false").Append(",\r\n");
                sb.Append("  \"skipIntro\": ").Append(Config.skipIntro ? "true" : "false").Append(",\r\n");
                sb.Append("  \"nativeInput\": ").Append(Config.nativeInput ? "true" : "false").Append(",\r\n");
                sb.Append("  \"autoFixIcon\": ").Append(Config.autoFixIcon ? "true" : "false").Append(",\r\n");
                sb.Append("  \"gameHash\": ").Append(J(Config.gameHash)).Append(",\r\n");
                sb.Append("  \"gameHashDate\": ").Append(J(Config.gameHashDate)).Append(",\r\n");
                sb.Append("  \"windowW\": ").Append(Config.windowW.ToString("0", CultureInfo.InvariantCulture)).Append(",\r\n");
                sb.Append("  \"windowH\": ").Append(Config.windowH.ToString("0", CultureInfo.InvariantCulture)).Append(",\r\n");
                sb.Append("  \"settings\": {\r\n");
                var keys = new List<string>(_values.Keys);
                keys.Sort(StringComparer.OrdinalIgnoreCase);
                for (int i = 0; i < keys.Count; i++)
                {
                    var d = Def(keys[i]);
                    if (d != null && d.Ini != null) continue; // options.ini is the source of truth for these
                    sb.Append("    ").Append(J(keys[i])).Append(": ").Append(J(_values[keys[i]]));
                    if (i < keys.Count - 1) sb.Append(',');
                    sb.Append("\r\n");
                }
                sb.Append("  },\r\n");
                sb.Append("  \"autoWritten\": {\r\n");
                if (Config.autoWritten != null && Config.autoWritten.Count > 0)
                {
                    var ak = new List<string>(Config.autoWritten.Keys);
                    ak.Sort(StringComparer.OrdinalIgnoreCase);
                    for (int i = 0; i < ak.Count; i++)
                    {
                        sb.Append("    ").Append(J(ak[i])).Append(": ").Append(J(Config.autoWritten[ak[i]]));
                        if (i < ak.Count - 1) sb.Append(',');
                        sb.Append("\r\n");
                    }
                }
                sb.Append("  }\r\n");
                sb.Append("}\r\n");
                File.WriteAllText(ConfigPath, sb.ToString(), new UTF8Encoding(false));
            }
            catch { }
        }

        static string J(string s)
        {
            if (s == null) return "null";
            var sb = new StringBuilder("\"");
            foreach (char c in s)
            {
                switch (c)
                {
                    case '\\': sb.Append("\\\\"); break;
                    case '"': sb.Append("\\\""); break;
                    case '\r': sb.Append("\\r"); break;
                    case '\n': sb.Append("\\n"); break;
                    case '\t': sb.Append("\\t"); break;
                    default:
                        if (c < 32) sb.Append("\\u").Append(((int)c).ToString("x4"));
                        else sb.Append(c);
                        break;
                }
            }
            sb.Append('"');
            return sb.ToString();
        }

        static ConfigData LoadConfigFile(string path)
        {
            try
            {
                if (!File.Exists(path)) return new ConfigData();
                var ser = new JavaScriptSerializer();
                var cfg = ser.Deserialize<ConfigData>(File.ReadAllText(path, Encoding.UTF8));
                if (cfg == null) return new ConfigData();
                if (cfg.settings == null) cfg.settings = new Dictionary<string, string>();
                return cfg;
            }
            catch { return new ConfigData(); }
        }

        ConfigData LoadConfig() { return LoadConfigFile(ConfigPath); }

        static Dictionary<string, string> ReadIni(string path)
        {
            var d = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            try
            {
                if (!File.Exists(path)) return d;
                foreach (var raw in File.ReadAllLines(path, Encoding.UTF8))
                {
                    string line = raw;
                    int semi = line.IndexOf(';'); if (semi >= 0) line = line.Substring(0, semi);
                    int hash = line.IndexOf('#'); if (hash >= 0) line = line.Substring(0, hash);
                    line = line.Trim();
                    if (line.Length == 0) continue;
                    int eq = line.IndexOf('=');
                    if (eq <= 0) continue;
                    d[line.Substring(0, eq).Trim().ToLowerInvariant()] = line.Substring(eq + 1).Trim().ToLowerInvariant();
                }
            }
            catch { }
            return d;
        }

        public static List<SettingDef> CreateDefs()
        {
            var list = new List<SettingDef>();
            list.Add(Combo("auto_tune", "general", null, null, "auto",
                O("auto", "opt.autotune.auto"), O("30", "opt.autotune.30"), O("40", "opt.autotune.40")));
            list.Add(Combo("frame_rate", "general", null, "frame_rate", "30",
                O("30", "opt.fps30"), O("40", "opt.fps40"), O("60", "opt.fps60")));
            list.Add(new SettingDef { Id = "stream_budget", Tab = "general", Kind = "budget", Ini = "stream_budget", Default = "default" });
            list.Add(Combo("card_target", "general", "LARP_CARD_TARGET_MB", null, "",
                O("", "opt.cartarget.auto"), O("7000", "7.0 GB"), O("7500", "7.5 GB"), O("8000", "8.0 GB"),
                O("8500", "8.5 GB"), O("9000", "9.0 GB"), O("9500", "9.5 GB")));
            list.Add(new SettingDef { Id = "reflex_sleep", Tab = "general", Kind = "toggle", Ini = "reflex_sleep", Default = "on", OnValue = "on", OffValue = "off" });
            list.Add(Combo("skip_bink", "general", "LARP_SKIP_BINK", null, "0",
                O("0", "opt.bink.keep"), O("1", "opt.bink.once"), O("all", "opt.bink.all")));
            list.Add(Combo("game_language", "general", "LARP_LANGUAGE", null, "auto",
                O("auto", "opt.lang.auto"), O("en", "opt.lang.en"), O("zh-CN", "opt.lang.zhCN"), O("zh-TW", "opt.lang.zhTW"),
                O("de", "opt.lang.de"), O("fr", "opt.lang.fr"), O("es", "opt.lang.es"), O("it", "opt.lang.it"),
                O("pl", "opt.lang.pl"), O("pt-BR", "opt.lang.ptBR"), O("ru", "opt.lang.ru"), O("tr", "opt.lang.tr")));

            list.Add(Combo("display_mode", "display", "LARP_DISPLAY_MODE", null, "borderless",
                O("borderless", "opt.borderless"), O("windowed", "opt.windowed")));
            list.Add(Combo("resolution", "display", "LARP_RESOLUTION", null, "",
                O("", "opt.gameDefault"), O("1920x1080", "opt.res.1080"), O("2560x1440", "opt.res.1440"),
                O("3840x2160", "opt.res.2160"), O("3440x1440", "opt.res.uw"), O("5120x1440", "opt.res.uw2")));
            list.Add(Toggle("hdr", "display", "LARP_HDR", "", "1", ""));
            list.Add(Combo("exposure", "display", "LARP_EXPOSURE", null, "",
                O("", "opt.gameDefault"), O("-1.0", "-1.0"), O("-0.75", "-0.75"), O("-0.5", "-0.5"), O("-0.25", "-0.25"),
                O("0", "0.0"), O("0.25", "+0.25"), O("0.5", "+0.5"), O("0.75", "+0.75"), O("1.0", "+1.0")));
            list.Add(Combo("perf_overlay", "display", "LARP_PERF_OVERLAY", null, "",
                O("", "opt.gameDefault"), O("off", "opt.perf.off"), O("mini", "opt.perf.mini"), O("medium", "opt.perf.medium")));
            list.Add(Toggle("no_tearing", "display", "LARP_NO_TEARING", "1", "1", ""));

            list.Add(Combo("upscaler", "graphics", "LARP_UPSCALER", "upscaler", "default",
                O("default", "opt.gameDefault"), O("off", "opt.up.off"), O("dlss", "opt.up.dlss"), O("fsr", "opt.up.fsr"), O("dittosr", "opt.up.dittosr"), O("dlss-rr", "opt.up.dlssrr")));
            list.Add(new SettingDef { Id = "hit_distance", Tab = "graphics", Kind = "toggle", Ini = "hit_distance", Default = "off", OnValue = "on", OffValue = "off" });
            list.Add(Combo("upscaler_scale", "graphics", "LARP_UPSCALER_SCALE", null, "",
                O("", "opt.gameDefault"), O("native", "opt.scale.native"), O("ultra quality", "opt.scale.ultra"),
                O("quality", "opt.scale.quality"), O("balanced", "opt.scale.balanced"),
                O("performance", "opt.scale.performance"), O("ultra performance", "opt.scale.ultraperf")));
            list.Add(Combo("sharpening", "graphics", "LARP_SHARPENING", null, "",
                O("", "opt.gameDefault"), O("off", "opt.sharp.off"), O("0.25", "0.25"), O("0.5", "0.5"), O("0.75", "0.75"), O("1", "1.0")));
            list.Add(Combo("dlss_preset", "graphics", "LARP_DLSS_PRESET", null, "",
                O("", "opt.preset.auto"), O("K", "K"), O("J", "J"), O("L", "L"), O("N", "N"), O("O", "O"),
                O("A", "A"), O("B", "B"), O("C", "C"), O("D", "D"), O("E", "E"), O("F", "F"), O("G", "G"),
                O("H", "H"), O("I", "I"), O("M", "M（层默认）")));
            list.Add(Combo("frame_generation", "graphics", "LARP_FRAME_GENERATION", null, "off",
                O("off", "opt.fg.off"), O("2x", "2×"), O("3x", "3×"), O("4x", "4×"), O("5x", "5×"), O("6x", "6×")));
            list.Add(Combo("texture_detail", "graphics", "LARP_TEXTURE_DETAIL", null, "",
                O("", "opt.gameDefault"), O("full", "opt.texture.full"), O("1 level down", "opt.texture.one"), O("2 levels down", "opt.texture.two")));
            list.Add(Toggle("stretch", "graphics", "LARP_STRETCH", "0", "1", ""));

            list.Add(Combo("prompts", "input", "LARP_PROMPTS", null, "xbox",
                O("auto", "opt.prompts.auto"), O("xbox", "opt.xbox"), O("playstation", "opt.playstation"), O("keys", "opt.keys")));
            list.Add(Toggle("prompt_icons", "input", "LARP_PROMPT_ICONS", "native", "native", "off"));
            list.Add(new SettingDef { Id = "mouse_sens", Tab = "input", Kind = "slider", Env = "LARP_MOUSE_SENS", Default = "1.0", Min = 0.1, Max = 3, Step = 0.05, OmitWhenDefault = true, Unit = "×", NumberFormat = "0.00" });
            list.Add(new SettingDef { Id = "ads_sens", Tab = "input", Kind = "slider", Env = "LARP_ADS_SENS", Default = "1.0", Min = 0.1, Max = 3, Step = 0.05, OmitWhenDefault = true, Unit = "×", NumberFormat = "0.00" });
            list.Add(new SettingDef { Id = "walk_scale", Tab = "input", Kind = "slider", Env = "LARP_WALK_SCALE", Default = "0.4", Min = 0.1, Max = 1, Step = 0.05, OmitWhenDefault = true, Unit = "×", NumberFormat = "0.00" });
            list.Add(Toggle("invert_y", "input", "LARP_MOUSE_INVERT_Y", "0", "1", ""));
            list.Add(Toggle("wheel_invert", "input", "LARP_WHEEL_SCROLL_INVERT", "", "1", ""));
            list.Add(Toggle("ds_haptics", "input", "LARP_DS_HAPTICS", "", "", "0"));
            list.Add(Combo("ds_lightbar", "input", "LARP_DS_LIGHTBAR", null, "",
                O("", "opt.gameDefault"), O("off", "opt.lightbar.off"), O("blue", "opt.lightbar.blue"),
                O("red", "opt.lightbar.red"), O("amber", "opt.lightbar.amber"),
                O("magenta", "opt.lightbar.magenta"), O("white", "opt.lightbar.white")));
            list.Add(Combo("vehicle_center", "input", "LARP_VEHICLE_AUTO_CENTER", null, "",
                O("", "opt.gameDefault"), O("1", "opt.vehicle.on"), O("auto", "opt.vehicle.smart"), O("0", "opt.vehicle.off")));
            list.Add(Combo("keyboard_driving", "input", "LARP_KEYBOARD_DRIVING", null, "",
                O("", "opt.gameDefault"), O("1", "opt.on"), O("0", "opt.off")));
            list.Add(Toggle("ds_triggers", "input", "LARP_DS_TRIGGERS", "1", "1", "0"));

            list.Add(Combo("preload_threads", "performance", "LARP_PRELOAD_THREADS", null, "",
                O("", "opt.auto"), O("low", "opt.threads.low"), O("medium", "opt.threads.medium"), O("high", "opt.threads.high"), O("max", "opt.threads.max")));
            list.Add(Combo("dstorage_workers", "performance", "LARP_DSTORAGE_WORKERS", null, "",
                O("", "opt.auto"), O("4", "4"), O("6", "6"), O("8", "8"), O("12", "12"), O("16", "16"), O("24", "24")));
            list.Add(Combo("dstorage_staging", "performance", "LARP_DSTORAGE_STAGING_MB", null, "",
                O("", "opt.auto"), O("32", "opt.staging.32"), O("64", "opt.staging.64"), O("128", "opt.staging.128"), O("256", "opt.staging.256")));
            list.Add(new SettingDef { Id = "pipeline_wait", Tab = "performance", Kind = "slider", Env = "LARP_PIPELINE_WAIT_MS", Default = "0", Min = 0, Max = 24, Step = 1, OmitWhenDefault = true, Unit = " ms", NumberFormat = "0" });
            list.Add(new SettingDef { Id = "memcheck_ttl", Tab = "performance", Kind = "slider", Env = "LARP_MEMCHECK_TTL_MS", Default = "1000", Min = 0, Max = 5000, Step = 250, Unit = " ms", NumberFormat = "0" });
            list.Add(Toggle("retire_thread", "performance", "LARP_RETIRE_THREAD", "1", "1", "0"));
            list.Add(Toggle("residency", "performance", "LARP_RESIDENCY_PRIORITY", "0", "1", "0"));
            list.Add(Toggle("copy_merge", "performance", "LARP_COPY_MERGE", "0", "1", "0"));
            list.Add(Toggle("keep_drawn", "performance", "LARP_KEEP_DRAWN_PIPELINES", "1", "1", "0"));

            list.Add(Combo("log_level", "diagnostics", "LARP_LOG", null, "info",
                O("info", "opt.log.info"), O("warn,larp=debug", "opt.log.debug")));
            list.Add(Toggle("card_times", "diagnostics", "LARP_CARD_TIMES", "0", "1", "0"));
            list.Add(Toggle("dred", "diagnostics", "LARP_D3D12_DRED", "1", "1", "0"));
            list.Add(Toggle("frame_ring", "diagnostics", "LARP_FRAME_RING", "0", "1", "0"));
            list.Add(new SettingDef { Id = "diag_preset", Tab = "diagnostics", Kind = "action", Default = "" });
            return list;
        }

        static OptDef O(string value, string label) { return new OptDef(value, label); }

        static SettingDef Combo(string id, string tab, string env, string ini, string def, params OptDef[] opts)
        {
            var d = new SettingDef { Id = id, Tab = tab, Kind = "combo", Env = env, Ini = ini, Default = def };
            d.Options.AddRange(opts);
            return d;
        }

        static SettingDef Toggle(string id, string tab, string env, string def, string on, string off)
        {
            return new SettingDef { Id = id, Tab = tab, Kind = "toggle", Env = env, Default = def, OnValue = on, OffValue = off };
        }
    }
}
