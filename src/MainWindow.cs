using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Shell;
using System.Windows.Threading;
using WinForms = System.Windows.Forms;
using Ellipse = System.Windows.Shapes.Ellipse;
using PathShape = System.Windows.Shapes.Path;

namespace Kira
{
    public class StartOptions
    {
        public bool Shot;
        public string ShotPath = "";
        public string PlanPath = "";
        public string ShotLang = "";
        public string ShotTab = "general";
        public double Width = 1400;
        public double Height = 920;
        public double Scale = 1.5;
    }

    sealed class UiPalette
    {
        public Color Green, Amber, Red, Muted, Dim, Ink;
        public SolidColorBrush BadgeBg, BadgeBorder, Hairline, RowHover, RowSelected, SizeText, CleanFg, LaunchFgIdle, LaunchFgRun, BadgeLabel;
    }

    public class MainWindow : Window
    {
        readonly LauncherCore _core;
        readonly StartOptions _opts;
        string _lang;
        UiPalette _pal;
        FrameworkElement _root;

        // named elements
        Grid TitleBar;
        Button BtnMin, BtnClose, BtnRefresh, BtnAutoFind, BtnBrowse, BtnLaunch, BtnReset, BtnLogs, BtnOpenLarp, BtnCopyCmd;
        RadioButton LangZh, LangEn, ConsoleX, ConsoleS;
        TextBlock HeroKicker, HeroSub, HeroTagline, HeroTagline2, StatusKicker, GameDirLabel, GamePathText, FindStatusText,
            LaunchText, LaunchSub, RunStatus, ElapsedText, ConsoleLabel, SkipIntroLabel, NativeLabel, MinimizeLabel,
            SummaryText, SettingsKicker, SettingsTitle, TabDesc, AutosaveText, SavedText, FooterDisclaimer, FooterBuild,
            ToastText, QuickTipsText;
        StackPanel BadgePanel, TabPanel, SettingsList;
        CheckBox OptSkipIntro, OptNative, OptMinimize;
        Ellipse RunDot;
        PathShape LaunchGlyph;
        Border Toast;
        ScrollViewer SettingsScroll;
        Grid Hero;

        // state
        string _gameDir = "";
        bool _gameFound;
        bool _scanning;
        CancellationTokenSource _scanCts;
        string _gameHash = "";
        int _gameHashState; // 0 none, 1 checking, 2 first, 3 match, 4 changed
        readonly GameManifestService _manifestSvc;
        GameManifestFile _manifest;
        int _manifestState; // 0 none, 1 recorded, 3 verified, 4 changed, 5 checking
        int _manifestPrevState;
        bool _verifyDeep;
        CancellationTokenSource _verifyCts;
        double _manifestPct;
        TextBlock _manifestStatus;
        ProgressBar _manifestBar;
        List<MaintItem> _maintItems;
        Dictionary<string, CheckBox> _maintChecks;
        TextBlock _maintTotalText;
        Button _maintCleanBtn;
        bool _maintBusy;
        int _maintScanGen;
        MaintenanceService _maintSvc;
        MaintItem _maintCache;
        TextBlock _maintCacheSize;
        bool _maintCacheMeasuring;
        bool _running, _external, _starting, _stopping;
        Process _proc;
        int _externalPid;
        DateTime _startedAt = DateTime.MinValue;
        int _lastExitCode = -2;
        string _tab = "general";
        bool _filling, _suppressLang, _buildingTabs;
        DispatcherTimer _uiTimer, _saveTimer, _toastTimer;
        DoubleAnimation _pulse;
        int _tick;
        string _lastFindDir = "";
        bool _shotMode;
        SelfUpdater.UpdateInfo _pendingUpdate;
        bool _selfUpChecking;

        static readonly string[] Tabs = { "general", "display", "graphics", "input", "performance", "diagnostics", "advanced", "maintenance" };

        public MainWindow(LauncherCore core, StartOptions opts)
        {
            _core = core;
            _opts = opts;
            _shotMode = opts.Shot;
            _manifestSvc = new GameManifestService(core.RootDir);
            _lang = ResolveLang(core.Store.Config.language, opts.ShotLang);
            L.Lang = _lang;
            _tab = Array.IndexOf(Tabs, opts.ShotTab) >= 0 ? opts.ShotTab : "general";

            WindowStyle = WindowStyle.None;
            ResizeMode = ResizeMode.CanResize;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            Background = new SolidColorBrush(Color.FromRgb(8, 5, 15));
            const double defaultW = 1360, defaultH = 860, minW = 1080, minH = 740;
            var wa = SystemParameters.WorkArea;
            MinWidth = Math.Min(minW, Math.Max(900, wa.Width - 80));
            MinHeight = Math.Min(minH, Math.Max(660, wa.Height - 80));
            Title = L.T("window.title");
            double w = core.Store.Config.windowW >= MinWidth ? core.Store.Config.windowW : defaultW;
            double h = core.Store.Config.windowH >= MinHeight ? core.Store.Config.windowH : defaultH;
            Width = Math.Min(w, wa.Width - 40);
            Height = Math.Min(h, wa.Height - 40);

            var chrome = new WindowChrome();
            chrome.CaptionHeight = 0;
            chrome.ResizeBorderThickness = new Thickness(6);
            chrome.GlassFrameThickness = new Thickness(0);
            chrome.CornerRadius = new CornerRadius(0);
            chrome.UseAeroCaptionButtons = false;
            WindowChrome.SetWindowChrome(this, chrome);

            BuildUi();
            Wire();
            InitConfigControls();

            var quick = core.QuickFindGame();
            if (quick.Length > 0)
            {
                SetGameDir(quick, false);
                try
                {
                    string saved = core.ReadGameDir();
                    if (!string.Equals(saved, quick, StringComparison.OrdinalIgnoreCase)) core.WriteGameDir(quick);
                }
                catch { }
            }
            InitManifest();

            ApplyLanguage();
            UpdateSummary();
            UpdateLaunchUi();
            if (_shotMode)
            {
                // Offscreen renders never reach OnLoaded; apply the cached
                // manifest so screenshots show the same pages.
                try
                {
                    var cacheMan = SettingsManifestService.LoadCached(_core);
                    if (cacheMan != null && _core.Store.ApplyManifest(cacheMan))
                    {
                        BuildTabs();
                        RefreshTab();
                    }
                }
                catch { }
            }

            SourceInitialized += delegate
            {
                try
                {
                    IntPtr hwnd = new WindowInteropHelper(this).Handle;
                    int dark = 1;
                    DwmSetWindowAttribute(hwnd, 20, ref dark, 4);
                    int round = 2;
                    DwmSetWindowAttribute(hwnd, 33, ref round, 4);
                }
                catch { }
                try
                {
                    var src = PresentationSource.FromVisual(this) as HwndSource;
                    if (src != null) src.AddHook(ResizeHitTest);
                }
                catch { }
            };
            Loaded += OnLoaded;
            Closing += OnClosing;
        }

        static string ResolveLang(string cfg, string forced)
        {
            if (forced == "en" || forced == "zh-CN") return forced;
            if (cfg == "en" || cfg == "zh-CN") return cfg;
            try { return CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "zh" ? "zh-CN" : "en"; }
            catch { return "zh-CN"; }
        }

        static SolidColorBrush Br(int a, int r, int g, int b)
        {
            return new SolidColorBrush(Color.FromArgb((byte)a, (byte)r, (byte)g, (byte)b));
        }

        static UiPalette BuildPalette()
        {
            var p = new UiPalette();
            p.Green = Color.FromRgb(0x6B, 0xE3, 0xA2);
            p.Amber = Color.FromRgb(0xFF, 0xC4, 0x6A);
            p.Red = Color.FromRgb(0xFF, 0x7B, 0x7B);
            p.Muted = Color.FromRgb(0x8E, 0x7C, 0x93);
            p.Dim = Color.FromRgb(0xB9, 0xA6, 0xBA);
            p.Ink = Color.FromRgb(0xF4, 0xE9, 0xDC);
            p.BadgeBg = Br(0x12, 255, 255, 255);
            p.BadgeBorder = Br(0x24, 255, 255, 255);
            p.Hairline = Br(0x16, 255, 255, 255);
            p.RowHover = Br(0x0A, 255, 255, 255);
            p.RowSelected = Br(0x16, 255, 111, 168);
            p.SizeText = new SolidColorBrush(p.Ink);
            p.CleanFg = Br(0xFF, 0xFF, 0xB4, 0xB4);
            p.LaunchFgIdle = Br(0xFF, 0x1B, 0x07, 0x12);
            p.LaunchFgRun = Br(0xFF, 0xFF, 0xF3, 0xE8);
            p.BadgeLabel = new SolidColorBrush(p.Dim);
            return p;
        }
        void InitConfigControls()
        {
            _filling = true;
            ConsoleS.IsChecked = _core.Store.Config.console == "series-s";
            ConsoleX.IsChecked = _core.Store.Config.console != "series-s";
            OptSkipIntro.IsChecked = _core.Store.Config.skipIntro;
            OptNative.IsChecked = _core.Store.Config.nativeInput;
            OptMinimize.IsChecked = _core.Store.Config.minimizeOnLaunch;
            _filling = false;
        }

        void BuildUi()
        {
            string resName = "Ui.xaml";
            string xaml;
            using (var s = Assembly.GetExecutingAssembly().GetManifestResourceStream(resName))
            using (var r = new StreamReader(s, System.Text.Encoding.UTF8))
                xaml = r.ReadToEnd();

            string fontsUri = new Uri(_core.FontsDir + "\\").AbsoluteUri;
            string assetsUri = new Uri(_core.AssetsDir + "\\").AbsoluteUri;
            xaml = xaml.Replace("__DISPLAY_FONT__", fontsUri + "#Limelight");
            xaml = xaml.Replace("__COND_FONT__", fontsUri + "#Bebas Neue");
            xaml = xaml.Replace("__ASSETS__", assetsUri);

            _root = (FrameworkElement)XamlReader.Parse(xaml);
            Content = _root;
            _pal = BuildPalette();

            TitleBar = F<Grid>("TitleBar");
            BtnMin = F<Button>("BtnMin"); BtnClose = F<Button>("BtnClose");
            BtnRefresh = F<Button>("BtnRefresh"); BtnAutoFind = F<Button>("BtnAutoFind"); BtnBrowse = F<Button>("BtnBrowse");
            BtnLaunch = F<Button>("BtnLaunch"); BtnReset = F<Button>("BtnReset"); BtnLogs = F<Button>("BtnLogs"); BtnOpenLarp = F<Button>("BtnOpenLarp"); BtnCopyCmd = F<Button>("BtnCopyCmd");
            LangZh = F<RadioButton>("LangZh"); LangEn = F<RadioButton>("LangEn");
            ConsoleX = F<RadioButton>("ConsoleX"); ConsoleS = F<RadioButton>("ConsoleS");
            HeroKicker = F<TextBlock>("HeroKicker"); HeroSub = F<TextBlock>("HeroSub");
            HeroTagline = F<TextBlock>("HeroTagline"); HeroTagline2 = F<TextBlock>("HeroTagline2");
            StatusKicker = F<TextBlock>("StatusKicker"); GameDirLabel = F<TextBlock>("GameDirLabel");
            GamePathText = F<TextBlock>("GamePathText"); FindStatusText = F<TextBlock>("FindStatusText");
            LaunchText = F<TextBlock>("LaunchText"); LaunchSub = F<TextBlock>("LaunchSub");
            RunStatus = F<TextBlock>("RunStatus"); ElapsedText = F<TextBlock>("ElapsedText");
            RunDot = F<Ellipse>("RunDot");
            LaunchGlyph = F<PathShape>("LaunchGlyph");
            ConsoleLabel = F<TextBlock>("ConsoleLabel"); SkipIntroLabel = F<TextBlock>("SkipIntroLabel");
            NativeLabel = F<TextBlock>("NativeLabel"); MinimizeLabel = F<TextBlock>("MinimizeLabel");
            SummaryText = F<TextBlock>("SummaryText");
            QuickTipsText = F<TextBlock>("QuickTipsText");
            SettingsKicker = F<TextBlock>("SettingsKicker"); SettingsTitle = F<TextBlock>("SettingsTitle");
            TabDesc = F<TextBlock>("TabDesc"); AutosaveText = F<TextBlock>("AutosaveText"); SavedText = F<TextBlock>("SavedText");
            FooterDisclaimer = F<TextBlock>("FooterDisclaimer"); FooterBuild = F<TextBlock>("FooterBuild");
            BadgePanel = F<StackPanel>("BadgePanel"); TabPanel = F<StackPanel>("TabPanel"); SettingsList = F<StackPanel>("SettingsList");
            SettingsScroll = F<ScrollViewer>("SettingsScroll");
            OptSkipIntro = F<CheckBox>("OptSkipIntro"); OptNative = F<CheckBox>("OptNative"); OptMinimize = F<CheckBox>("OptMinimize");
            Toast = F<Border>("Toast"); ToastText = F<TextBlock>("ToastText");
            Hero = F<Grid>("Hero");

            try
            {
                if (File.Exists(Path.Combine(_core.AssetsDir, "vi-original.ico")))
                {
                    var ico = new IconBitmapDecoder(new Uri(Path.Combine(_core.AssetsDir, "vi-original.ico")), BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
                    BitmapFrame best = null;
                    foreach (var f in ico.Frames) if (best == null || f.PixelWidth > best.PixelWidth) best = f;
                    Icon = best;
                }
            }
            catch { }
            ReloadArtwork();
            if (!_shotMode && AssetFetcher.NeedsFetch(_core.AssetsDir))
            {
                AssetFetcher.EnsureAsync(_core.AssetsDir, delegate
                {
                    Dispatcher.BeginInvoke(new Action(ReloadArtwork));
                });
            }
        }

        void ReloadArtwork()
        {
            try
            {
                string dir = _core.AssetsDir;
                var logo = LoadImage(Path.Combine(dir, "vi-trim.png"));
                if (logo != null)
                {
                    var t = _root.FindName("TitleLogo") as Image;
                    if (t != null) t.Source = logo;
                    var hl = _root.FindName("HeroLogo") as Image;
                    if (hl != null) hl.Source = logo;
                    var wm = _root.FindName("Watermark") as Image;
                    if (wm != null) wm.Source = logo;
                }
                var hero = LoadImage(Path.Combine(dir, "hero.jpg"));
                if (hero != null)
                {
                    var bg = _root.FindName("HeroBackdrop") as System.Windows.Shapes.Rectangle;
                    if (bg != null)
                        bg.Fill = new ImageBrush(hero) { Stretch = Stretch.UniformToFill, AlignmentX = AlignmentX.Center, AlignmentY = AlignmentY.Top };
                }
                var cover = LoadImage(Path.Combine(dir, "cover.jpg"));
                if (cover != null)
                {
                    var cv = _root.FindName("CoverArt") as System.Windows.Shapes.Rectangle;
                    if (cv != null)
                        cv.Fill = new ImageBrush(cover) { Stretch = Stretch.UniformToFill };
                }
                if (File.Exists(Path.Combine(dir, "vi-original.ico")))
                {
                    var ico = new IconBitmapDecoder(new Uri(Path.Combine(dir, "vi-original.ico")), BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
                    BitmapFrame best = null;
                    foreach (var f in ico.Frames) if (best == null || f.PixelWidth > best.PixelWidth) best = f;
                    Icon = best;
                }
            }
            catch { }
        }

        static BitmapImage LoadImage(string path)
        {
            try
            {
                if (!File.Exists(path)) return null;
                var bmp = new BitmapImage();
                bmp.BeginInit();
                bmp.CacheOption = BitmapCacheOption.OnLoad;
                bmp.UriSource = new Uri(path);
                bmp.EndInit();
                bmp.Freeze();
                return bmp;
            }
            catch { return null; }
        }

        T F<T>(string name) where T : class
        {
            var o = _root.FindName(name) as T;
            if (o == null) throw new Exception("UI element not found: " + name);
            return o;
        }

        void Wire()
        {
            BtnMin.Click += delegate { WindowState = WindowState.Minimized; };
            BtnClose.Click += delegate { Close(); };
            BtnLaunch.Click += delegate { ToggleLaunch(); };
            BtnRefresh.Click += delegate { RefreshHashes(false); };
            BtnAutoFind.Click += delegate { StartFind(); };
            BtnBrowse.Click += delegate { BrowseGame(); };
            BtnReset.Click += delegate { ResetTab(); };
            BtnLogs.Click += delegate { OpenFolder(Path.Combine(_core.LarpDir, "logs")); };
            BtnCopyCmd.Click += delegate { ShowLaunchCommand(); };
            BtnOpenLarp.Click += delegate { OpenFolder(_core.LarpDir); };

            LangZh.Checked += delegate { if (!_suppressLang && _lang != "zh-CN") SwitchLanguage("zh-CN"); };
            LangEn.Checked += delegate { if (!_suppressLang && _lang != "en") SwitchLanguage("en"); };

            ConsoleX.Checked += delegate
            {
                if (_filling) return;
                _core.Store.Config.console = "series-x";
                SaveSoon();
                UpdateSummary();
            };
            ConsoleS.Checked += delegate
            {
                if (_filling) return;
                _core.Store.Config.console = "series-s";
                SaveSoon();
                UpdateSummary();
            };
            OptSkipIntro.Checked += delegate { if (_filling) return; _core.Store.Config.skipIntro = true; SaveSoon(); UpdateSummary(); };
            OptSkipIntro.Unchecked += delegate { if (_filling) return; _core.Store.Config.skipIntro = false; SaveSoon(); UpdateSummary(); };
            OptNative.Checked += delegate { if (_filling) return; _core.Store.Config.nativeInput = true; SaveSoon(); UpdateSummary(); };
            OptNative.Unchecked += delegate { if (_filling) return; _core.Store.Config.nativeInput = false; SaveSoon(); UpdateSummary(); };
            OptMinimize.Checked += delegate { if (_filling) return; _core.Store.Config.minimizeOnLaunch = true; SaveSoon(); };
            OptMinimize.Unchecked += delegate { if (_filling) return; _core.Store.Config.minimizeOnLaunch = false; SaveSoon(); };

            TitleBar.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e)
            {
                if (e.ClickCount == 2)
                {
                    WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;
                }
                else
                {
                    try { DragMove(); } catch { }
                }
            };
        }

        void OnLoaded(object sender, RoutedEventArgs e)
        {
            if (_shotMode) return;
            TryStartIntroAnimation();
            InitSelfUpdate();
            if (!_gameFound) StartFind();
            RefreshHashes(false);
            _uiTimer = new DispatcherTimer();
            _uiTimer.Interval = TimeSpan.FromSeconds(1);
            _uiTimer.Tick += delegate { Tick(); };
            _uiTimer.Start();
            var p = _core.FindRunningLarp();
            if (p != null)
            {
                _external = true;
                _externalPid = p.Id;
                UpdateLaunchUi();
            }
            else
            {
                TryAutoFixIcon();
            }
            // Settings follow larp.exe: probe `settings --json` off the UI
            // thread (3 s cap) and rebuild the pages when the manifest adds,
            // changes or retires settings. Failure keeps the built-in list.
            Task.Run(delegate
            {
                SettingsManifest man = null;
                try { man = SettingsManifestService.Refresh(_core, 3000); } catch { }
                if (man == null) return;
                Dispatcher.BeginInvoke(new Action(delegate
                {
                    try
                    {
                        if (_core.Store.ApplyManifest(man))
                        {
                            BuildTabs();
                            RefreshTab();
                            ToastAt(L.F("set.manifestApplied", man.Settings.Count));
                        }
                    }
                    catch { }
                }));
            });
        }

        void OpenBuildDownloader()
        {
            var dlg = new BuildDownloaderWindow(this, _core, delegate
            {
                BuildBadges();
                UpdateLaunchUi();
                if (_tab == "maintenance") RefreshTab();
            });
            dlg.ShowDialog();
        }

        // The same shape bin\launch.ps1 builds: run "<title>" --execute -- [-skipToIIS]
        string LaunchCommandArgs(out bool ok)
        {
            ok = false;
            string gameDir = _core.ReadGameDir();
            if (string.IsNullOrEmpty(gameDir)) gameDir = _gameDir;
            gameDir = (gameDir ?? "").Trim();
            if (gameDir.Length == 0) return null;
            string title = Path.Combine(gameDir, "game_scarlett_master.exe");
            string args = "run \"" + title + "\" --execute --";
            if (_core.Store.Config.skipIntro) args += " -skipToIIS";
            ok = true;
            return args;
        }

        void ShowLaunchCommand()
        {
            bool ok;
            string args = LaunchCommandArgs(out ok);
            if (!ok || args == null)
            {
                MessageBox.Show(this, L.T("cmd.noGameDir"), L.T("cmd.title"), MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }
            string text = L.F("cmd.text", _core.LarpExe, _core.LarpDir, args);
            if (TrySetClipboard(text)) ToastAt(L.T("cmd.copyToast"));
            ShowCommandDialog(text, args);
        }

        static bool TrySetClipboard(string text)
        {
            for (int i = 0; i < 5; i++)
            {
                try { Clipboard.SetText(text); return true; }
                catch { try { System.Threading.Thread.Sleep(60); } catch { } }
            }
            return false;
        }

        void ShowCommandDialog(string text, string args)
        {
            var win = new Window
            {
                Owner = this,
                WindowStartupLocation = WindowStartupLocation.CenterOwner,
                SizeToContent = SizeToContent.Manual,
                Width = 660,
                Height = 320,
                WindowStyle = WindowStyle.None,
                AllowsTransparency = true,
                Background = Brushes.Transparent,
                FontFamily = new FontFamily("Microsoft YaHei UI")
            };
            var shell = new Border
            {
                Background = new SolidColorBrush(Color.FromRgb(0x12, 0x0C, 0x1D)),
                BorderBrush = new SolidColorBrush(Color.FromRgb(0x2E, 0x21, 0x48)),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(16),
                Padding = new Thickness(20)
            };
            var grid = new Grid();
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            var title = new TextBlock { Text = L.T("cmd.title"), FontSize = 17, FontWeight = FontWeights.SemiBold, Foreground = new SolidColorBrush(Color.FromRgb(0xF7, 0xEC, 0xDF)) };
            title.Margin = new Thickness(0, 0, 0, 10);
            grid.Children.Add(title);

            var box = new TextBox
            {
                Text = text,
                IsReadOnly = true,
                AcceptsReturn = true,
                TextWrapping = TextWrapping.NoWrap,
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
                Background = new SolidColorBrush(Color.FromRgb(0x0E, 0x09, 0x18)),
                Foreground = new SolidColorBrush(Color.FromRgb(0xF7, 0xEC, 0xDF)),
                BorderBrush = new SolidColorBrush(Color.FromRgb(0x2E, 0x21, 0x48)),
                Padding = new Thickness(10),
                FontFamily = new FontFamily("Consolas"),
                FontSize = 12
            };
            Grid.SetRow(box, 1);
            grid.Children.Add(box);

            var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 12, 0, 0) };
            buttons.Children.Add(DialogButton(L.T("cmd.save"), delegate { SavePixCmd(args); }));
            buttons.Children.Add(DialogButton(L.T("cmd.copy"), delegate { if (TrySetClipboard(text)) ToastAt(L.T("cmd.copyToast")); }));
            buttons.Children.Add(DialogButton(L.T("cmd.close"), delegate { win.Close(); }));
            Grid.SetRow(buttons, 2);
            grid.Children.Add(buttons);

            shell.Child = grid;
            win.Content = shell;
            win.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e)
            {
                if (e.LeftButton == MouseButtonState.Pressed && !IsInteractiveElement(e.OriginalSource))
                {
                    try { win.DragMove(); } catch { }
                }
            };
            win.ShowDialog();
        }

        static bool IsInteractiveElement(object src)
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

        static Button DialogButton(string text, Action onClick)
        {
            var b = new Button
            {
                Content = text,
                Background = new SolidColorBrush(Color.FromRgb(0x24, 0x1A, 0x39)),
                Foreground = new SolidColorBrush(Color.FromRgb(0xF7, 0xEC, 0xDF)),
                BorderThickness = new Thickness(0),
                Padding = new Thickness(14, 6, 14, 6),
                Margin = new Thickness(8, 0, 0, 0),
                Cursor = Cursors.Hand
            };
            b.Click += delegate { onClick(); };
            return b;
        }

        void SavePixCmd(string args)
        {
            var dlg = new Microsoft.Win32.SaveFileDialog
            {
                FileName = L.T("cmd.pixFileName"),
                Filter = L.T("cmd.pixFilter"),
                DefaultExt = ".cmd",
                AddExtension = true
            };
            if (dlg.ShowDialog(this) != true) return;
            try
            {
                string cmd = "@echo off\r\ncd /d \"" + _core.LarpDir + "\"\r\n\"" + _core.LarpExe + "\" " + args + "\r\n";
                File.WriteAllText(dlg.FileName, cmd, System.Text.Encoding.Default);
                MessageBox.Show(this, L.F("cmd.saveDone", dlg.FileName), L.T("cmd.title"), MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, L.F("cmd.saveFail", ex.Message), L.T("cmd.title"), MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        }

        void InitSelfUpdate()
        {
            bool ok;
            string last = SelfUpdater.ConsumeMarker(out ok);
            if (!string.IsNullOrEmpty(last))
            {
                if (ok) ToastAt(L.F("selfup.updated", last));
                else ToastAt(L.F("selfup.markerFail", SelfUpdater.Version));
            }
            var timer = new DispatcherTimer();
            timer.Interval = TimeSpan.FromSeconds(4);
            timer.Tick += delegate
            {
                timer.Stop();
                SelfUpdater.CheckAsync(delegate(SelfUpdater.UpdateInfo info, string err)
                {
                    if (info == null) return;
                    Dispatcher.BeginInvoke(new Action(delegate
                    {
                        _pendingUpdate = info;
                        ToastAt(L.F("selfup.available", info.Tag));
                    }));
                });
            };
            timer.Start();
        }

        void CheckLauncherUpdate(Button btn)
        {
            if (_selfUpChecking) return;
            _selfUpChecking = true;
            btn.IsEnabled = false;
            btn.Content = L.T("selfup.checking");
            SelfUpdater.CheckAsync(delegate(SelfUpdater.UpdateInfo info, string err)
            {
                Dispatcher.BeginInvoke(new Action(delegate
                {
                    _selfUpChecking = false;
                    btn.IsEnabled = true;
                    btn.Content = L.T("selfup.button");
                    if (err != null)
                    {
                        MessageBox.Show(this, L.F("selfup.fail", err), L.T("selfup.title"), MessageBoxButton.OK, MessageBoxImage.Warning);
                        return;
                    }
                    if (info == null)
                    {
                        ToastAt(L.F("selfup.latest", SelfUpdater.Version));
                        return;
                    }
                    _pendingUpdate = info;
                    string q = L.F("selfup.confirm", SelfUpdater.Version, info.Tag, GameManifestService.FormatSize(info.Size));
                    if (MessageBox.Show(this, q, L.T("selfup.title"), MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes)
                        return;
                    DownloadLauncherUpdate(info, btn);
                }));
            });
        }

        void DownloadLauncherUpdate(SelfUpdater.UpdateInfo info, Button btn)
        {
            string safe = Regex.Replace(info.Tag != null ? info.Tag : "latest", "[^A-Za-z0-9._-]", "_");
            string zip = Path.Combine(Path.GetTempPath(), "kira-selfupdate-" + safe + ".zip");
            try { if (File.Exists(zip)) File.Delete(zip); } catch { }
            btn.IsEnabled = false;
            SelfUpdater.DownloadAsync(info, zip,
                delegate(int pct, long got, long total)
                {
                    Dispatcher.BeginInvoke(new Action(delegate { btn.Content = L.F("selfup.downloading", pct); }));
                },
                delegate(string err)
                {
                    string prepErr = err;
                    if (prepErr == null) prepErr = SelfUpdater.PrepareFromZip(zip);
                    try { File.Delete(zip); } catch { }
                    Dispatcher.BeginInvoke(new Action(delegate
                    {
                        btn.IsEnabled = true;
                        btn.Content = L.T("selfup.button");
                        if (prepErr != null)
                        {
                            MessageBox.Show(this, L.F("selfup.fail", prepErr), L.T("selfup.title"), MessageBoxButton.OK, MessageBoxImage.Warning);
                            return;
                        }
                        string applyErr;
                        if (SelfUpdater.ApplyAndRestart(info.Tag, out applyErr))
                        {
                            Application.Current.Shutdown();
                        }
                        else
                        {
                            MessageBox.Show(this, L.F("selfup.fail", applyErr), L.T("selfup.title"), MessageBoxButton.OK, MessageBoxImage.Warning);
                        }
                    }));
                });
        }

        void TryAutoFixIcon()
        {
            if (_shotMode || !_core.Store.Config.autoFixIcon) return;
            Task.Run(delegate
            {
                try
                {
                    if (_core.FindRunningLarp() != null) return;
                    if (!File.Exists(_core.LarpExe)) return;
                    string icoPath = Path.Combine(_core.AssetsDir, "vi-original.ico");
                    if (!File.Exists(icoPath)) return;
                    if (IconEmbedder.HasIcon(_core.LarpExe)) return;
                    IconEmbedder.ApplyIcon(_core.LarpExe, icoPath);
                    Dispatcher.BeginInvoke(new Action(delegate { ToastAt(L.T("toast.iconFixed")); }));
                }
                catch { }
            });
        }

        void FixLarpIcon()
        {
            if (_running || _external || _core.FindRunningLarp() != null)
            {
                MessageBox.Show(this, L.T("maint.icon.running"), L.T("dialog.error"), MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
            try
            {
                IconEmbedder.ApplyIcon(_core.LarpExe, Path.Combine(_core.AssetsDir, "vi-original.ico"));
                ToastAt(L.T("maint.icon.done"));
                MessageBox.Show(this, L.T("maint.icon.done"), L.T("settings.title"), MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, L.F("maint.icon.fail", ex.Message), L.T("dialog.error"), MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        string OldBuildsDesc()
        {
            var files = LarpBuilds.OldBuilds(_core);
            if (files.Count == 0) return L.T("maint.oldBuild.none");
            long bytes = 0;
            foreach (string f in files) { try { bytes += new FileInfo(f).Length; } catch { } }
            return L.F("maint.oldBuild.desc", files.Count, GameManifestService.FormatSize(bytes));
        }

        void DeleteOldBuilds()
        {
            if (_running || _external || _core.FindRunningLarp() != null)
            {
                MessageBox.Show(this, L.T("maint.icon.running"), L.T("dialog.error"), MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
            var files = LarpBuilds.OldBuilds(_core);
            if (files.Count == 0) { ToastAt(L.T("maint.oldBuild.none")); return; }
            long bytes = 0;
            foreach (string f in files) { try { bytes += new FileInfo(f).Length; } catch { } }
            string msg = L.F("maint.oldBuild.confirm", files.Count, GameManifestService.FormatSize(bytes));
            if (MessageBox.Show(this, msg, L.T("dialog.error"), MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes)
                return;
            int n;
            long freed = LarpBuilds.DeleteOldBuilds(_core, out n);
            ToastAt(L.F("maint.oldBuild.done", n, GameManifestService.FormatSize(freed)));
            BuildBadges();
            if (_tab == "maintenance") RefreshTab();
            UpdateLaunchUi();
        }

        FrameworkElement BuildMaintToolRow(string title, string desc, FrameworkElement control)
        {
            var row = new Border
            {
                BorderThickness = new Thickness(0, 0, 0, 1),
                BorderBrush = _pal.Hairline,
                Padding = new Thickness(10, 9, 10, 9)
            };
            var grid = new Grid();
            grid.ColumnDefinitions.Add(new ColumnDefinition());
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(178) });
            var left = new StackPanel { Margin = new Thickness(0, 0, 20, 0), VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Left };
            left.Children.Add(new TextBlock { Text = title, Style = (Style)_root.Resources["Label"], HorizontalAlignment = HorizontalAlignment.Left });
            left.Children.Add(new TextBlock
            {
                Text = desc,
                Style = (Style)_root.Resources["Desc"],
                Margin = new Thickness(0, 3, 0, 0),
                MaxWidth = 520,
                HorizontalAlignment = HorizontalAlignment.Left,
                TextAlignment = TextAlignment.Left
            });
            control.HorizontalAlignment = HorizontalAlignment.Right;
            control.VerticalAlignment = VerticalAlignment.Center;
            Grid.SetColumn(control, 1);
            grid.Children.Add(left);
            grid.Children.Add(control);
            row.Child = grid;
            return row;
        }

        void OnClosing(object sender, System.ComponentModel.CancelEventArgs e)
        {
            try
            {
                var b = WindowState == WindowState.Maximized ? RestoreBounds : new Rect(Left, Top, Width, Height);
                _core.Store.Config.windowW = Math.Max(MinWidth, b.Width);
                _core.Store.Config.windowH = Math.Max(MinHeight, b.Height);
                _core.Store.Save();
            }
            catch { }
        }

        const int WM_NCHITTEST = 0x0084;

        /// Resize borders for the borderless window: WindowChrome's own hit
        /// test is unreliable with a fully custom UIElement covering the
        /// window, so answer WM_NCHITTEST ourselves within 6 DIP of an edge.
        IntPtr ResizeHitTest(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
        {
            if (msg != WM_NCHITTEST || WindowState == WindowState.Maximized) return IntPtr.Zero;
            long lp = lParam.ToInt64();
            int sx = (short)(lp & 0xFFFF);
            int sy = (short)((lp >> 16) & 0xFFFF);
            Point p;
            try { p = PointFromScreen(new Point(sx, sy)); }
            catch { return IntPtr.Zero; }
            const double edge = 6;
            double w = ActualWidth, h = ActualHeight;
            bool left = p.X <= edge, right = p.X >= w - edge;
            bool top = p.Y <= edge, bottom = p.Y >= h - edge;
            int ht = 0;
            if (top && left) ht = 13;        // HTTOPLEFT
            else if (top && right) ht = 14;  // HTTOPRIGHT
            else if (bottom && left) ht = 16;   // HTBOTTOMLEFT
            else if (bottom && right) ht = 17;  // HTBOTTOMRIGHT
            else if (left) ht = 10;          // HTLEFT
            else if (right) ht = 11;         // HTRIGHT
            else if (top) ht = 12;           // HTTOP
            else if (bottom) ht = 15;        // HTBOTTOM
            if (ht == 0) return IntPtr.Zero;
            handled = true;
            return new IntPtr(ht);
        }

        void TryStartIntroAnimation()
        {
            try
            {
                Hero.Opacity = 0;
                var tt = new TranslateTransform(0, 14);
                Hero.RenderTransform = tt;
                var fade = new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(520));
                fade.EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut };
                Hero.BeginAnimation(UIElement.OpacityProperty, fade);
                tt.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(14, 0, TimeSpan.FromMilliseconds(620)) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } });

                var cardAnim = new DoubleAnimation(0.4, 1, TimeSpan.FromMilliseconds(700));
                cardAnim.BeginTime = TimeSpan.FromMilliseconds(120);
                BtnLaunch.BeginAnimation(UIElement.OpacityProperty, cardAnim);
            }
            catch { }
        }

        void Tick()
        {
            _tick++;
            if (_running || _external)
            {
                if (_startedAt != DateTime.MinValue)
                {
                    var el = DateTime.Now - _startedAt;
                    ElapsedText.Text = el.TotalHours >= 1
                        ? string.Format("{0:0}:{1:00}:{2:00}", (int)el.TotalHours, el.Minutes, el.Seconds)
                        : string.Format("{0:00}:{1:00}", el.Minutes, el.Seconds);
                }
                if (_external && _externalPid != 0)
                {
                    bool alive = false;
                    try { var p = Process.GetProcessById(_externalPid); alive = !p.HasExited; } catch { alive = false; }
                    if (!alive)
                    {
                        _external = false; _externalPid = 0;
                        UpdateLaunchUi();
                    }
                }
            }
            else if (_tick % 3 == 0)
            {
                var p = _core.FindRunningLarp();
                if (p != null)
                {
                    _external = true; _externalPid = p.Id;
                    UpdateLaunchUi();
                }
            }
        }

        void SwitchLanguage(string lang)
        {
            _lang = lang;
            L.Lang = lang;
            _core.Store.Config.language = lang;
            _core.Store.Save();
            ApplyLanguage();
        }

        void ApplyLanguage()
        {
            try
            {
                string bodyFont = L.IsChinese ? "Microsoft YaHei UI" : "Segoe UI";
                TextElement.SetFontFamily(_root, new FontFamily(bodyFont));
                Title = L.T("window.title");
                HeroKicker.Text = L.T("app.kicker");
                HeroSub.Text = "V I C E   C I T Y   L A U N C H E R";
                HeroTagline.Text = L.T("app.tagline");
                HeroTagline2.Text = L.T("app.tagline2");
                StatusKicker.Text = L.T("launch.status");
                BtnRefresh.Content = L.T("launch.refresh");
                GameDirLabel.Text = L.T("launch.gameDir");
                BtnAutoFind.Content = L.T("launch.autoFind");
                BtnBrowse.Content = L.T("launch.browse");
                ConsoleLabel.Text = L.T("launch.console");
                ConsoleX.Content = L.T("launch.consoleX");
                ConsoleS.Content = L.T("launch.consoleS");
                SkipIntroLabel.Text = L.T("launch.skipIntro");
                NativeLabel.Text = L.T("launch.native");
                MinimizeLabel.Text = L.T("launch.minimize");
                SettingsKicker.Text = L.T("settings.kicker");
                SettingsTitle.Text = L.T("settings.title");
                BtnReset.Content = L.T("settings.reset");
                AutosaveText.Text = L.T("settings.autosave");
                QuickTipsText.Text = L.T("tips.quick");
                FooterDisclaimer.Text = L.T("footer.disclaimer");
                FooterBuild.Text = L.F("footer.build", VersionText()) + "  ·  KIRA v" + SelfUpdater.Version;
                BtnLogs.Content = L.T("footer.logs");
                BtnCopyCmd.Content = L.T("cmd.button");
                BtnOpenLarp.Content = L.T("footer.openLarp");
                BtnMin.ToolTip = L.T("common.min");
                BtnClose.ToolTip = L.T("common.close");

                _suppressLang = true;
                LangZh.IsChecked = L.Lang == "zh-CN";
                LangEn.IsChecked = L.Lang == "en";
                _suppressLang = false;

                BuildTabs();
                UpdateFindStatus();
                BuildBadges();
                UpdateSummary();
                UpdateLaunchUi();
            }
            catch { }
        }

        string VersionText()
        {
            try
            {
                string p = Path.Combine(_core.LarpDir, "BUILD.txt");
                if (File.Exists(p))
                {
                    string first = File.ReadAllLines(p)[0];
                    var m = Regex.Match(first, @"v\d+(\.\d+)+");
                    if (m.Success) return m.Value;
                }
            }
            catch { }
            return "v1.2.3";
        }

        void BuildTabs()
        {
            _buildingTabs = true;
            TabPanel.Children.Clear();
            foreach (var id in Tabs)
            {
                var rb = new RadioButton();
                rb.Style = (Style)_root.Resources["TabButton"];
                rb.Content = L.T("tab." + id);
                rb.GroupName = "Tabs";
                rb.Tag = id;
                rb.IsChecked = id == _tab;
                var localId = id;
                rb.Checked += delegate
                {
                    if (_buildingTabs) return;
                    if (_tab == localId) return;
                    _tab = localId;
                    RefreshTab();
                };
                TabPanel.Children.Add(rb);
            }
            _buildingTabs = false;
            TabDesc.Text = L.T("tab." + _tab + ".desc");
            RefreshTab();
        }

        void RefreshTab()
        {
            bool maintTab = _tab == "maintenance";
            SettingsKicker.Visibility = Visibility.Visible;
            BtnReset.Content = L.T("settings.reset");
            SettingsKicker.Text = maintTab ? L.T("maint.kicker") : L.T("settings.kicker");
            SettingsTitle.Text = maintTab ? L.T("maint.title") : L.T("settings.title");
            if (maintTab)
            {
                BtnReset.Visibility = Visibility.Collapsed;
                TabDesc.Text = L.T("tab.maintenance.desc");
                BuildMaintenance();
                try { SettingsScroll.ScrollToTop(); } catch { }
                return;
            }
            BtnReset.Visibility = Visibility.Visible;
            _filling = true;
            SettingsList.Children.Clear();
            var hiddenNames = new List<string>();
            foreach (var d in _core.Store.Defs)
            {
                if (d.Tab != _tab) continue;
                if (d.Hidden)
                {
                    hiddenNames.Add(d.LabelOverride != null ? d.LabelOverride : L.T("set." + d.Id + ".label"));
                    continue;
                }
                SettingsList.Children.Add(BuildRow(d));
            }
            if (hiddenNames.Count > 0)
            {
                SettingsList.Children.Add(new TextBlock
                {
                    Style = (Style)_root.Resources["Desc"],
                    Text = L.F("set.hiddenNote", string.Join("、", hiddenNames.ToArray())),
                    Margin = new Thickness(2, 16, 2, 0)
                });
            }
            _filling = false;
            TabDesc.Text = L.T("tab." + _tab + ".desc");
            try { SettingsScroll.ScrollToTop(); } catch { }
        }
        void BuildMaintenance()
        {
            SettingsList.Children.Clear();
            _maintChecks = new Dictionary<string, CheckBox>(StringComparer.OrdinalIgnoreCase);
            _maintTotalText = null;
            _maintCleanBtn = null;
            _maintItems = null;
            _maintCache = null;
            _maintCacheSize = null;
            _maintCacheMeasuring = false;
            var svc = new MaintenanceService(_core.LarpDir, _core.RootDir);
            _maintSvc = svc;
            var loading = new TextBlock
            {
                Style = (Style)_root.Resources["Desc"],
                Text = L.T("maint.scanning"),
                Margin = new Thickness(2, 4, 0, 0)
            };
            SettingsList.Children.Add(loading);
            if (_shotMode)
            {
                BuildMaintenanceRows(svc.ScanLight());
                return;
            }
            int gen = ++_maintScanGen;
            Task.Run(delegate
            {
                List<MaintItem> items = null;
                Exception err = null;
                try { items = svc.ScanLight(); }
                catch (Exception ex) { err = ex; }
                Dispatcher.BeginInvoke(new Action(delegate
                {
                    if (gen != _maintScanGen || _tab != "maintenance") return;
                    if (err != null) { ToastAt(err.Message); return; }
                    BuildMaintenanceRows(items);
                }));
            });
        }

        void BuildMaintenanceRows(List<MaintItem> items)
        {
            SettingsList.Children.Clear();
            _maintItems = items;
            _maintChecks = new Dictionary<string, CheckBox>(StringComparer.OrdinalIgnoreCase);

            SettingsList.Children.Add(new TextBlock
            {
                Text = L.T("maint.tools"),
                Style = (Style)_root.Resources["Kicker"],
                Margin = new Thickness(2, 18, 0, 4)
            });
            var autoToggle = new CheckBox();
            autoToggle.Style = (Style)_root.Resources["KiraToggle"];
            autoToggle.IsChecked = _core.Store.Config.autoFixIcon;
            autoToggle.Checked += delegate
            {
                _core.Store.Config.autoFixIcon = true;
                _core.Store.Save();
            };
            autoToggle.Unchecked += delegate
            {
                _core.Store.Config.autoFixIcon = false;
                _core.Store.Save();
            };

            var deleteBtn = new Button();
            deleteBtn.Style = (Style)_root.Resources["GhostButton"];
            deleteBtn.Content = L.T("maint.oldBuild.button");
            deleteBtn.Click += delegate { DeleteOldBuilds(); };

            var updBtn = new Button();
            updBtn.Style = (Style)_root.Resources["GhostButton"];
            updBtn.Content = L.T("selfup.button");
            updBtn.Click += delegate { CheckLauncherUpdate(updBtn); };

            var repairBtn = new Button();
            repairBtn.Style = (Style)_root.Resources["GhostButton"];
            repairBtn.Content = L.T("maint.icon.button");
            repairBtn.Click += delegate { FixLarpIcon(); };

            var buildBtn = new Button();
            buildBtn.Style = (Style)_root.Resources["GhostButton"];
            buildBtn.Content = L.T("maint.build.button");
            buildBtn.Click += delegate { OpenBuildDownloader(); };

            SettingsList.Children.Add(BuildMaintToolRow(L.T("maint.icon.auto"), L.T("maint.icon.autoDesc"), autoToggle));
            SettingsList.Children.Add(BuildMaintToolRow(L.T("maint.icon.title"), L.T("maint.icon.desc"), repairBtn));
            SettingsList.Children.Add(BuildMaintToolRow(L.T("maint.build.title"), L.T("maint.build.desc"), buildBtn));
            SettingsList.Children.Add(BuildMaintToolRow(L.T("maint.oldBuild.title"), OldBuildsDesc(), deleteBtn));
            SettingsList.Children.Add(BuildMaintToolRow(L.T("selfup.title"), L.F("selfup.desc", SelfUpdater.Version), updBtn));


            foreach (var it in items)
            {
                it.Selected = it.DefaultOn;
                var row = new Border
                {
                    CornerRadius = new CornerRadius(10),
                    Padding = new Thickness(10, 8, 10, 8),
                    Margin = new Thickness(0, 0, 0, 4),
                    Background = Brushes.Transparent,
                    Cursor = Cursors.Hand
                };
                var grid = new Grid();
                grid.ColumnDefinitions.Add(new ColumnDefinition());
                grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(178) });
                var left = new StackPanel { Margin = new Thickness(0, 0, 20, 0), VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Left };
                var title = new TextBlock { Text = L.T(it.LabelKey), Style = (Style)_root.Resources["Label"], HorizontalAlignment = HorizontalAlignment.Left, TextAlignment = TextAlignment.Left };
                var desc = new TextBlock
                {
                    Text = L.T(it.DescKey),
                    Style = (Style)_root.Resources["Desc"],
                    Margin = new Thickness(0, 3, 0, 0),
                    MaxWidth = 520,
                    HorizontalAlignment = HorizontalAlignment.Left,
                    TextAlignment = TextAlignment.Left
                };
                left.Children.Add(title);
                left.Children.Add(desc);

                var right = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center };
                var size = new TextBlock
                {
                    Text = it.Measured ? (it.Bytes > 0 ? GameManifestService.FormatSize(it.Bytes) : "—") : "—",
                    FontSize = 11.5,
                    Foreground = _pal.SizeText,
                    VerticalAlignment = VerticalAlignment.Center,
                    Margin = new Thickness(0, 0, 8, 0)
                };
                size.ToolTip = L.F("maint.files", it.Files);
                var cb = new CheckBox();
                cb.Style = (Style)_root.Resources["KiraSelect"];
                cb.IsChecked = it.DefaultOn;
                cb.IsHitTestVisible = false;
                cb.Focusable = false;
                var local = it;
                var selBrush = _pal.RowSelected;
                var hoverBrush = _pal.RowHover;
                Action updateRow = delegate
                {
                    row.Background = cb.IsChecked == true ? selBrush : Brushes.Transparent;
                };
                cb.Checked += delegate
                {
                    local.Selected = true;
                    if (local.Cache && !local.Measured) StartCacheMeasure();
                    UpdateMaintTotal();
                    updateRow();
                };
                cb.Unchecked += delegate
                {
                    local.Selected = false;
                    UpdateMaintTotal();
                    updateRow();
                };
                row.MouseEnter += delegate { if (cb.IsChecked != true) row.Background = hoverBrush; };
                row.MouseLeave += delegate { updateRow(); };
                row.MouseLeftButtonUp += delegate { cb.IsChecked = !(cb.IsChecked == true); };
                if (it.Cache) { _maintCache = it; _maintCacheSize = size; }
                _maintChecks[it.Id] = cb;
                right.Children.Add(size);
                right.Children.Add(cb);
                Grid.SetColumn(right, 1);
                grid.Children.Add(left);
                grid.Children.Add(right);
                row.Child = grid;
                updateRow();
                SettingsList.Children.Add(row);
            }

            var actions = new Grid { Margin = new Thickness(0, 12, 0, 0) };
            _maintTotalText = new TextBlock
            {
                Style = (Style)_root.Resources["Desc"],
                VerticalAlignment = VerticalAlignment.Center
            };
            var btnPanel = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
            var rescan = new Button();
            rescan.Style = (Style)_root.Resources["GhostButton"];
            rescan.Content = L.T("maint.scan");
            rescan.Margin = new Thickness(0, 0, 8, 0);
            rescan.Click += delegate { if (!_maintBusy) BuildMaintenance(); };
            _maintCleanBtn = new Button();
            _maintCleanBtn.Style = (Style)_root.Resources["GhostButton"];
            _maintCleanBtn.Content = L.T("maint.clean");
            _maintCleanBtn.Foreground = _pal.CleanFg;
            _maintCleanBtn.Click += delegate { CleanMaintenance(); };
            btnPanel.Children.Add(rescan);
            btnPanel.Children.Add(_maintCleanBtn);
            actions.Children.Add(_maintTotalText);
            actions.Children.Add(btnPanel);
            SettingsList.Children.Add(actions);

            UpdateMaintTotal();
        }

        void UpdateMaintTotal()
        {
            if (_maintItems == null) return;
            long bytes = 0;
            int n = 0;
            bool pending = false;
            foreach (var it in _maintItems)
            {
                if (!it.Selected) continue;
                n++;
                if (!it.Measured) pending = true;
                else bytes += it.Bytes;
            }
            if (_maintTotalText != null)
            {
                if (n == 0) _maintTotalText.Text = L.T("maint.none");
                else if (pending) _maintTotalText.Text = L.T("maint.measuring");
                else _maintTotalText.Text = L.F("maint.total", n, GameManifestService.FormatSize(bytes));
            }
            if (_maintCleanBtn != null)
                _maintCleanBtn.IsEnabled = n > 0 && !_maintBusy && !pending;
        }

        void StartCacheMeasure()
        {
            if (_maintCacheMeasuring || _maintCache == null || _maintCache.Measured) return;
            _maintCacheMeasuring = true;
            var item = _maintCache;
            var svc = _maintSvc;
            if (_maintCacheSize != null) _maintCacheSize.Text = L.T("maint.measuring");
            if (_maintTotalText != null) _maintTotalText.Text = L.T("maint.measuring");
            Task.Run(delegate
            {
                svc.MeasureItem(item);
                Dispatcher.BeginInvoke(new Action(delegate
                {
                    _maintCacheMeasuring = false;
                    if (_maintCacheSize != null)
                    {
                        _maintCacheSize.Text = item.Bytes > 0 ? GameManifestService.FormatSize(item.Bytes) : "—";
                        _maintCacheSize.ToolTip = L.F("maint.files", item.Files);
                    }
                    UpdateMaintTotal();
                }));
            });
        }

        void CleanMaintenance()
        {
            if (_maintBusy || _maintItems == null) return;
            var selected = new List<MaintItem>();
            bool cache = false;
            long total = 0;
            var names = new List<string>();
            foreach (var it in _maintItems)
            {
                if (!it.Selected || it.Bytes <= 0) continue;
                selected.Add(it);
                total += it.Bytes;
                if (it.Cache) cache = true;
                names.Add("• " + L.T(it.LabelKey) + "   " + GameManifestService.FormatSize(it.Bytes));
            }
            if (selected.Count == 0) { ToastAt(L.T("maint.none")); return; }
            foreach (var it in selected)
            {
                if (it.Cache && !it.Measured) { ToastAt(L.T("maint.waitCache")); StartCacheMeasure(); return; }
            }
            bool running = _running || _external;
            if (cache && running)
            {
                MessageBox.Show(this, L.T("maint.running"), L.T("dialog.error"), MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
            string msg = L.F("maint.confirm", GameManifestService.FormatSize(total), string.Join("\n", names.ToArray()));
            if (cache) msg += L.T("maint.cacheWarn");
            var r = MessageBox.Show(this, msg, L.T("dialog.error"), MessageBoxButton.YesNo, MessageBoxImage.Warning);
            if (r != MessageBoxResult.Yes) return;

            _maintBusy = true;
            _maintCleanBtn.IsEnabled = false;
            _maintCleanBtn.Content = L.T("maint.cleaning");
            Task.Run(delegate
            {
                var svc = new MaintenanceService(_core.LarpDir, _core.RootDir);
                var res = svc.Clean(selected, running);
                Dispatcher.BeginInvoke(new Action(delegate
                {
                    _maintBusy = false;
                    string text = L.F("maint.done", GameManifestService.FormatSize(res.Freed));
                    if (res.Skipped > 0) text += " · " + L.T("maint.skipped");
                    ToastAt(text);
                    BuildMaintenance();
                }));
            });
        }

        FrameworkElement BuildRow(SettingDef d)
        {
            var outer = new Border
            {
                BorderThickness = new Thickness(0, 0, 0, 1),
                BorderBrush = _pal.Hairline,
                Padding = new Thickness(2, 10, 2, 10)
            };
            var grid = new Grid();
            grid.ColumnDefinitions.Add(new ColumnDefinition());
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(240) });

            var left = new StackPanel { Margin = new Thickness(0, 0, 22, 0), VerticalAlignment = VerticalAlignment.Center };
            var label = new TextBlock();
            label.Style = (Style)_root.Resources["Label"];
            label.Text = d.LabelOverride != null ? d.LabelOverride : L.T("set." + d.Id + ".label");
            var desc = new TextBlock();
            desc.Style = (Style)_root.Resources["Desc"];
            desc.Text = d.DescOverride != null ? d.DescOverride : L.T("set." + d.Id + ".desc");
            desc.Margin = new Thickness(0, 3, 0, 0);
            desc.MaxWidth = 560;
            left.Children.Add(label);
            left.Children.Add(desc);

            var right = BuildControl(d);
            right.HorizontalAlignment = HorizontalAlignment.Right;
            right.VerticalAlignment = VerticalAlignment.Center;
            Grid.SetColumn(right, 1);

            grid.Children.Add(left);
            grid.Children.Add(right);
            outer.Child = grid;
            return outer;
        }

        FrameworkElement BuildControl(SettingDef d)
        {
            string cur = _core.Store.Get(d.Id);
            if (d.Kind == "text")
            {
                var tb = new TextBox
                {
                    Text = cur,
                    Width = 214,
                    Background = new SolidColorBrush(Color.FromRgb(0x16, 0x0F, 0x23)),
                    Foreground = new SolidColorBrush(Color.FromRgb(0xF7, 0xEC, 0xDF)),
                    BorderBrush = new SolidColorBrush(Color.FromRgb(0x2E, 0x21, 0x48)),
                    Padding = new Thickness(8, 5, 8, 5),
                    FontSize = 12
                };
                var localD = d;
                Action commit = delegate
                {
                    string v = (tb.Text ?? "").Trim();
                    if (localD.Numeric)
                    {
                        double parsed;
                        if (!double.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out parsed))
                        {
                            tb.Text = _core.Store.Get(localD.Id);
                            return;
                        }
                    }
                    ApplySetting(localD, v);
                };
                tb.LostFocus += delegate { commit(); };
                tb.KeyDown += delegate(object s2, KeyEventArgs e2) { if (e2.Key == Key.Enter) commit(); };
                return tb;
            }
            if (d.Kind == "combo")
            {
                var cb = new ComboBox();
                cb.Style = (Style)_root.Resources["KiraCombo"];
                cb.Width = 214;
                var labels = new List<string>();
                int idx = 0;
                for (int i = 0; i < d.Options.Count; i++)
                {
                    labels.Add(L.T(d.Options[i].LabelKey));
                    if (string.Equals(d.Options[i].Value, cur, StringComparison.OrdinalIgnoreCase)) idx = i;
                }
                cb.ItemsSource = labels;
                cb.SelectedIndex = idx;
                var local = d;
                cb.SelectionChanged += delegate
                {
                    if (_filling) return;
                    int i = cb.SelectedIndex;
                    if (i < 0 || i >= local.Options.Count) return;
                    ApplySetting(local, local.Options[i].Value);
                };
                return cb;
            }
            if (d.Kind == "toggle")
            {
                var tg = new CheckBox();
                tg.Style = (Style)_root.Resources["KiraToggle"];
                tg.IsChecked = string.Equals(cur, d.OnValue, StringComparison.OrdinalIgnoreCase);
                var local = d;
                tg.Checked += delegate { if (_filling) return; ApplySetting(local, local.OnValue); };
                tg.Unchecked += delegate { if (_filling) return; ApplySetting(local, local.OffValue); };
                return tg;
            }
            if (d.Kind == "slider")
            {
                var panel = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
                var sl = new Slider();
                sl.Style = (Style)_root.Resources["KiraSlider"];
                sl.Width = 138;
                sl.Minimum = d.Min;
                sl.Maximum = d.Max;
                sl.SmallChange = d.Step;
                sl.LargeChange = d.Step * 2;
                sl.IsSnapToTickEnabled = true;
                sl.TickFrequency = d.Step;
                double v;
                if (!double.TryParse(cur, NumberStyles.Float, CultureInfo.InvariantCulture, out v)) v = double.Parse(d.Default, CultureInfo.InvariantCulture);
                if (v < d.Min) v = d.Min;
                if (v > d.Max) v = d.Max;
                sl.Value = v;
                var val = new TextBlock
                {
                    FontSize = 11.5,
                    Foreground = _pal.SizeText,
                    Width = 62,
                    TextAlignment = TextAlignment.Right,
                    VerticalAlignment = VerticalAlignment.Center
                };
                val.Text = SliderText(d, v);
                sl.ValueChanged += delegate
                {
                    if (_filling) return;
                    double nv = Math.Round(sl.Value / d.Step) * d.Step;
                    val.Text = SliderText(d, nv);
                    ApplySetting(d, nv.ToString("0.##", CultureInfo.InvariantCulture));
                };
                panel.Children.Add(sl);
                panel.Children.Add(val);
                return panel;
            }
            if (d.Kind == "budget")
            {
                var panel = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
                bool isAuto = cur == "default" || cur.Length == 0;
                var autoLabel = new TextBlock
                {
                    Text = L.T("opt.auto"),
                    FontSize = 11.5,
                    Foreground = _pal.BadgeLabel,
                    VerticalAlignment = VerticalAlignment.Center,
                    Margin = new Thickness(0, 0, 6, 0)
                };
                var auto = new CheckBox();
                auto.Style = (Style)_root.Resources["KiraToggle"];
                auto.IsChecked = isAuto;
                auto.VerticalAlignment = VerticalAlignment.Center;
                var tb = new TextBox();
                tb.Style = (Style)_root.Resources["KiraText"];
                tb.Width = 78;
                tb.Margin = new Thickness(10, 0, 4, 0);
                tb.IsEnabled = !isAuto;
                tb.Text = isAuto ? "4800" : cur;
                var mb = new TextBlock
                {
                    Text = "MB",
                    FontSize = 11.5,
                    Foreground = new SolidColorBrush(_pal.Muted),
                    VerticalAlignment = VerticalAlignment.Center
                };
                var local = d;
                auto.Checked += delegate
                {
                    if (_filling) return;
                    tb.IsEnabled = false;
                    ApplySetting(local, "default");
                };
                auto.Unchecked += delegate
                {
                    if (_filling) return;
                    tb.IsEnabled = true;
                    int n;
                    if (!int.TryParse(tb.Text, out n) || n < 256) { n = 4800; tb.Text = "4800"; }
                    ApplySetting(local, n.ToString(CultureInfo.InvariantCulture));
                };
                tb.TextChanged += delegate
                {
                    if (_filling || auto.IsChecked == true) return;
                    int n;
                    if (int.TryParse(tb.Text.Trim(), out n) && n >= 256 && n <= 1048576)
                        ApplySetting(local, n.ToString(CultureInfo.InvariantCulture));
                };
                tb.PreviewTextInput += delegate(object s, TextCompositionEventArgs e)
                {
                    foreach (char c in e.Text) if (!char.IsDigit(c)) { e.Handled = true; return; }
                };
                panel.Children.Add(autoLabel);
                panel.Children.Add(auto);
                panel.Children.Add(tb);
                panel.Children.Add(mb);
                return panel;
            }
            if (d.Kind == "action")
            {
                var b = new Button();
                b.Style = (Style)_root.Resources["GhostButton"];
                b.Content = L.T("opt.apply");
                b.Click += delegate { ApplyDiagnosticsPreset(); };
                return b;
            }
            return new TextBlock { Text = cur };
        }

        string SliderText(SettingDef d, double v)
        {
            if (d.Id == "pipeline_wait")
                return v <= 0 ? L.T("opt.off") : v.ToString("0") + " ms";
            if (d.Id == "mouse_sens")
                return v.ToString("0.00", CultureInfo.InvariantCulture) + "×";
            return v.ToString(d.NumberFormat, CultureInfo.InvariantCulture) + d.Unit;
        }

        void ApplySetting(SettingDef d, string value)
        {
            _core.Store.Set(d.Id, value);
            if (d.Id == "auto_tune")
            {
                string summary = "";
                try { summary = AutoConfig.Apply(_core.Store, true); } catch { }
                SaveSoon();
                UpdateSummary();
                if (!string.IsNullOrEmpty(summary)) ToastAt(L.F("autotune.applied", summary));
                if (_tab == "general") RefreshTab();
                return;
            }
            SaveSoon();
            UpdateSummary();
        }

        void ApplyDiagnosticsPreset()
        {
            _core.Store.Set("log_level", "warn,larp=debug");
            _core.Store.Set("dred", "1");
            _core.Store.Set("card_times", "1");
            SaveSoon();
            RefreshTab();
            UpdateSummary();
            ToastAt(L.T("toast.diag"));
        }

        void ResetTab()
        {
            _core.Store.ResetTab(_tab);
            _core.Store.Save();
            RefreshTab();
            UpdateSummary();
            ToastAt(L.T("toast.reset"));
        }

        void SaveSoon()
        {
            if (_saveTimer == null)
            {
                _saveTimer = new DispatcherTimer();
                _saveTimer.Interval = TimeSpan.FromMilliseconds(350);
                _saveTimer.Tick += delegate
                {
                    _saveTimer.Stop();
                    _core.Store.Save();
                    ShowSaved();
                };
            }
            _saveTimer.Stop();
            _saveTimer.Start();
        }

        void ShowSaved()
        {
            try
            {
                SavedText.Text = L.T("settings.saved");
                SavedText.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(1, TimeSpan.FromMilliseconds(120)));
                var fade = new DoubleAnimation(0, TimeSpan.FromMilliseconds(500));
                fade.BeginTime = TimeSpan.FromMilliseconds(1200);
                SavedText.BeginAnimation(UIElement.OpacityProperty, fade);
                if (_toastTimer == null) { }
            }
            catch { }
        }

        void ToastAt(string msg)
        {
            if (_shotMode) return;
            try
            {
                ToastText.Text = msg;
                Toast.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(1, TimeSpan.FromMilliseconds(160)));
                if (_toastTimer == null)
                {
                    _toastTimer = new DispatcherTimer();
                    _toastTimer.Interval = TimeSpan.FromMilliseconds(2100);
                    _toastTimer.Tick += delegate
                    {
                        _toastTimer.Stop();
                        var a = new DoubleAnimation(0, TimeSpan.FromMilliseconds(420));
                        Toast.BeginAnimation(UIElement.OpacityProperty, a);
                    };
                }
                _toastTimer.Stop();
                _toastTimer.Start();
            }
            catch { }
        }

        void UpdateSummary()
        {
            try
            {
                var s = _core.Store;
                string fps = s.Get("frame_rate");
                string budget = s.Get("stream_budget") == "default" ? L.T("launch.budgetAuto") : s.Get("stream_budget") + " MB";
                string mode = s.Get("display_mode") == "windowed" ? L.T("opt.windowed") : L.T("opt.borderless");
                SummaryText.Text = string.Format(L.T("launch.summary"), fps, budget, mode);
            }
            catch { }
        }


        void UpdateFindStatus()
        {
            try
            {
                if (_scanning)
                {
                    FindStatusText.Text = L.T("launch.finding") + (string.IsNullOrEmpty(_lastFindDir) ? "" : "  " + ShortPath(_lastFindDir));
                }
                else if (_gameFound)
                {
                    FindStatusText.Text = L.T("launch.found");
                }
                else
                {
                    FindStatusText.Text = _gameDir.Length > 0 ? L.T("launch.notFound") : L.T("launch.findIdle");
                }
                GamePathText.Text = _gameFound ? _gameDir : (_gameDir.Length > 0 ? _gameDir : "—");
                GamePathText.ToolTip = _gameFound ? _core.GameExeFromDir(_gameDir) : "";
            }
            catch { }
        }

        static string ShortPath(string p)
        {
            try
            {
                var parts = p.Split(new[] { '\\' }, StringSplitOptions.RemoveEmptyEntries);
                if (parts.Length <= 3) return p;
                return parts[0] + "\\…\\" + parts[parts.Length - 2] + "\\" + parts[parts.Length - 1];
            }
            catch { return p; }
        }

        void BuildBadges()
        {
            try
            {
                BadgePanel.Children.Clear();
                var box = new Border
                {
                    Background = _pal.BadgeBg,
                    BorderBrush = _pal.BadgeBorder,
                    BorderThickness = new Thickness(1),
                    CornerRadius = new CornerRadius(9),
                    Padding = new Thickness(10, 7, 10, 7)
                };
                var stack = new StackPanel();

                string gameText; Color gameColor;
                if (_scanning) { gameText = L.T("launch.stateChecking"); gameColor = _pal.Amber; }
                else if (_gameFound) { gameText = L.T("launch.stateFound"); gameColor = _pal.Green; }
                else { gameText = L.T("launch.stateMissing"); gameColor = _pal.Red; }
                AddBadgeRow(stack, L.T("launch.badgeGame"), gameText, gameColor, "", true);

                bool larpExists = false;
                try { larpExists = File.Exists(_core.LarpExe); } catch { }
                string larpText = larpExists
                    ? VersionText() + " · " + L.T("launch.ready")
                    : L.T("launch.stateMissing");
                AddBadgeRow(stack, L.T("launch.badgeLarp"), larpText,
                    larpExists ? _pal.Green : _pal.Red, _core.LarpExe, false);

                string hashText; Color hashColor; string hashTip = _gameHash;
                if (!_gameFound) { hashText = "—"; hashColor = _pal.Muted; }
                else if (_gameHashState == 0 || _gameHashState == 1) { hashText = L.T("launch.stateChecking"); hashColor = _pal.Amber; }
                else if (_gameHashState == 2) { hashText = L.T("launch.stateFirst"); hashColor = _pal.Green; }
                else if (_gameHashState == 3) { hashText = L.T("launch.stateMatch"); hashColor = _pal.Green; }
                else { hashText = L.T("launch.stateChanged"); hashColor = _pal.Amber; }
                AddBadgeRow(stack, L.T("launch.badgeHash"), hashText, hashColor, hashTip, false);

                box.Child = stack;
                BadgePanel.Children.Add(box);

                if (_gameFound && _gameHashState == 4)
                {
                    var rec = new Button();
                    rec.Style = (Style)_root.Resources["LinkButton"];
                    rec.Content = L.T("launch.record");
                    rec.HorizontalAlignment = HorizontalAlignment.Right;
                    rec.Margin = new Thickness(0, 2, 2, 0);
                    rec.Click += delegate { RecordHashNow(); };
                    BadgePanel.Children.Add(rec);
                }
                AddManifestStrip();
            }
            catch { }
        }

        void AddManifestStrip()
        {
            var wrap = new Border
            {
                BorderThickness = new Thickness(0, 1, 0, 0),
                BorderBrush = _pal.Hairline,
                Padding = new Thickness(0, 7, 0, 0),
                Margin = new Thickness(0, 8, 0, 0)
            };
            var stack = new StackPanel();
            var strip = new Grid();
            strip.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            strip.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            strip.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            strip.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            strip.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            int count = _manifest != null ? _manifest.Files.Count : 0;
            long bytes = _manifest != null ? _manifest.TotalBytes() : 0;
            string text;
            Color color;
            if (_manifestState == 5) { text = L.F("manifest.checking", (int)_manifestPct); color = _pal.Amber; }
            else if (_manifestState == 4) { text = L.F("manifest.changed", count); color = _pal.Amber; }
            else if (_manifestState == 3)
            {
                text = _manifest != null && _manifest.HashCount(true) == count
                    ? L.F("manifest.okDeep", count) : L.F("manifest.okQuick", count);
                color = _pal.Green;
            }
            else if (_manifestState == 1) { text = L.F("manifest.recorded", count, GameManifestService.FormatSize(bytes)); color = _pal.Muted; }
            else { text = L.T("manifest.none"); color = _pal.Muted; }

            var lab = new TextBlock
            {
                Text = L.T("manifest.label"),
                FontSize = 9.5,
                Foreground = new SolidColorBrush(_pal.Muted),
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 10, 0)
            };
            var st = new TextBlock
            {
                Text = text,
                FontSize = 10.2,
                Foreground = new SolidColorBrush(color),
                VerticalAlignment = VerticalAlignment.Center,
                HorizontalAlignment = HorizontalAlignment.Right,
                TextTrimming = TextTrimming.CharacterEllipsis,
                MaxWidth = 160
            };
            string tip = L.T("manifest.tipFast") + "\n" + L.T("manifest.tipDeep");
            if (_manifest != null)
            {
                if (!string.IsNullOrEmpty(_manifest.QuickAt)) tip += "\nQuick: " + _manifest.QuickAt;
                if (!string.IsNullOrEmpty(_manifest.DeepAt)) tip += "\nDeep: " + _manifest.DeepAt;
            }
            st.ToolTip = tip;
            Grid.SetColumn(lab, 0);
            Grid.SetColumn(st, 1);
            strip.Children.Add(lab);
            strip.Children.Add(st);

            int col = 2;
            if (_manifestState == 5)
            {
                var cancel = MakeLink(L.T("manifest.cancel"), L.T("manifest.cancel"));
                cancel.Click += delegate { CancelManifestVerify(); };
                Grid.SetColumn(cancel, col);
                strip.Children.Add(cancel);
            }
            else if (_manifest != null)
            {
                var fast = MakeLink(L.T("manifest.fast"), L.T("manifest.tipFast"));
                fast.Click += delegate { RunManifestVerify(false); };
                Grid.SetColumn(fast, col++);
                strip.Children.Add(fast);
                var deep = MakeLink(L.T("manifest.deep"), L.T("manifest.tipDeep"));
                deep.Click += delegate { RunManifestVerify(true); };
                Grid.SetColumn(deep, col++);
                strip.Children.Add(deep);
                if (_manifestState == 4)
                {
                    var rebuild = MakeLink(L.T("manifest.rebuild"), L.T("manifest.recordedToast"));
                    rebuild.Click += delegate { RebuildManifest(); };
                    Grid.SetColumn(rebuild, col);
                    strip.Children.Add(rebuild);
                }
            }
            else if (_gameFound)
            {
                var build = MakeLink(L.T("manifest.build"), L.T("manifest.tipDeep"));
                build.Click += delegate { InitManifest(); if (!_shotMode) ToastAt(L.T("manifest.recordedToast")); };
                Grid.SetColumn(build, col);
                strip.Children.Add(build);
            }

            stack.Children.Add(strip);
            _manifestStatus = st;
            _manifestBar = null;
            if (_manifestState == 5)
            {
                var bar = new ProgressBar();
                bar.Style = (Style)_root.Resources["KiraProgress"];
                bar.Minimum = 0;
                bar.Maximum = 100;
                bar.Value = _manifestPct;
                bar.Margin = new Thickness(0, 5, 0, 1);
                stack.Children.Add(bar);
                _manifestBar = bar;
            }
            wrap.Child = stack;
            BadgePanel.Children.Add(wrap);
        }

        Button MakeLink(string text, string tip)
        {
            var b = new Button();
            b.Style = (Style)_root.Resources["LinkButton"];
            b.Content = text;
            b.FontSize = 10.2;
            b.Margin = new Thickness(10, 0, 0, 0);
            b.Padding = new Thickness(0, 1, 0, 1);
            b.ToolTip = tip;
            b.VerticalAlignment = VerticalAlignment.Center;
            return b;
        }

        void InitManifest()
        {
            try
            {
                if (!_gameFound) { _manifest = null; _manifestState = 0; }
                else
                {
                    var m = _manifestSvc.Load();
                    if (m == null || m.Version < 2 || !string.Equals((m.GameDir ?? "").TrimEnd('\\'), _gameDir.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase))
                    {
                        _manifest = _manifestSvc.Build(_gameDir);
                        _manifestSvc.Save(_manifest);
                        _manifestState = 1;
                        if (!_shotMode) ToastAt(L.T("manifest.recordedToast"));
                    }
                    else
                    {
                        _manifest = m;
                        var c = _manifestSvc.Check(m, _gameDir);
                        if (!c.Ok) _manifestState = 4;
                        else _manifestState = (m.Files.Count > 0 && m.HashCount(false) == m.Files.Count) ? 3 : 1;
                    }
                }
            }
            catch { _manifest = null; _manifestState = 0; }
            BuildBadges();
        }

        void RebuildManifest()
        {
            if (!_gameFound) return;
            try
            {
                _manifest = _manifestSvc.Build(_gameDir);
                _manifestSvc.Save(_manifest);
                _manifestState = 1;
                BuildBadges();
                ToastAt(L.T("manifest.recordedToast"));
            }
            catch (Exception ex) { ToastAt(ex.Message); }
        }

        void RunManifestVerify(bool deep)
        {
            if (_manifest == null) { InitManifest(); return; }
            if (_manifestState == 5) { CancelManifestVerify(); return; }
            long total = _manifest.TotalBytes();
            if (deep && total > 5L * 1024 * 1024 * 1024)
            {
                var r = MessageBox.Show(this, L.F("manifest.confirmDeep", GameManifestService.FormatSize(total)),
                    L.T("dialog.error"), MessageBoxButton.YesNo, MessageBoxImage.Question);
                if (r != MessageBoxResult.Yes) return;
            }
            _manifestPrevState = _manifestState;
            _manifestState = 5;
            _verifyDeep = deep;
            _manifestPct = 0;
            _verifyCts = new CancellationTokenSource();
            BuildBadges();
            var manifest = _manifest;
            var ct = _verifyCts.Token;
            Action<VerifyProgress> progress = delegate(VerifyProgress vp)
            {
                Dispatcher.BeginInvoke(new Action(delegate { UpdateManifestProgress(vp); }));
            };
            Task.Run(delegate
            {
                VerifyResult res = null;
                Exception err = null;
                bool canceled = false;
                try { res = _manifestSvc.Verify(manifest, deep, progress, ct); }
                catch (OperationCanceledException) { canceled = true; }
                catch (Exception ex) { err = ex; }
                Dispatcher.BeginInvoke(new Action(delegate
                {
                    _verifyCts = null;
                    if (canceled)
                    {
                        _manifestState = _manifestPrevState;
                        ToastAt(L.T("manifest.canceled"));
                    }
                    else if (err != null)
                    {
                        _manifestState = _manifestPrevState;
                        MessageBox.Show(this, err.Message, L.T("dialog.error"), MessageBoxButton.OK, MessageBoxImage.Error);
                    }
                    else if (res.Ok)
                    {
                        _manifest = res.Updated;
                        _manifestSvc.Save(_manifest);
                        _manifestState = 3;
                        ToastAt(L.T(deep ? "manifest.deepDone" : "manifest.quickDone"));
                    }
                    else
                    {
                        _manifestState = 4;
                        int bad = res.Mismatched + res.Missing;
                        ToastAt(L.F("manifest.changedDone", bad));
                        var paths = res.ChangedPaths.Count > 8 ? res.ChangedPaths.GetRange(0, 8) : res.ChangedPaths;
                        MessageBox.Show(this, L.F("manifest.changedDone", bad) + "\n\n" + string.Join("\n", paths.ToArray()),
                            L.T("dialog.error"), MessageBoxButton.OK, MessageBoxImage.Warning);
                    }
                    _manifestPct = 0;
                    BuildBadges();
                }));
            });
        }

        void CancelManifestVerify()
        {
            try { if (_verifyCts != null) _verifyCts.Cancel(); }
            catch { }
        }

        void UpdateManifestProgress(VerifyProgress p)
        {
            if (_manifestState != 5) return;
            _manifestPct = p.Percent;
            if (_manifestStatus != null)
            {
                _manifestStatus.Text = L.F("manifest.checking", p.Percent);
                _manifestStatus.ToolTip = p.CurrentFile + "\n" +
                    GameManifestService.FormatSize(p.BytesDone) + " / " + GameManifestService.FormatSize(p.BytesTotal);
            }
            if (_manifestBar != null) _manifestBar.Value = p.Percent;
        }

        void AddBadgeRow(StackPanel host, string label, string status, Color color, string tip, bool first)
        {
            var row = new Grid { Margin = new Thickness(0, first ? 0 : 6, 0, 0) };
            if (!string.IsNullOrEmpty(tip)) row.ToolTip = tip;
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            row.ColumnDefinitions.Add(new ColumnDefinition());
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var dot = new Ellipse
            {
                Width = 6, Height = 6,
                Fill = new SolidColorBrush(color),
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 8, 0)
            };
            var lab = new TextBlock
            {
                Text = label, FontSize = 11.2,
                Foreground = _pal.BadgeLabel,
                VerticalAlignment = VerticalAlignment.Center
            };
            var st = new TextBlock
            {
                Text = status, FontSize = 11.2, FontWeight = FontWeights.SemiBold,
                Foreground = new SolidColorBrush(color),
                VerticalAlignment = VerticalAlignment.Center,
                HorizontalAlignment = HorizontalAlignment.Right,
                TextTrimming = TextTrimming.CharacterEllipsis,
                MaxWidth = 178
            };
            Grid.SetColumn(lab, 1);
            Grid.SetColumn(st, 2);
            row.Children.Add(dot);
            row.Children.Add(lab);
            row.Children.Add(st);
            host.Children.Add(row);

        }

        void SetGameDir(string dir, bool persist)
        {
            bool changed = !string.Equals(_gameDir, dir, StringComparison.OrdinalIgnoreCase);
            _gameDir = dir;
            _gameFound = dir.Length > 0 && File.Exists(_core.GameExeFromDir(dir));
            if (persist && _gameFound) _core.WriteGameDir(dir);
            if (changed)
            {
                try { if (_verifyCts != null) _verifyCts.Cancel(); } catch { }
                _manifest = null;
                _manifestState = 0;
            }
            UpdateFindStatus();
            BuildBadges();
        }

        void RefreshHashes(bool sync)
        {
            if (_gameFound) _gameHashState = 1;
            BuildBadges();
            if (sync)
            {
                string gh = "";
                if (_gameFound)
                {
                    try { gh = LauncherCore.HashFile(_core.GameExeFromDir(_gameDir)); } catch { }
                }
                _gameHash = gh;
                _gameHashState = ResolveGameHashState(gh);
                BuildBadges();
                return;
            }
            Task.Run(delegate
            {
                string gh = "";
                if (_gameFound)
                {
                    try { gh = LauncherCore.HashFile(_core.GameExeFromDir(_gameDir)); } catch { }
                }
                Dispatcher.BeginInvoke(new Action(delegate
                {
                    _gameHash = gh;
                    _gameHashState = ResolveGameHashState(gh);
                    BuildBadges();
                }));
            });
        }
        int ResolveGameHashState(string gh)
        {
            if (!_gameFound || gh.Length == 0) return 0;
            if (string.IsNullOrEmpty(_core.Store.Config.gameHash))
            {
                _core.Store.Config.gameHash = gh;
                _core.Store.Config.gameHashDate = DateTime.Now.ToString("s");
                _core.Store.Save();
                if (!_shotMode) ToastAt(L.T("toast.hashRecorded"));
                return 2;
            }
            return string.Equals(_core.Store.Config.gameHash, gh, StringComparison.OrdinalIgnoreCase) ? 3 : 4;
        }

        void RecordHashNow()
        {
            if (!_gameFound) return;
            string dir = _gameDir;
            Task.Run(delegate
            {
                string gh = "";
                try { gh = LauncherCore.HashFile(_core.GameExeFromDir(dir)); } catch { }
                Dispatcher.BeginInvoke(new Action(delegate
                {
                    if (gh.Length > 0)
                    {
                        _gameHash = gh;
                        _core.Store.Config.gameHash = gh;
                        _core.Store.Config.gameHashDate = DateTime.Now.ToString("s");
                        _core.Store.Save();
                        _gameHashState = 3;
                        BuildBadges();
                        ToastAt(L.T("toast.hashRecorded"));
                    }
                }));
            });
        }

        void StartFind()
        {
            if (_scanning) return;
            string quick = _core.QuickFindGame();
            if (quick.Length > 0)
            {
                SetGameDir(quick, true);
                InitManifest();
                ToastAt(L.T("toast.gameFound"));
                RefreshHashes(false);
                return;
            }
            _scanning = true;
            _scanCts = new CancellationTokenSource();
            BtnAutoFind.IsEnabled = false;
            UpdateFindStatus();
            BuildBadges();
            var ct = _scanCts.Token;
            Task.Run(delegate
            {
                long scanned = 0;
                string dir = _core.ScanForGame(delegate(string d)
                {
                    _lastFindDir = d;
                    Dispatcher.BeginInvoke(new Action(delegate
                    {
                        if (_scanning) UpdateFindStatus();
                    }));
                }, ct, out scanned);
                Dispatcher.BeginInvoke(new Action(delegate
                {
                    _scanning = false;
                    BtnAutoFind.IsEnabled = true;
                    if (dir.Length > 0)
                    {
                        SetGameDir(dir, true);
                        InitManifest();
                        ToastAt(L.T("toast.gameFound"));
                        RefreshHashes(false);
                    }
                    else
                    {
                        UpdateFindStatus();
                        BuildBadges();
                        if (!ct.IsCancellationRequested)
                            MessageBox.Show(this, L.T("dialog.notFoundScan"), L.T("dialog.error"), MessageBoxButton.OK, MessageBoxImage.Information);
                    }
                }));
            });
        }

        void BrowseGame()
        {
            try
            {
                var dlg = new WinForms.FolderBrowserDialog();
                dlg.Description = L.T("dialog.browse");
                dlg.ShowNewFolderButton = false;
                if (_gameDir.Length > 0 && Directory.Exists(_gameDir)) dlg.SelectedPath = _gameDir;
                IntPtr hwnd = new WindowInteropHelper(this).Handle;
                var result = hwnd != IntPtr.Zero ? dlg.ShowDialog(new Win32Window(hwnd)) : dlg.ShowDialog();
                if (result != WinForms.DialogResult.OK) return;
                string dir = dlg.SelectedPath;
                if (!File.Exists(_core.GameExeFromDir(dir)))
                {
                    MessageBox.Show(this, L.T("dialog.noGame"), L.T("dialog.error"), MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }
                SetGameDir(dir, true);
                ToastedFound();
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, ex.Message, L.T("dialog.error"), MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        void ToastedFound()
        {
            ToastAt(L.T("toast.gameFound"));
            InitManifest();
            RefreshHashes(false);
        }

        void ToggleLaunch()
        {
            if (_running || _external)
            {
                StopGame();
                return;
            }
            if (_starting || _stopping) return;
            if (!_gameFound)
            {
                MessageBox.Show(this, L.T("launch.notFound"), L.T("dialog.error"), MessageBoxButton.OK, MessageBoxImage.Information);
                StartFind();
                return;
            }
            var existing = _core.FindRunningLarp();
            if (existing != null)
            {
                _external = true; _externalPid = existing.Id;
                UpdateLaunchUi();
                return;
            }
            if (!File.Exists(_core.LarpExe))
            {
                if (MessageBox.Show(this, L.T("dialog.larpMissing"), L.T("settings.title"), MessageBoxButton.YesNo, MessageBoxImage.Question) == MessageBoxResult.Yes)
                    OpenBuildDownloader();
                return;
            }

            try
            {
                _starting = true;
                UpdateLaunchUi();
                _lastExitCode = -2;
                _proc = _core.StartGame(_gameDir, OnGameLine, OnGameExit);
                _startedAt = DateTime.Now;
                _running = true;
                _starting = false;
                if (_core.Store.Config.minimizeOnLaunch) WindowState = WindowState.Minimized;
                UpdateLaunchUi();
            }
            catch (Exception ex)
            {
                _starting = false;
                _running = false;
                _startedAt = DateTime.MinValue;
                UpdateLaunchUi();
                MessageBox.Show(this, L.F("launch.failed", ex.Message), L.T("dialog.error"), MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        void OnGameLine(string line) { }

        void OnGameExit(int code)
        {
            Dispatcher.BeginInvoke(new Action(delegate
            {
                _running = false;
                _proc = null;
                _lastExitCode = code;
                _startedAt = DateTime.MinValue;
                _stopping = false;
                UpdateLaunchUi();
            }));
        }

        void StopGame()
        {
            if (_stopping) return;
            _stopping = true;
            UpdateLaunchUi();
            var proc = _proc;
            int pid = _externalPid;
            Task.Run(delegate
            {
                if (proc != null) StopProcess(proc);
                else
                {
                    Process p = null;
                    if (pid != 0) { try { p = Process.GetProcessById(pid); } catch { } }
                    if (p == null) p = _core.FindRunningLarp();
                    if (p != null) StopProcess(p);
                }
                Dispatcher.BeginInvoke(new Action(delegate
                {
                    _stopping = false;
                    if (proc != null)
                    {
                        _running = false;
                        _proc = null;
                        _startedAt = DateTime.MinValue;
                    }
                    _external = false;
                    _externalPid = 0;
                    UpdateLaunchUi();
                }));
            });
        }

        static void StopProcess(Process p)
        {
            try
            {
                if (p.CloseMainWindow())
                {
                    if (p.WaitForExit(6000)) return;
                }
            }
            catch { }
            try
            {
                if (!p.HasExited)
                {
                    p.Kill();
                    p.WaitForExit(4000);
                }
            }
            catch { }
        }

        void UpdateLaunchUi()
        {
            try
            {
                bool running = _running || _external;
                BtnLaunch.Style = (Style)_root.Resources[running ? "StopButton" : "LaunchButton"];
                LaunchText.Text = running ? L.T("launch.stop") : L.T("launch.start");
                LaunchSub.Text = running ? L.T("launch.stopSub") : L.T("launch.startSub");
                var fg = running ? _pal.LaunchFgRun : _pal.LaunchFgIdle;
                LaunchText.Foreground = fg;
                LaunchSub.Foreground = fg;
                LaunchGlyph.Fill = fg;
                LaunchGlyph.Data = Geometry.Parse(running ? "M0,0 L12,0 L12,12 L0,12 Z" : "M0,0 L13,7.5 L0,15 Z");
                LaunchGlyph.Width = 13;
                LaunchGlyph.Height = running ? 12 : 15;
                RunDot.Fill = new SolidColorBrush(running ? _pal.Red : _pal.Green);
                if (_starting) RunStatus.Text = L.T("launch.starting");
                else if (_stopping) RunStatus.Text = L.T("launch.stopping");
                else if (running) RunStatus.Text = L.T("launch.running");
                else if (_lastExitCode >= 0) RunStatus.Text = L.F("launch.exited", _lastExitCode);
                else RunStatus.Text = L.T("launch.ready");
                if (!running) ElapsedText.Text = "";
                if (running)
                {
                    if (_pulse == null)
                    {
                        var a = new DoubleAnimation(0.35, 1.0, TimeSpan.FromMilliseconds(850));
                        a.AutoReverse = true;
                        a.RepeatBehavior = RepeatBehavior.Forever;
                        _pulse = a;
                    }
                    RunDot.BeginAnimation(UIElement.OpacityProperty, _pulse);
                }
                else
                {
                    RunDot.BeginAnimation(UIElement.OpacityProperty, null);
                    RunDot.Opacity = 1;
                    _pulse = null;
                }
            }
            catch { }
        }

        void OpenFolder(string path)
        {
            try
            {
                if (Directory.Exists(path)) Process.Start("explorer.exe", "\"" + path + "\"");
            }
            catch { }
        }

        // ---- shot mode ----

        public void PrepareShot()
        {
            L.Lang = _lang;
            if (Array.IndexOf(Tabs, _opts.ShotTab) >= 0) _tab = _opts.ShotTab;
            if (_gameDir.Length == 0)
            {
                var q = _core.QuickFindGame();
                if (q.Length > 0) SetGameDir(q, false);
            }
            InitManifest();
            ApplyLanguage();
            RefreshHashes(true);
            _running = false; _external = false; _starting = false; _stopping = false;
            _lastExitCode = -2;
            UpdateLaunchUi();
            Toast.Opacity = 0;
        }

        public void RenderShot(string path, double scale)
        {
            double w = _opts.Width, h = _opts.Height;
            _root.Width = w;
            _root.Height = h;
            _root.Measure(new Size(w, h));
            _root.Arrange(new Rect(0, 0, w, h));
            _root.UpdateLayout();
            var rtb = new RenderTargetBitmap((int)Math.Round(w * scale), (int)Math.Round(h * scale), 96 * scale, 96 * scale, PixelFormats.Pbgra32);
            rtb.Render(_root);
            var enc = new PngBitmapEncoder();
            enc.Frames.Add(BitmapFrame.Create(rtb));
            using (var fs = File.Create(path)) enc.Save(fs);
        }

        [DllImport("dwmapi.dll")]
        static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);

        sealed class Win32Window : WinForms.IWin32Window
        {
            public IntPtr Handle { get; private set; }
            public Win32Window(IntPtr h) { Handle = h; }
        }
    }
}

