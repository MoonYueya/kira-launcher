using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Net;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using Path = System.IO.Path;

namespace Kira
{
// "Download larp build" dialog: lists larpcity/larp GitHub releases for the
// selected vendor and installs FULL/UPDATE zips into the Larp folder.
class BuildDownloaderWindow : Window
{
    public class RelAsset
    {
        public string Name { get; set; }
        public string Url { get; set; }
        public long Size { get; set; }
        public bool Full { get; set; }
    }

    public class Rel
    {
        public string Tag { get; set; }
        public string Name { get; set; }
        public string Published { get; set; }
        public bool Prerelease { get; set; }
        public List<RelAsset> Assets { get; set; }
    }

    static readonly string[] Sources = new string[] { "MoonYueya/kira-launcher", "MoonYueya/larp", "larpcity/larp" };
    static readonly string[] SourceLabels = new string[] { "KIRA", "MoonYueya", "LarpCity" };

    readonly LauncherCore _core;
    readonly Action _onInstalled;
    List<Rel> _releases;
    bool _loading;
    bool _reloadPending;
    string _vendor = "nvidia";
    string _source = "MoonYueya/kira-launcher";

    StackPanel _rows;
    TextBlock _status;
    TextBlock _current;
    ProgressBar _bar;
    Border _nvBtn, _amdBtn, _arcBtn;
    Border _preBox;
    TextBlock _preMark;
    TextBlock _sourcePill;
    bool _includePre;
    WebClient _wc;
    bool _busy;

    static readonly Brush Bg = new SolidColorBrush(Color.FromRgb(0x12, 0x0C, 0x1D));
    static readonly Brush Card = new SolidColorBrush(Color.FromRgb(0x17, 0x10, 0x22));
    static readonly Brush RowHover = new SolidColorBrush(Color.FromRgb(0x1E, 0x15, 0x30));
    static readonly Brush Ink = new SolidColorBrush(Color.FromRgb(0xF7, 0xEC, 0xDF));
    static readonly Brush Mute = new SolidColorBrush(Color.FromRgb(0xB9, 0xA3, 0xB9));
    static readonly Brush Faint = new SolidColorBrush(Color.FromRgb(0x8E, 0x7A, 0x9E));
    static readonly Brush Gold = new SolidColorBrush(Color.FromRgb(0xD9, 0xB9, 0x8C));
    static readonly Brush Accent = new SolidColorBrush(Color.FromRgb(0xFF, 0x4D, 0x74));
    static readonly Brush Hair = new SolidColorBrush(Color.FromArgb(0x30, 0xFF, 0xFF, 0xFF));
    static readonly Brush Line = new SolidColorBrush(Color.FromRgb(0x2E, 0x21, 0x48));
    static readonly Brush LineSoft = new SolidColorBrush(Color.FromRgb(0x3A, 0x2A, 0x55));
    FontFamily _displayFont;
    FontFamily _condFont;

    static LinearGradientBrush Grad()
    {
        var g = new LinearGradientBrush();
        g.StartPoint = new Point(0, 0);
        g.EndPoint = new Point(1, 1);
        g.GradientStops.Add(new GradientStop(Color.FromRgb(0xFF, 0x2D, 0x78), 0));
        g.GradientStops.Add(new GradientStop(Color.FromRgb(0xFF, 0x9E, 0x3D), 1));
        return g;
    }

    static FontFamily LoadFont(string dir, string family)
    {
        try { return new FontFamily(new Uri(dir + "\\", UriKind.Absolute), "./#" + family); }
        catch { return new FontFamily("Microsoft YaHei UI"); }
    }

    public BuildDownloaderWindow(Window owner, LauncherCore core, Action onInstalled)
    {
        _core = core;
        _onInstalled = onInstalled;
        try
        {
            string s = _core.Store.Config.dlSource;
            if (!string.IsNullOrEmpty(s) && Array.IndexOf(Sources, s) >= 0) _source = s;
        }
        catch { }
        Owner = owner;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        WindowStyle = WindowStyle.None;
        AllowsTransparency = true;
        Background = Brushes.Transparent;
        Width = 920;
        Height = 680;
        FontFamily = new FontFamily("Microsoft YaHei UI");
        try
        {
            _displayFont = LoadFont(_core.FontsDir, "Limelight");
            _condFont = LoadFont(_core.FontsDir, "Bebas Neue");
        }
        catch
        {
            _displayFont = new FontFamily("Microsoft YaHei UI");
            _condFont = new FontFamily("Microsoft YaHei UI");
        }
        BuildUi();
        Loaded += delegate { FetchReleases(); };
    }

    static TextBlock Txt(string text, double size, Brush brush, bool bold)
    {
        return new TextBlock
        {
            Text = text,
            FontSize = size,
            Foreground = brush,
            FontWeight = bold ? FontWeights.SemiBold : FontWeights.Normal,
            VerticalAlignment = VerticalAlignment.Center
        };
    }

    static void HoverBg(Border b, Brush normal, Brush hover)
    {
        b.MouseEnter += delegate { b.Background = hover; };
        b.MouseLeave += delegate { b.Background = normal; };
    }

    Border GhostPill(string text, Action onClick)
    {
        var tb = Txt(text, 11.5, Mute, false);
        var b = new Border
        {
            Background = Brushes.Transparent,
            BorderBrush = Line,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(9),
            Padding = new Thickness(12, 5, 12, 5),
            Margin = new Thickness(8, 0, 0, 0),
            Cursor = Cursors.Hand,
            Child = tb
        };
        HoverBg(b, Brushes.Transparent, new SolidColorBrush(Color.FromArgb(0x26, 0xFF, 0xFF, 0xFF)));
        if (onClick != null) b.MouseLeftButtonUp += delegate { onClick(); };
        return b;
    }

    Border TabPill(string text, Action onClick)
    {
        var tb = Txt(text, 12.5, Mute, false);
        var b = new Border
        {
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(9),
            Padding = new Thickness(14, 5, 14, 5),
            Margin = new Thickness(0, 0, 8, 0),
            Cursor = Cursors.Hand,
            Child = tb
        };
        if (onClick != null) b.MouseLeftButtonUp += delegate { onClick(); };
        return b;
    }

    void BuildUi()
    {
        var shell = new Border
        {
            BorderBrush = Line,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(20)
        };
        var bg = new LinearGradientBrush();
        bg.StartPoint = new Point(0, 0);
        bg.EndPoint = new Point(0, 1);
        bg.GradientStops.Add(new GradientStop(Color.FromRgb(0x17, 0x10, 0x2A), 0));
        bg.GradientStops.Add(new GradientStop(Color.FromRgb(0x0B, 0x07, 0x14), 1));
        shell.Background = bg;

        var root = new Grid();
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        // header: kicker + title + current/source; close on the right
        var head = new Grid { Margin = new Thickness(26, 22, 18, 4), Background = Brushes.Transparent };
        head.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e)
        {
            if (e.LeftButton == MouseButtonState.Pressed && !IsInteractive(e.OriginalSource))
            {
                try { DragMove(); } catch { }
            }
        };
        head.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        head.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var titleStack = new StackPanel();
        var kicker = Txt("L A R P   B U I L D S", 11.5, Gold, false);
        try { kicker.FontFamily = _condFont; } catch { }
        titleStack.Children.Add(kicker);
        var title = Txt(L.T("dl.title"), 26, Ink, false);
        try { title.FontFamily = _displayFont; } catch { }
        title.Margin = new Thickness(0, 6, 0, 0);
        titleStack.Children.Add(title);

        var sub = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 9, 0, 0) };
        _current = Txt("", 11, Mute, false);
        _current.VerticalAlignment = VerticalAlignment.Center;
        sub.Children.Add(_current);
        var sourceBox = new Border
        {
            BorderBrush = Line,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(8),
            Padding = new Thickness(9, 3, 9, 3),
            Margin = new Thickness(14, 0, 0, 0),
            Cursor = Cursors.Hand,
            VerticalAlignment = VerticalAlignment.Center
        };
        var srcStack = new StackPanel { Orientation = Orientation.Horizontal };
        srcStack.Children.Add(new Ellipse { Width = 6, Height = 6, Fill = Grad(), VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 7, 0) });
        _sourcePill = Txt("", 10.8, Mute, false);
        srcStack.Children.Add(_sourcePill);
        sourceBox.Child = srcStack;
        HoverBg(sourceBox, Brushes.Transparent, new SolidColorBrush(Color.FromArgb(0x26, 0xFF, 0xFF, 0xFF)));
        sourceBox.MouseLeftButtonUp += delegate { CycleSource(); };
        sub.Children.Add(sourceBox);
        titleStack.Children.Add(sub);
        head.Children.Add(titleStack);

        var close = GhostPill("✕", delegate { Close(); });
        close.HorizontalAlignment = HorizontalAlignment.Right;
        close.VerticalAlignment = VerticalAlignment.Top;
        close.Padding = new Thickness(13, 5, 13, 5);
        Grid.SetColumn(close, 1);
        head.Children.Add(close);
        Grid.SetRow(head, 0);
        root.Children.Add(head);

        // toolbar: vendor tabs left; pre-release + refresh right
        var bar = new Grid { Margin = new Thickness(26, 16, 18, 10) };
        bar.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        bar.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var tabs = new StackPanel { Orientation = Orientation.Horizontal };
        _nvBtn = TabPill("NVIDIA", delegate { SetVendor("nvidia"); });
        _amdBtn = TabPill("AMD", delegate { SetVendor("amd"); });
        _arcBtn = TabPill("Intel Arc", delegate { SetVendor("arc"); });
        tabs.Children.Add(_nvBtn);
        tabs.Children.Add(_amdBtn);
        tabs.Children.Add(_arcBtn);
        bar.Children.Add(tabs);

        var barRight = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        _preBox = new Border
        {
            Background = Brushes.Transparent,
            BorderBrush = Line,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(9),
            Padding = new Thickness(10, 4, 12, 4),
            Cursor = Cursors.Hand
        };
        var preStack = new StackPanel { Orientation = Orientation.Horizontal };
        _preMark = Txt("☐", 12, Mute, false);
        _preMark.Margin = new Thickness(0, 0, 6, 0);
        preStack.Children.Add(_preMark);
        preStack.Children.Add(Txt(L.T("dl.pre"), 11, Mute, false));
        _preBox.Child = preStack;
        HoverBg(_preBox, Brushes.Transparent, new SolidColorBrush(Color.FromArgb(0x26, 0xFF, 0xFF, 0xFF)));
        _preBox.MouseLeftButtonUp += delegate
        {
            _includePre = !_includePre;
            _preMark.Text = _includePre ? "☑" : "☐";
            _preMark.Foreground = _includePre ? Accent : Mute;
            RenderRows();
        };
        barRight.Children.Add(_preBox);
        barRight.Children.Add(GhostPill(L.T("dl.refresh"), delegate { FetchReleases(); }));
        Grid.SetColumn(barRight, 1);
        bar.Children.Add(barRight);
        Grid.SetRow(bar, 1);
        root.Children.Add(bar);

        // list
        var scroll = new ScrollViewer
        {
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            Margin = new Thickness(18, 2, 18, 0)
        };
        _rows = new StackPanel();
        scroll.Content = _rows;
        Grid.SetRow(scroll, 2);
        root.Children.Add(scroll);

        // footer
        var foot = new StackPanel { Margin = new Thickness(26, 10, 26, 18) };
        _status = Txt(L.T("dl.loading"), 11.5, Mute, false);
        _status.Margin = new Thickness(0, 0, 0, 7);
        foot.Children.Add(_status);
        _bar = new ProgressBar
        {
            Height = 6,
            Minimum = 0,
            Maximum = 100,
            Foreground = Grad(),
            Background = new SolidColorBrush(Color.FromRgb(0x24, 0x1A, 0x39)),
            BorderThickness = new Thickness(0)
        };
        foot.Children.Add(_bar);
        Grid.SetRow(foot, 3);
        root.Children.Add(foot);

        shell.Child = root;
        Content = shell;
        UpdateCurrent();
        UpdateVendorButtons();
        UpdateSourcePill();
    }

    static bool IsInteractive(object src)
    {
        var d = src as DependencyObject;
        int guard = 0;
        while (d != null && guard++ < 64)
        {
            var fe = d as FrameworkElement;
            if (fe != null && fe.Cursor == Cursors.Hand) return true;
            if (d is System.Windows.Controls.Primitives.ButtonBase) return true;
            try { d = VisualTreeHelper.GetParent(d); } catch { return false; }
        }
        return false;
    }

    void CycleSource()
    {
        int idx = Array.IndexOf(Sources, _source);
        idx = (idx + 1) % Sources.Length;
        _source = Sources[idx];
        try
        {
            _core.Store.Config.dlSource = _source;
            _core.Store.Save();
        }
        catch { }
        UpdateSourcePill();
        FetchReleases();
    }

    void UpdateSourcePill()
    {
        if (_sourcePill == null) return;
        int i = Array.IndexOf(Sources, _source);
        string label = i >= 0 ? SourceLabels[i] : _source;
        _sourcePill.Text = L.F("dl.source", label);
    }

    // Offscreen render for layout verification (no window is shown).
    public void RenderForShot(string path)
    {
        if (_releases == null)
        {
            _releases = new List<Rel>();
            var a = new Rel
            {
                Tag = "v1.3.0",
                Name = "LarpCity v1.3.0 - NVIDIA, AMD and Linux",
                Published = "2026-12-09T01:12:27Z",
                Prerelease = false,
                Assets = new List<RelAsset>()
            };
            a.Assets.Add(new RelAsset { Name = "larp-v1.3.0-windows-FULL.zip", Url = "https://example.invalid/a", Size = 132992512, Full = true });
            a.Assets.Add(new RelAsset { Name = "larp-v1.3.0-windows-UPDATE.zip", Url = "https://example.invalid/b", Size = 17720811, Full = false });
            _releases.Add(a);
            var b = new Rel
            {
                Tag = "v1.3.1-rc.1",
                Name = "LarpCity v1.3.1-rc.1 - Windows NVIDIA [Test]",
                Published = "2026-12-09T11:00:03Z",
                Prerelease = true,
                Assets = new List<RelAsset>()
            };
            b.Assets.Add(new RelAsset { Name = "larp-v1.3.1-rc.1-windows-FULL.zip", Url = "https://example.invalid/c", Size = 133000000, Full = true });
            b.Assets.Add(new RelAsset { Name = "larp-v1.3.1-rc.1-windows-UPDATE.zip", Url = "https://example.invalid/d", Size = 17700000, Full = false });
            _releases.Add(b);
            _includePre = true;
            _preMark.Text = "☑";
            _preMark.Foreground = Accent;
            RenderRows();
        }
        var root = (FrameworkElement)Content;
        root.Measure(new Size(Width, Height));
        root.Arrange(new Rect(0, 0, Width, Height));
        root.UpdateLayout();
        var rtb = new RenderTargetBitmap((int)(Width * 1.5), (int)(Height * 1.5), 144, 144, PixelFormats.Pbgra32);
        rtb.Render(root);
        var enc = new PngBitmapEncoder();
        enc.Frames.Add(BitmapFrame.Create(rtb));
        using (var fs = File.Create(path)) enc.Save(fs);
    }

    void UpdateCurrent()
    {
        string v = "";
        try
        {
            string p = Path.Combine(_core.LarpDir, "BUILD.txt");
            if (File.Exists(p))
            {
                string first = File.ReadAllLines(p)[0];
                var m = System.Text.RegularExpressions.Regex.Match(first, @"v\d+(\.\d+)+");
                if (m.Success) v = m.Value;
            }
        }
        catch { }
        _current.Text = L.F("dl.current", v.Length > 0 ? v : "—");
    }

    void UpdateVendorButtons()
    {
        Border[] all = new Border[] { _nvBtn, _amdBtn, _arcBtn };
        string[] ids = new string[] { "nvidia", "amd", "arc" };
        for (int i = 0; i < all.Length; i++)
            ApplyTab(all[i], ids[i] == _vendor);
    }

    void ApplyTab(Border b, bool on)
    {
        var tb = b.Child as TextBlock;
        if (on)
        {
            b.Background = Grad();
            b.BorderBrush = Brushes.Transparent;
            if (tb != null) { tb.Foreground = Brushes.White; tb.FontWeight = FontWeights.SemiBold; }
            b.Effect = new DropShadowEffect
            {
                Color = Color.FromArgb(0xFF, 0xFF, 0x2D, 0x78),
                BlurRadius = 18,
                ShadowDepth = 0,
                Opacity = 0.55
            };
        }
        else
        {
            b.Background = Brushes.Transparent;
            b.BorderBrush = Line;
            if (tb != null) { tb.Foreground = Mute; tb.FontWeight = FontWeights.Normal; }
            b.Effect = null;
        }
    }

    void SetVendor(string v)
    {
        _vendor = v;
        UpdateVendorButtons();
        RenderRows();
    }

    void FetchReleases()
    {
        if (_busy) return;
        if (_loading) { _reloadPending = true; return; }
        _loading = true;
        _status.Text = L.T("dl.loading");
        _bar.IsIndeterminate = true;
        Task.Run(delegate
        {
            string json = null;
            string err = null;
            try
            {
                try { ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12; } catch { }
                var req = (HttpWebRequest)WebRequest.Create("https://api.github.com/repos/" + _source + "/releases?per_page=30");
                req.UserAgent = "Kira-Launcher";
                req.Accept = "application/vnd.github+json";
                req.Timeout = 20000;
                using (var resp = req.GetResponse())
                using (var s = resp.GetResponseStream())
                using (var r = new StreamReader(s))
                    json = r.ReadToEnd();
            }
            catch (Exception ex) { err = ex.Message; }
            Dispatcher.BeginInvoke(new Action(delegate
            {
                _loading = false;
                _bar.IsIndeterminate = false;
                if (_reloadPending)
                {
                    _reloadPending = false;
                    FetchReleases();
                    return;
                }
                if (err != null)
                {
                    _status.Text = L.F("dl.fail", err);
                    return;
                }
                ParseReleases(json);
            }));
        });
    }

    void ParseReleases(string json)
    {
        var list = new List<Rel>();
        try
        {
            var ser = new JavaScriptSerializer();
            ser.MaxJsonLength = 8 * 1024 * 1024;
            var arr = ser.Deserialize<List<Dictionary<string, object>>>(json);
            if (arr != null)
            {
                foreach (var o in arr)
                {
                    var rel = new Rel();
                    rel.Tag = o.ContainsKey("tag_name") ? Convert.ToString(o["tag_name"]) : "";
                    rel.Name = o.ContainsKey("name") ? Convert.ToString(o["name"]) : "";
                    rel.Published = o.ContainsKey("published_at") ? Convert.ToString(o["published_at"]) : "";
                    rel.Prerelease = o.ContainsKey("prerelease") && Convert.ToBoolean(o["prerelease"]);
                    rel.Assets = new List<RelAsset>();
                    var assets = o.ContainsKey("assets") ? o["assets"] as System.Collections.IList : null;
                    if (assets != null)
                    {
                        foreach (var ao in assets)
                        {
                            var ad = ao as Dictionary<string, object>;
                            if (ad == null) continue;
                            var a = new RelAsset();
                            a.Name = ad.ContainsKey("name") ? Convert.ToString(ad["name"]) : "";
                            a.Url = ad.ContainsKey("browser_download_url") ? Convert.ToString(ad["browser_download_url"]) : "";
                            a.Size = ad.ContainsKey("size") ? Convert.ToInt64(ad["size"]) : 0;
                            if (a.Name.EndsWith(".zip", StringComparison.OrdinalIgnoreCase))
                            {
                                if (a.Name.IndexOf("FULL", StringComparison.OrdinalIgnoreCase) >= 0)
                                {
                                    a.Full = true;
                                    rel.Assets.Add(a);
                                }
                                else if (a.Name.IndexOf("UPDATE", StringComparison.OrdinalIgnoreCase) >= 0)
                                {
                                    a.Full = false;
                                    rel.Assets.Add(a);
                                }
                            }
                        }
                    }
                    if (rel.Assets.Count > 0) list.Add(rel);
                }
            }
        }
        catch (Exception ex)
        {
            _status.Text = L.F("dl.fail", ex.Message);
            return;
        }
        _releases = list;
        RenderRows();
    }

    bool AssetMatchesVendor(RelAsset a)
    {
        string n = a.Name.ToLowerInvariant();
        if (n.IndexOf("linux", StringComparison.Ordinal) >= 0) return false;
        if (n.IndexOf("windows", StringComparison.Ordinal) < 0) return false;
        bool amd = n.IndexOf("amd", StringComparison.Ordinal) >= 0;
        bool arc = n.IndexOf("arc", StringComparison.Ordinal) >= 0;
        if (_vendor == "amd") return amd;
        if (_vendor == "arc") return arc;
        return !amd && !arc;
    }

    void RenderRows()
    {
        if (_rows == null) return;
        _rows.Children.Clear();
        if (_releases == null) return;
        int shown = 0;
        bool latestAssigned = false;
        foreach (var rel in _releases)
        {
            if (rel.Prerelease && !_includePre) continue;
            RelAsset full = null, upd = null;
            foreach (var a in rel.Assets)
            {
                if (!AssetMatchesVendor(a)) continue;
                if (a.Full) full = a; else upd = a;
            }
            if (full == null && upd == null) continue;
            bool isLatest = !rel.Prerelease && !latestAssigned;
            if (isLatest) latestAssigned = true;
            _rows.Children.Add(BuildRow(rel, full, upd, isLatest));
            shown++;
        }
        if (shown == 0)
        {
            var empty = Txt(L.T("dl.empty"), 12, Mute, false);
            empty.Margin = new Thickness(8, 12, 8, 8);
            _rows.Children.Add(empty);
        }
        if (_status.Text == L.T("dl.loading")) _status.Text = "";
    }

    FrameworkElement BuildRow(Rel rel, RelAsset full, RelAsset upd, bool isLatest)
    {
        var row = new Border
        {
            Background = Card,
            BorderBrush = Line,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(14),
            Padding = new Thickness(16, 12, 14, 12),
            Margin = new Thickness(0, 0, 0, 8)
        };
        HoverBg(row, Card, RowHover);
        var grid = new Grid();
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var left = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        var tagLine = new StackPanel { Orientation = Orientation.Horizontal };
        var tagTb = Txt(rel.Tag, 16, Ink, false);
        try { tagTb.FontFamily = _condFont; } catch { }
        tagLine.Children.Add(tagTb);
        if (isLatest)
        {
            var lb = new Border
            {
                Background = Grad(),
                CornerRadius = new CornerRadius(6),
                Padding = new Thickness(7, 1, 7, 1),
                Margin = new Thickness(9, 0, 0, 0),
                VerticalAlignment = VerticalAlignment.Center
            };
            lb.Child = Txt(L.T("dl.latest"), 9.5, Brushes.White, true);
            tagLine.Children.Add(lb);
        }
        if (rel.Prerelease)
        {
            var rcColor = Color.FromRgb(0xFF, 0xB3, 0x4D);
            var badge = new Border
            {
                Background = Brushes.Transparent,
                BorderBrush = new SolidColorBrush(Color.FromArgb(0x80, 0xFF, 0xB3, 0x4D)),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(6),
                Padding = new Thickness(6, 1, 6, 1),
                Margin = new Thickness(8, 0, 0, 0),
                VerticalAlignment = VerticalAlignment.Center
            };
            badge.Child = Txt("RC", 9.5, new SolidColorBrush(rcColor), true);
            tagLine.Children.Add(badge);
        }
        left.Children.Add(tagLine);
        string when = rel.Published;
        try { when = DateTime.Parse(rel.Published).ToLocalTime().ToString("yyyy-MM-dd HH:mm"); } catch { }
        var name = Txt(rel.Name, 10.8, Mute, false);
        name.Margin = new Thickness(0, 4, 0, 0);
        name.TextTrimming = TextTrimming.CharacterEllipsis;
        left.Children.Add(name);
        var date = Txt(when, 10.2, Faint, false);
        date.Margin = new Thickness(0, 2, 0, 0);
        left.Children.Add(date);

        var right = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        if (full != null) right.Children.Add(AssetButton(rel, full, L.T("dl.full"), false));
        if (upd != null) right.Children.Add(AssetButton(rel, upd, L.T("dl.update"), true));

        grid.Children.Add(left);
        Grid.SetColumn(right, 1);
        grid.Children.Add(right);
        row.Child = grid;
        return row;
    }

    Border AssetButton(Rel rel, RelAsset a, string label, bool primary)
    {
        var tb = Txt(label + " · " + FmtSize(a.Size), 11.5, primary ? Brushes.White : Ink, primary);
        var b = new Border
        {
            CornerRadius = new CornerRadius(9),
            Padding = new Thickness(14, 7, 14, 7),
            Margin = new Thickness(10, 0, 0, 0),
            Cursor = Cursors.Hand,
            Child = tb
        };
        if (primary)
        {
            b.Background = Grad();
            b.BorderThickness = new Thickness(0);
            b.Effect = new DropShadowEffect
            {
                Color = Color.FromArgb(0xFF, 0xFF, 0x2D, 0x78),
                BlurRadius = 16,
                ShadowDepth = 0,
                Opacity = 0.45
            };
            b.MouseEnter += delegate { b.Opacity = 0.88; };
            b.MouseLeave += delegate { b.Opacity = 1.0; };
        }
        else
        {
            b.Background = Brushes.Transparent;
            b.BorderBrush = LineSoft;
            b.BorderThickness = new Thickness(1);
            HoverBg(b, Brushes.Transparent, RowHover);
            b.MouseEnter += delegate { b.BorderBrush = Accent; };
            b.MouseLeave += delegate { b.BorderBrush = LineSoft; };
        }
        b.MouseLeftButtonUp += delegate { StartDownload(rel, a, primary ? L.T("dl.update") : L.T("dl.full")); };
        return b;
    }

    static string FmtSize(long bytes)
    {
        if (bytes >= 1024L * 1024 * 1024) return (bytes / (1024.0 * 1024 * 1024)).ToString("0.0") + " GB";
        return (bytes / (1024.0 * 1024)).ToString("0") + " MB";
    }

    void StartDownload(Rel rel, RelAsset a, string kind)
    {
        if (_busy) return;
        if (_core.FindRunningLarp() != null)
        {
            MessageBox.Show(this, L.T("dl.needStop"), L.T("dl.title"), MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }
        string question = File.Exists(_core.LarpExe)
            ? L.F("dl.confirmOverwrite", rel.Tag, kind)
            : L.F("dl.confirmInstall", rel.Tag, kind);
        if (MessageBox.Show(this, question, L.T("dl.title"), MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes)
            return;
        _busy = true;
        string safeTag = System.Text.RegularExpressions.Regex.Replace(rel.Tag != null ? rel.Tag : "", "[^A-Za-z0-9._-]", "_");
        string zip = Path.Combine(Path.GetTempPath(), "kira-larp-" + safeTag + "-" + (a.Full ? "full" : "update") + ".zip");
        try { if (File.Exists(zip)) File.Delete(zip); } catch { }
        _status.Text = L.F("dl.downloading", rel.Tag + " · " + kind);
        _bar.Value = 0;
        _wc = new WebClient();
        _wc.Headers[HttpRequestHeader.UserAgent] = "Kira-Launcher";
        _wc.DownloadProgressChanged += delegate(object s, DownloadProgressChangedEventArgs e)
        {
            _bar.Value = e.ProgressPercentage;
            _status.Text = L.F("dl.downloading", rel.Tag + " · " + kind) + "  " + e.ProgressPercentage + "%  ·  " + FmtSize(e.BytesReceived) + " / " + FmtSize(e.TotalBytesToReceive);
        };
        _wc.DownloadFileCompleted += delegate(object s, System.ComponentModel.AsyncCompletedEventArgs e)
        {
            try { _wc.Dispose(); } catch { }
            if (e.Error != null)
            {
                _busy = false;
                try { File.Delete(zip); } catch { }
                _status.Text = L.F("dl.fail", e.Error.Message);
                return;
            }
            _bar.Value = 100;
            _status.Text = L.T("dl.installing");
            Task.Run(delegate
            {
                string err = null;
                try { Install(zip); }
                catch (Exception ex) { err = ex.Message; }
                Dispatcher.BeginInvoke(new Action(delegate
                {
                    _busy = false;
                    try { File.Delete(zip); } catch { }
                    if (err != null)
                    {
                        _status.Text = L.F("dl.fail", err);
                        return;
                    }
                    _status.Text = L.F("dl.done", rel.Tag);
                    UpdateCurrent();
                    if (_onInstalled != null) { try { _onInstalled(); } catch { } }
                    MessageBox.Show(this, L.F("dl.done", rel.Tag), L.T("dl.title"), MessageBoxButton.OK, MessageBoxImage.Information);
                }));
            });
        };
        try
        {
            _wc.DownloadFileAsync(new Uri(a.Url), zip);
        }
        catch (Exception ex)
        {
            _busy = false;
            _status.Text = L.F("dl.fail", ex.Message);
        }
    }

    void Install(string zipPath)
    {
        // Zip root is expected to contain the Larp folder (bin\..., data\ untouched).
        // Find the prefix above bin\larp.exe so any top-folder name works.
        string prefix = "";
        bool zipRootIsBin = false;
        using (var zip = ZipFile.OpenRead(zipPath))
        {
            bool foundBin = false;
            foreach (var e in zip.Entries)
            {
                string n = e.FullName.Replace('\\', '/');
                if (n.EndsWith("bin/larp.exe", StringComparison.OrdinalIgnoreCase))
                {
                    prefix = n.Substring(0, n.Length - "bin/larp.exe".Length);
                    foundBin = true;
                    break;
                }
            }
            if (!foundBin)
            {
                // A package whose root is the bin folder itself (bare larp.exe).
                foreach (var e in zip.Entries)
                {
                    string n = e.FullName.Replace('\\', '/');
                    if (n.Equals("larp.exe", StringComparison.OrdinalIgnoreCase))
                    {
                        zipRootIsBin = true;
                        break;
                    }
                }
            }
            string targetDir = zipRootIsBin ? Path.Combine(_core.LarpDir, "bin") : _core.LarpDir;
            // backup current exe
            try
            {
                if (File.Exists(_core.LarpExe))
                    File.Copy(_core.LarpExe, _core.LarpExe + ".bak-update-" + DateTime.Now.ToString("yyyyMMdd-HHmmss"), true);
            }
            catch { }
            foreach (var e in zip.Entries)
            {
                string n = e.FullName.Replace('\\', '/');
                if (n.EndsWith("/")) continue;
                string rel;
                if (prefix.Length > 0)
                {
                    if (!n.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)) continue;
                    rel = n.Substring(prefix.Length);
                }
                else rel = n;
                if (rel.Length == 0) continue;
                if (rel.IndexOf("..", StringComparison.Ordinal) >= 0) continue;
                if (rel[0] == '/' || rel[0] == '\\' || rel.IndexOf(':') >= 0) continue;
                string keep = rel.ToLowerInvariant();
                if (keep.StartsWith("data/") || keep.StartsWith("cache/") || keep.StartsWith("logs/")) continue;
                if (keep == "options.ini" || keep == "game-dir.txt") continue;
                string dest = Path.Combine(targetDir, rel.Replace('/', '\\'));
                Directory.CreateDirectory(Path.GetDirectoryName(dest));
                e.ExtractToFile(dest, true);
            }
        }
        // re-apply the icon to the fresh larp.exe when we have one
        try
        {
            string ico = Path.Combine(_core.AssetsDir, "vi-original.ico");
            if (File.Exists(ico) && File.Exists(_core.LarpExe) && !IconEmbedder.HasIcon(_core.LarpExe))
                IconEmbedder.ApplyIcon(_core.LarpExe, ico);
        }
        catch { }
    }
}
}
