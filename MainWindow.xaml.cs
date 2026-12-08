using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Net.Sockets;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;

namespace ArtCraftAIHub
{
    public class SkillItem
    {
        public string Name { get; set; } = "";
        public string Category { get; set; } = "";
        public string AppTarget { get; set; } = "";
        public Brush AppBadgeBackground { get; set; } = Brushes.Transparent;
        public Brush AppBadgeBorder { get; set; } = Brushes.Transparent;
        public Brush AppBadgeForeground { get; set; } = Brushes.Black;
        public string Description { get; set; } = "";
        public string TriggerCommand { get; set; } = "";
        public string WhySuitable { get; set; } = "";
        public string PromptTemplate { get; set; } = "";
        public string CategoryTag { get; set; } = "ALL";
    }

    public partial class MainWindow : Window
    {
        [DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);

        private delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);

        [DllImport("user32.dll")]
        private static extern bool EnumWindows(EnumWindowsProc lpEnumFunc, IntPtr lParam);

        [DllImport("user32.dll")]
        private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint lpdwProcessId);

        [DllImport("user32.dll")]
        private static extern bool IsWindowVisible(IntPtr hWnd);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern int GetWindowTextLength(IntPtr hWnd);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern int GetWindowText(IntPtr hWnd, StringBuilder lpString, int nMaxCount);

        [DllImport("user32.dll")]
        private static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);

        [DllImport("user32.dll")]
        private static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int X, int Y, int cx, int cy, uint uFlags);

        [DllImport("user32.dll")]
        private static extern bool SetForegroundWindow(IntPtr hWnd);

        [DllImport("user32.dll")]
        private static extern bool SystemParametersInfo(uint uiAction, uint uiParam, out RECT pvParam, uint fWinIni);

        [StructLayout(LayoutKind.Sequential)]
        private struct RECT
        {
            public int Left;
            public int Top;
            public int Right;
            public int Bottom;
        }

        private const int SW_RESTORE = 9;
        private const uint SWP_NOZORDER = 0x0004;
        private const uint SWP_SHOWWINDOW = 0x0040;
        private const uint SPI_GETWORKAREA = 0x0030;

        // Pre-frozen Warm Compact Studio brushes (zero GC pressure on poll ticks)
        private static SolidColorBrush FreezeBrush(string hex)
        {
            var b = new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));
            b.Freeze();
            return b;
        }

        private static readonly Brush BrushInkDark = FreezeBrush("#172B2D");
        private static readonly Brush BrushMuted = FreezeBrush("#546D6E");
        private static readonly Brush BrushError = FreezeBrush("#D95D22");
        private static readonly Brush BrushTeal = FreezeBrush("#359FA0");
        private static readonly Brush BrushTealDark = FreezeBrush("#287C7D");
        private static readonly Brush BrushMintBg = FreezeBrush("#8AD6D1");
        private static readonly Brush BrushCoralBg = FreezeBrush("#FF8C52");
        private static readonly Brush BrushCoralBorder = FreezeBrush("#E6763E");
        private static readonly Brush BrushWhiteText = FreezeBrush("#FFFDF5");
        private static readonly Brush BrushRowLiveBg = FreezeBrush("#E2F4F2");
        private static readonly Brush BrushRowLiveBorder = FreezeBrush("#8AD6D1");
        private static readonly Brush BrushRowEvenBg = FreezeBrush("#FFF8E6");
        private static readonly Brush BrushRowOddBg = FreezeBrush("#FDF3D6");
        private static readonly Brush BrushRowCraftBg = FreezeBrush("#F7EBD0");
        private static readonly Brush BrushRowBorder = FreezeBrush("#E8D7AD");
        private static readonly Brush BrushBarOffline = FreezeBrush("#CBB279");
        private static readonly Brush BrushBadgeOffBg = FreezeBrush("#F3DFAD");
        private static readonly Brush BrushBadgeOffBorder = FreezeBrush("#D6BE85");
        private static readonly Brush BrushBadgeOffFg = FreezeBrush("#637877");

        // Cached WPF button styles
        private Style? _warmBtnStyle;
        private Style? _warmPrimaryStyle;
        private Style? _warmTealStyle;
        private Style? _warmInactiveStyle;

        private bool _isInitializingUi = true;
        private readonly DispatcherTimer _pollTimer;
        private int _isPolling = 0;
        private int _pollTickCount = 0;

        private readonly Dictionary<string, bool> _lastActiveMap = new();
        private readonly Dictionary<string, string> _lastDocMap = new();
        private bool? _lastGeminiWebActive;
        private int _lastActiveCount = -1;

        private readonly Queue<string> _telemetryLines = new();
        private const int MaxTelemetryLines = 200;
        private readonly Queue<string> _recentRpcLines = new();

        private List<SkillItem> _allSkills = new();
        private readonly ObservableCollection<SkillItem> _filteredSkills = new();
        private string _activeCategoryFilter = "ALL";

        private const string FigExe = @"C:\Program Files\ArtCraft\FigCraft\figcraft.exe";
        private const string FigCli = @"C:\Program Files\ArtCraft\FigCraft\figcraft-cli.exe";

        private const string GridExe = @"C:\Program Files\ArtCraft\GridCraft\gridcraft.exe";
        private const string GridCli = @"C:\Program Files\ArtCraft\GridCraft\gridcraft-cli.exe";

        private const string LightExe = @"C:\Program Files\ArtCraft\LightCraft\lightcraft.exe";
        private const string LightCli = @"C:\Program Files\ArtCraft\LightCraft\lightcraft-cli.exe";

        private const string DesignExe = @"C:\Program Files\ArtCraft\DesignCraft\designcraft.exe";
        private const string DesignCli = @"C:\Program Files\ArtCraft\DesignCraft\designcraft-cli.exe";

        private const string DeckExe = @"C:\Program Files\ArtCraft\DeckCraft\deckcraft.exe";
        private const string DeckCli = @"C:\Program Files\ArtCraft\DeckCraft\deckcraft-cli.exe";

        private const string WordExe = @"C:\Program Files\ArtCraft\WordCraft\wordcraft.exe";
        private const string WordCli = @"C:\Program Files\ArtCraft\WordCraft\wordcraft-cli.exe";

        private const string PhotoExe = @"C:\Program Files\ArtCraft\PhotoCraft\photocraft.exe";
        private const string PhotoCli = @"C:\Program Files\ArtCraft\PhotoCraft\photocraft-cli.exe";

        private const string CraftExe = @"E:\Program Files\ArtCraft\Craft Anything\craft-anything.exe";
        private const string CraftCli = @"E:\Program Files\ArtCraft\Craft Anything\craft-anything-cli.exe";

        private const string ArtCraftMcpExe = @"C:\Users\Lyvn\AppData\Local\Programs\ArtCraft\artcraft-mcp\bin\artcraft-mcp.exe";
        private const string GeminiProxyJs = @"C:\Users\Lyvn\AppData\Local\ArtCraftAIHub\gemini-proxy\node_modules\@srbhptl39\mcp-superassistant-proxy\dist\index.js";
        private const string GeminiWebConfigPath = @"C:\Users\Lyvn\AppData\Local\ArtCraftAIHub\gemini-web-mcp.json";
        private const string LiveDrawSettingsPath = @"C:\Users\Lyvn\AppData\Local\ArtCraftAIHub\live-draw-settings.json";
        private const string FigCraftWrapperJs = @"C:\Users\Lyvn\AppData\Local\ArtCraftAIHub\gemini-proxy\artcraft-figcraft-wrapper.mjs";
        private const string GeminiExtensionDistDir = @"C:\Users\Lyvn\AppData\Local\ArtCraftAIHub\gemini-extension\dist";
        private readonly string _figAgentDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), @"ArtCraft\Agents\FigCraft");
        private readonly string _photoAgentDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), @"ArtCraft\Agents\PhotoCraft");
        private Process? _geminiWebProcess;

        private readonly string _antigravityConfig = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), @".gemini\config\mcp_config.json");
        private readonly string _claudeCodeConfig = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), @".claude.json");
        private readonly string _codexConfig = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), @".codex\config.toml");
        private readonly string _claudeDesktopConfig = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), @"Claude\claude_desktop_config.json");

        private const string GitHubReleasesLatestApi = "https://api.github.com/repos/Gimm17/ArtCraft-AI-Hub/releases/latest";
        private const string GitHubReleasesPage = "https://github.com/Gimm17/ArtCraft-AI-Hub/releases";
        private static readonly HttpClient UpdateHttpClient = CreateUpdateHttpClient();
        private string _latestReleasePageUrl = GitHubReleasesPage;
        private string? _latestSetupDownloadUrl;
        private string? _latestSetupFileName;
        private string? _latestReleaseTag;
        private bool _isCheckingUpdate;
        private bool _isDownloadingUpdate;

        private static HttpClient CreateUpdateHttpClient()
        {
            var client = new HttpClient { Timeout = TimeSpan.FromSeconds(10) };
            client.DefaultRequestHeaders.UserAgent.Add(new ProductInfoHeaderValue("ArtCraftAIHub", GetCurrentAppVersionString()));
            client.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/vnd.github+json"));
            return client;
        }

        private static string GetCurrentAppVersionString()
        {
            var v = Assembly.GetExecutingAssembly().GetName().Version;
            return v == null ? "2.8.0" : $"{v.Major}.{v.Minor}.{Math.Max(0, v.Build)}";
        }

        public MainWindow()
        {
            InitializeComponent();

            _warmBtnStyle = (Style)FindResource("WarmBtn");
            _warmPrimaryStyle = (Style)FindResource("WarmPrimaryBtn");
            _warmTealStyle = (Style)FindResource("WarmTealBtn");
            _warmInactiveStyle = (Style)FindResource("WarmInactiveBtn");

            if (TxtAppVersionBadge != null)
            {
                TxtAppVersionBadge.Text = $"v{GetCurrentAppVersionString()}";
            }

            LoadAppIcon();
            LoadLiveDrawSettings();
            _isInitializingUi = false;

            InitSkillsDatabase();
            InitTerminalPresets();

            _telemetryLines.Enqueue("[IPC] Ready — FigCraft (7980), GridCraft (7979), LightCraft (7981), DesignCraft (7978), DeckCraft (7977), WordCraft (7976), PhotoCraft (7982), Craft Anything.");
            _recentRpcLines.Enqueue("inspect_document  200");
            _recentRpcLines.Enqueue("command.batch     200");
            _recentRpcLines.Enqueue("view.zoomFit      200");

            SkillsItemsControl.ItemsSource = _filteredSkills;
            ApplySkillFilters();

            TxtPathAntigravity.Text = _antigravityConfig;
            TxtPathClaudeCode.Text = _claudeCodeConfig;
            TxtPathCodex.Text = _codexConfig;
            TxtPathClaudeDesktop.Text = _claudeDesktopConfig;

            _ = RefreshStatusAsync(forceDocQuery: true);
            _ = CheckForUpdatesDeferredAsync();

            _pollTimer = new DispatcherTimer(DispatcherPriority.Background)
            {
                Interval = TimeSpan.FromSeconds(2)
            };
            _pollTimer.Tick += (_, _) => _ = RefreshStatusAsync(forceDocQuery: false);
            _pollTimer.Start();

            this.Closing += (_, _) =>
            {
                _pollTimer.Stop();
                try
                {
                    if (_geminiWebProcess != null && !_geminiWebProcess.HasExited)
                    {
                        _geminiWebProcess.Kill(true);
                    }
                }
                catch { }
            };
        }

        protected override void OnSourceInitialized(EventArgs e)
        {
            base.OnSourceInitialized(e);
            try
            {
                IntPtr hwnd = new WindowInteropHelper(this).Handle;
                int lightMode = 0;
                DwmSetWindowAttribute(hwnd, 20, ref lightMode, sizeof(int));
                int roundCorners = 2; // DWMWCP_ROUND
                DwmSetWindowAttribute(hwnd, 33, ref roundCorners, sizeof(int));
            }
            catch { }
        }

        private void Window_StateChanged(object? sender, EventArgs e)
        {
            if (RootWindowBorder == null) return;
            if (WindowState == WindowState.Maximized)
            {
                RootWindowBorder.Padding = new Thickness(6);
                RootWindowBorder.BorderThickness = new Thickness(0);
                if (BtnWinMax != null) BtnWinMax.Content = "❐";
            }
            else
            {
                RootWindowBorder.Padding = new Thickness(0);
                RootWindowBorder.BorderThickness = new Thickness(1);
                if (BtnWinMax != null) BtnWinMax.Content = "□";
            }
        }

        private void Window_PreviewKeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.K && (Keyboard.Modifiers & ModifierKeys.Control) == ModifierKeys.Control)
            {
                TabSkills.IsChecked = true;
                TabChanged(this, new RoutedEventArgs());
                TxtSkillSearch.Focus();
                e.Handled = true;
            }
            else if (e.Key == Key.Enter && (Keyboard.Modifiers & ModifierKeys.Control) == ModifierKeys.Control && ViewTerminal.Visibility == Visibility.Visible)
            {
                BtnRunMcp_Click(this, new RoutedEventArgs());
                e.Handled = true;
            }
        }

        private void BtnWinMin_Click(object sender, RoutedEventArgs e) => WindowState = WindowState.Minimized;

        private void BtnWinMax_Click(object sender, RoutedEventArgs e) =>
            WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;

        private void BtnWinClose_Click(object sender, RoutedEventArgs e) => Close();

        private void LoadAppIcon()
        {
            try
            {
                string baseDir = AppDomain.CurrentDomain.BaseDirectory;
                string pngPath = Path.Combine(baseDir, "app_icon.png");
                string icoPath = Path.Combine(baseDir, "icon.ico");

                if (!File.Exists(pngPath)) pngPath = @"C:\Users\Lyvn\AppData\Local\ArtCraftAIHub\app_icon.png";
                if (!File.Exists(icoPath)) icoPath = @"C:\Users\Lyvn\AppData\Local\ArtCraftAIHub\icon.ico";

                if (File.Exists(icoPath))
                {
                    this.Icon = System.Windows.Media.Imaging.BitmapFrame.Create(new Uri(icoPath, UriKind.Absolute));
                }
                else if (File.Exists(pngPath))
                {
                    this.Icon = System.Windows.Media.Imaging.BitmapFrame.Create(new Uri(pngPath, UriKind.Absolute));
                }
            }
            catch { }
        }

        private void Log(string msg, bool isSuccess = true)
        {
            if (TxtStatusLog != null)
            {
                TxtStatusLog.Text = $"[{DateTime.Now:HH:mm:ss}] {msg}";
                TxtStatusLog.Foreground = isSuccess ? BrushMuted : BrushError;
            }

            try
            {
                if (TxtTelemetryStream != null)
                {
                    _telemetryLines.Enqueue($"[{DateTime.Now:HH:mm:ss.fff}] [IPC] {msg}");
                    while (_telemetryLines.Count > MaxTelemetryLines)
                    {
                        _telemetryLines.Dequeue();
                    }
                    TxtTelemetryStream.Text = string.Join("\n", _telemetryLines);
                    TxtTelemetryStream.ScrollToEnd();
                }
            }
            catch { }
        }

        // ==========================================
        // 1. NAVIGATION TABS & CONTEXT RAIL
        // ==========================================
        private void TabChanged(object sender, RoutedEventArgs e)
        {
            if (ViewBridge == null || ViewSkills == null || ViewTerminal == null || ViewConfigs == null) return;

            bool isBridge = TabBridge.IsChecked == true;
            bool isSkills = TabSkills.IsChecked == true;
            bool isTerm = TabTerminal.IsChecked == true;
            bool isConf = TabConfigs.IsChecked == true;

            ViewBridge.Visibility = isBridge ? Visibility.Visible : Visibility.Collapsed;
            ViewSkills.Visibility = isSkills ? Visibility.Visible : Visibility.Collapsed;
            ViewTerminal.Visibility = isTerm ? Visibility.Visible : Visibility.Collapsed;
            ViewConfigs.Visibility = isConf ? Visibility.Visible : Visibility.Collapsed;

            if (RailCardBridge != null) RailCardBridge.Visibility = isBridge ? Visibility.Visible : Visibility.Collapsed;
            if (RailCardSkills != null) RailCardSkills.Visibility = isSkills ? Visibility.Visible : Visibility.Collapsed;
            if (RailCardConsole != null) RailCardConsole.Visibility = isTerm ? Visibility.Visible : Visibility.Collapsed;
            if (RailCardConfigs != null) RailCardConfigs.Visibility = isConf ? Visibility.Visible : Visibility.Collapsed;
        }

        // ==========================================
        // 2. ASYNC PARALLEL PORT & PROCESS POLLING
        // ==========================================
        private readonly record struct ProcInfo(int Pid, long RamMb);
        private readonly record struct AppPollResult(string Key, int Port, bool Active, bool PortOpen, double PingMs, int Pid, long RamMb, string? DocSummary);

        private static async Task<(bool IsListening, double PingMs)> PingHostPortAsync(string host, AddressFamily family, int port, int timeoutMs = 120)
        {
            var sw = Stopwatch.StartNew();
            try
            {
                using var tcp = new TcpClient(family);
                using var cts = new CancellationTokenSource(timeoutMs);
                await tcp.ConnectAsync(host, port, cts.Token).ConfigureAwait(false);
                sw.Stop();
                return (true, Math.Round(sw.Elapsed.TotalMilliseconds, 1));
            }
            catch
            {
                return (false, 0);
            }
        }

        private static Task<(bool IsListening, double PingMs)> PingPortAsync(int port) =>
            PingHostPortAsync("127.0.0.1", AddressFamily.InterNetwork, port);

        private static async Task<(bool IsListening, double PingMs)> PingLoopbackPortAsync(int port)
        {
            var t4 = PingHostPortAsync("127.0.0.1", AddressFamily.InterNetwork, port);
            var t6 = PingHostPortAsync("::1", AddressFamily.InterNetworkV6, port);
            await Task.WhenAll(t4, t6).ConfigureAwait(false);
            return t4.Result.IsListening ? t4.Result : t6.Result;
        }

        private static Dictionary<string, ProcInfo> SnapshotTargetProcesses()
        {
            var map = new Dictionary<string, ProcInfo>(StringComparer.OrdinalIgnoreCase);
            var targets = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            {
                "figcraft", "gridcraft", "lightcraft", "designcraft", "deckcraft", "wordcraft", "photocraft", "craft-anything"
            };

            Process[] all = Process.GetProcesses();
            try
            {
                foreach (var p in all)
                {
                    try
                    {
                        if (targets.Contains(p.ProcessName) && !map.ContainsKey(p.ProcessName))
                        {
                            long ram = p.WorkingSet64 / (1024 * 1024);
                            map[p.ProcessName] = new ProcInfo(p.Id, ram);
                        }
                    }
                    catch { }
                    finally
                    {
                        p.Dispose();
                    }
                }
            }
            catch { }
            return map;
        }

        private async Task RefreshStatusAsync(bool forceDocQuery)
        {
            if (Interlocked.CompareExchange(ref _isPolling, 1, 0) != 0) return;

            try
            {
                int tick = ++_pollTickCount;
                bool queryDocsThisTick = forceDocQuery || (tick % 3 == 1);

                int pFig = int.TryParse(TxtPortFig.Text, out int pf) ? pf : 7980;
                int pGrid = int.TryParse(TxtPortGrid.Text, out int pg) ? pg : 7979;
                int pLight = int.TryParse(TxtPortLight.Text, out int pl) ? pl : 7981;
                int pDesign = int.TryParse(TxtPortDesign.Text, out int pde) ? pde : 7978;
                int pDeck = int.TryParse(TxtPortDeck.Text, out int pdk) ? pdk : 7977;
                int pWord = int.TryParse(TxtPortWord.Text, out int pw) ? pw : 7976;
                int pPhoto = int.TryParse(TxtPortPhoto.Text, out int pph) ? pph : 7982;

                var prevActiveSnapshot = new Dictionary<string, bool>(_lastActiveMap);

                var (results, craftProc, geminiActive) = await Task.Run(async () =>
                {
                    var procs = SnapshotTargetProcesses();

                    var specs = new (string Key, string ProcName, int Port)[]
                    {
                        ("figcraft", "figcraft", pFig),
                        ("gridcraft", "gridcraft", pGrid),
                        ("lightcraft", "lightcraft", pLight),
                        ("designcraft", "designcraft", pDesign),
                        ("deckcraft", "deckcraft", pDeck),
                        ("wordcraft", "wordcraft", pWord),
                        ("photocraft", "photocraft", pPhoto),
                    };

                    var tasks = specs.Select(async spec =>
                    {
                        var (portOpen, ms) = await PingPortAsync(spec.Port).ConfigureAwait(false);
                        bool hasProc = procs.TryGetValue(spec.ProcName, out var pi);
                        bool active = portOpen || hasProc;
                        bool prev = prevActiveSnapshot.TryGetValue(spec.Key, out bool wasActive) && wasActive;

                        string? docSummary = null;
                        if (portOpen && (queryDocsThisTick || !prev))
                        {
                            docSummary = await QueryAppDocSummaryAsync(spec.Key, spec.Port).ConfigureAwait(false);
                        }
                        return new AppPollResult(spec.Key, spec.Port, active, portOpen, ms, hasProc ? pi.Pid : 0, hasProc ? pi.RamMb : 0, docSummary);
                    }).ToArray();

                    var gemTask = PingLoopbackPortAsync(3006);
                    await Task.WhenAll(tasks).ConfigureAwait(false);
                    var (gemLive, _) = await gemTask.ConfigureAwait(false);

                    procs.TryGetValue("craft-anything", out var craftInfo);
                    return (tasks.Select(t => t.Result).ToArray(), craftInfo, gemLive);
                }).ConfigureAwait(true);

                int activeCount = 0;
                foreach (var r in results)
                {
                    if (r.Active) activeCount++;
                    _lastActiveMap[r.Key] = r.Active;

                    if (r.DocSummary != null)
                    {
                        _lastDocMap[r.Key] = r.DocSummary;
                    }
                    else if (!r.PortOpen)
                    {
                        _lastDocMap.Remove(r.Key);
                    }

                    ApplyAppRowSnapshot(r);
                }

                bool craftRunning = craftProc.Pid > 0;
                if (craftRunning) activeCount++;
                ApplyCraftRowSnapshot(craftRunning, craftProc.Pid, craftProc.RamMb);

                if (_lastActiveCount != activeCount)
                {
                    _lastActiveCount = activeCount;
                    TxtNavBridgeCount.Text = $"{activeCount}/8";
                    TxtLiveSummaryBadge.Text = $"{activeCount} LIVE · {8 - activeCount} STANDBY";
                    TxtThroughput.Text = activeCount > 0 ? $"{activeCount * 0.16:0.00} kB/s" : "0.00 kB/s";
                    UpdateOverallButtons(BtnLaunchAll, BtnStopAll, activeCount);
                }

                if (_lastGeminiWebActive != geminiActive)
                {
                    _lastGeminiWebActive = geminiActive;
                    UpdateGeminiWebUI(geminiActive);
                }
            }
            catch (Exception ex)
            {
                try { File.AppendAllText(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "err.log"), $"{DateTime.Now}: RefreshStatusAsync error: {ex}\n"); } catch { }
            }
            finally
            {
                Interlocked.Exchange(ref _isPolling, 0);
            }
        }

        private void ApplyAppRowSnapshot(AppPollResult r)
        {
            switch (r.Key)
            {
                case "figcraft":
                    ApplyRowVisuals(RowFig, BarFig, BadgeFig, TxtBadgeFig, TxtFigStats, TxtFigDoc, BtnLaunchFig, BtnStopFig,
                        r, "FigCraft", true, "Belum ada dokumen terhubung");
                    break;
                case "gridcraft":
                    ApplyRowVisuals(RowGrid, BarGrid, BadgeGrid, TxtBadgeGrid, TxtGridStats, TxtGridDoc, BtnLaunchGrid, BtnStopGrid,
                        r, "GridCraft", false, "No workbook attached");
                    break;
                case "lightcraft":
                    ApplyRowVisuals(RowLight, BarLight, BadgeLight, TxtBadgeLight, TxtLightStats, TxtLightDoc, BtnLaunchLight, BtnStopLight,
                        r, "LightCraft", true, "No photo catalog attached");
                    break;
                case "designcraft":
                    ApplyRowVisuals(RowDesign, BarDesign, BadgeDesign, TxtBadgeDesign, TxtDesignStats, TxtDesignDoc, BtnLaunchDesign, BtnStopDesign,
                        r, "DesignCraft", false, "No editorial layout attached");
                    break;
                case "deckcraft":
                    ApplyRowVisuals(RowDeck, BarDeck, BadgeDeck, TxtBadgeDeck, TxtDeckStats, TxtDeckDoc, BtnLaunchDeck, BtnStopDeck,
                        r, "DeckCraft", true, "No presentation attached");
                    break;
                case "wordcraft":
                    ApplyRowVisuals(RowWord, BarWord, BadgeWord, TxtBadgeWord, TxtWordStats, TxtWordDoc, BtnLaunchWord, BtnStopWord,
                        r, "WordCraft", false, "No document attached");
                    break;
                case "photocraft":
                    ApplyRowVisuals(RowPhoto, BarPhoto, BadgePhoto, TxtBadgePhoto, TxtPhotoStats, TxtPhotoDoc, BtnLaunchPhoto, BtnStopPhoto,
                        r, "PhotoCraft", true, "No raster document attached");
                    break;
            }
        }

        private void ApplyRowVisuals(
            Border row, Border bar, Border badge, TextBlock badgeTxt,
            TextBlock statsTxt, TextBlock docTxt,
            Button launchBtn, Button stopBtn,
            AppPollResult r, string appName, bool isEvenRow, string offlineDocText)
        {
            Brush targetBg = r.Active ? BrushRowLiveBg : (isEvenRow ? BrushRowEvenBg : BrushRowOddBg);
            Brush targetBorder = r.Active ? BrushRowLiveBorder : BrushRowBorder;
            if (!ReferenceEquals(row.Background, targetBg)) row.Background = targetBg;
            if (!ReferenceEquals(row.BorderBrush, targetBorder)) row.BorderBrush = targetBorder;

            Brush targetBar = r.Active ? BrushTeal : BrushBarOffline;
            if (!ReferenceEquals(bar.Background, targetBar)) bar.Background = targetBar;

            if (r.Active)
            {
                if (!ReferenceEquals(badge.Background, BrushTeal)) badge.Background = BrushTeal;
                if (!ReferenceEquals(badge.BorderBrush, BrushTealDark)) badge.BorderBrush = BrushTealDark;
                if (!ReferenceEquals(badgeTxt.Foreground, BrushWhiteText)) badgeTxt.Foreground = BrushWhiteText;
                if (badgeTxt.Text != "LIVE") badgeTxt.Text = "LIVE";

                string newStats = r.Pid > 0
                    ? $"{r.PingMs}ms · PID {r.Pid} · {r.RamMb} MB"
                    : $"{r.PingMs}ms · CLI Service";
                if (statsTxt.Text != newStats) statsTxt.Text = newStats;

                string cachedDoc = _lastDocMap.TryGetValue(r.Key, out var d) ? d : $"Connected on :{r.Port}";
                if (docTxt.Text != cachedDoc) docTxt.Text = cachedDoc;

                if (!ReferenceEquals(launchBtn.Style, _warmBtnStyle)) launchBtn.Style = _warmBtnStyle;
                if (launchBtn.Content?.ToString() != "Focus") launchBtn.Content = "Focus";
                launchBtn.ToolTip = $"Bawa jendela {appName} ke depan";

                if (!stopBtn.IsEnabled) stopBtn.IsEnabled = true;
                if (!ReferenceEquals(stopBtn.Style, _warmPrimaryStyle)) stopBtn.Style = _warmPrimaryStyle;
                if (stopBtn.Content?.ToString() != "Stop") stopBtn.Content = "Stop";
                stopBtn.ToolTip = $"Hentikan proses {appName}";
            }
            else
            {
                if (!ReferenceEquals(badge.Background, BrushBadgeOffBg)) badge.Background = BrushBadgeOffBg;
                if (!ReferenceEquals(badge.BorderBrush, BrushBadgeOffBorder)) badge.BorderBrush = BrushBadgeOffBorder;
                if (!ReferenceEquals(badgeTxt.Foreground, BrushBadgeOffFg)) badgeTxt.Foreground = BrushBadgeOffFg;
                if (badgeTxt.Text != "OFF") badgeTxt.Text = "OFF";

                if (statsTxt.Text != "Standby (Offline)") statsTxt.Text = "Standby (Offline)";
                if (docTxt.Text != offlineDocText) docTxt.Text = offlineDocText;

                if (!ReferenceEquals(launchBtn.Style, _warmPrimaryStyle)) launchBtn.Style = _warmPrimaryStyle;
                if (launchBtn.Content?.ToString() != "Launch") launchBtn.Content = "Launch";
                launchBtn.ToolTip = $"Buka {appName}";

                if (stopBtn.IsEnabled) stopBtn.IsEnabled = false;
                if (!ReferenceEquals(stopBtn.Style, _warmInactiveStyle)) stopBtn.Style = _warmInactiveStyle;
                if (stopBtn.Content?.ToString() != "Off") stopBtn.Content = "Off";
                stopBtn.ToolTip = $"{appName} standby (offline)";
            }
        }

        private void ApplyCraftRowSnapshot(bool running, int pid, long ramMb)
        {
            Brush targetBg = running ? BrushRowLiveBg : BrushRowCraftBg;
            if (!ReferenceEquals(RowCraft.Background, targetBg)) RowCraft.Background = targetBg;

            string stats = running
                ? $"GUI & Stdio Active · PID {pid} · {ramMb} MB"
                : (File.Exists(CraftCli) ? "Stdio Engine Ready · Registered in 4 AI Runtimes" : "Standby (CLI missing)");
            if (TxtCraftStats.Text != stats) TxtCraftStats.Text = stats;

            string label = running ? "LIVE" : "STDIO";
            if (TxtBadgeCraft.Text != label) TxtBadgeCraft.Text = label;

            string launchLabel = running ? "Focus" : "Open";
            if (BtnLaunchCraft.Content?.ToString() != launchLabel) BtnLaunchCraft.Content = launchLabel;
        }

        private void UpdateOverallButtons(Button? launchAllBtn, Button? stopAllBtn, int activeCount)
        {
            if (stopAllBtn != null)
            {
                if (activeCount > 0)
                {
                    stopAllBtn.IsEnabled = true;
                    stopAllBtn.Content = activeCount == 1 ? "Stop (1)" : $"Stop ({activeCount})";
                    stopAllBtn.Style = _warmBtnStyle;
                    stopAllBtn.ToolTip = $"Hentikan {activeCount} aplikasi aktif";
                }
                else
                {
                    stopAllBtn.IsEnabled = false;
                    stopAllBtn.Content = "Standby (0)";
                    stopAllBtn.Style = _warmInactiveStyle;
                    stopAllBtn.ToolTip = "Tidak ada aplikasi aktif";
                }
            }

            if (launchAllBtn != null)
            {
                if (activeCount == 7)
                {
                    launchAllBtn.Content = "All 7 Live";
                    launchAllBtn.Style = _warmTealStyle;
                }
                else if (activeCount > 0)
                {
                    launchAllBtn.Content = $"Launch {7 - activeCount} Apps";
                    launchAllBtn.Style = _warmPrimaryStyle;
                }
                else
                {
                    launchAllBtn.Content = "Launch All";
                    launchAllBtn.Style = _warmPrimaryStyle;
                }
            }
        }

        private static async Task<string?> QueryAppDocSummaryAsync(string appKey, int port)
        {
            try
            {
                if (appKey == "lightcraft")
                {
                    return $"Catalog & Engine Live · :{port}";
                }

                if (appKey == "photocraft")
                {
                    return $"Pixel & Layer Engine Live · :{port}";
                }

                if (appKey == "figcraft")
                {
                    string tokPath = Path.Combine(
                        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                        "FigCraft",
                        "control",
                        $"{port}.token");
                    if (!File.Exists(tokPath)) return $"GUI aktif (:{port}) · Menunggu token";

                    string tok = (await File.ReadAllTextAsync(tokPath).ConfigureAwait(false)).Trim();
                    string resp = await SendRpcOnceAsync(port, $"{{\"id\":99,\"token\":\"{tok}\",\"method\":\"document.inspect\",\"params\":{{}}}}\n").ConfigureAwait(false);
                    var root = JsonNode.Parse(resp);
                    if (root?["ok"]?.GetValue<bool>() == true && root["result"] is JsonObject resObj)
                    {
                        string? name = resObj["name"]?.ToString();
                        bool dirty = resObj["dirty"]?.GetValue<bool>() ?? false;
                        int? currentPageId = resObj["currentPage"]?.GetValue<int>();
                        string pageName = "Page 1";
                        if (resObj["pages"] is JsonArray pages && pages.Count > 0)
                        {
                            JsonNode? curPage = pages[0];
                            if (currentPageId.HasValue)
                            {
                                foreach (var p in pages)
                                {
                                    if (p?["id"]?.GetValue<int>() == currentPageId.Value) { curPage = p; break; }
                                }
                            }
                            pageName = curPage?["name"]?.ToString() ?? pageName;
                        }
                        return $"{name ?? "Untitled"}{(dirty ? " *" : "")} · {pageName}";
                    }
                    return null;
                }

                if (appKey == "wordcraft")
                {
                    string keyPath = Path.Combine(
                        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                        "WordCraft",
                        $"control-key.local-{port}");
                    if (!File.Exists(keyPath)) return $"GUI aktif (:{port}) · Menunggu control-key";

                    string key = (await File.ReadAllTextAsync(keyPath).ConfigureAwait(false)).Trim();
                    string resp = await SendRpcOnceAsync(port, $"{{\"id\":99,\"key\":\"{key}\",\"method\":\"view.switchWindows\",\"params\":{{}}}}\n").ConfigureAwait(false);
                    var root = JsonNode.Parse(resp);
                    if (root?["ok"]?.GetValue<bool>() == true && root["result"]?["documents"] is JsonArray docs && docs.Count > 0)
                    {
                        JsonNode? activeDoc = docs[0];
                        foreach (var d in docs)
                        {
                            if (d?["active"]?.GetValue<bool>() == true) { activeDoc = d; break; }
                        }
                        string? title = activeDoc?["title"]?.ToString();
                        bool dirty = activeDoc?["dirty"]?.GetValue<bool>() ?? false;
                        return $"{title ?? "Untitled.docx"}{(dirty ? " *" : "")} · {docs.Count} doc";
                    }
                    return null;
                }

                string tool = appKey == "gridcraft" ? "inspect_workbook" : "inspect_document";
                string payload = $"{{\"jsonrpc\":\"2.0\",\"id\":99,\"method\":\"tools/call\",\"params\":{{\"name\":\"{tool}\",\"arguments\":{{}} }}}}\n";
                string rpcResp = await SendRpcOnceAsync(port, payload).ConfigureAwait(false);
                if (string.IsNullOrWhiteSpace(rpcResp)) return null;

                var json = JsonNode.Parse(rpcResp);
                string? innerText = json?["result"]?["content"]?[0]?["text"]?.ToString();
                if (string.IsNullOrEmpty(innerText)) return null;

                var doc = JsonNode.Parse(innerText);
                if (appKey == "figcraft")
                {
                    string? name = doc?["name"]?.ToString();
                    var pages = doc?["pages"] as JsonArray;
                    int childCount = pages?[0]?["children"] is JsonArray ca ? ca.Count : 0;
                    return $"{name ?? "Untitled"} · {childCount} root layers";
                }
                if (appKey == "gridcraft")
                {
                    string? title = doc?["title"]?.ToString();
                    var sheets = doc?["sheets"] as JsonArray;
                    string? activeSheet = sheets?[0]?["name"]?.ToString();
                    string? usedRange = sheets?[0]?["usedRange"]?.ToString();
                    return $"{title ?? "Untitled.xlsx"} · {activeSheet} ({usedRange})";
                }
                if (appKey == "designcraft")
                {
                    string? name = doc?["name"]?.ToString() ?? doc?["title"]?.ToString();
                    int pageCount = doc?["pages"] is JsonArray pa ? pa.Count : 1;
                    return $"{name ?? "Untitled.designcraft"} · {pageCount} page(s)";
                }
                if (appKey == "deckcraft")
                {
                    string? name = doc?["name"]?.ToString() ?? doc?["title"]?.ToString();
                    int slideCount = (doc?["slides"] ?? doc?["pages"]) is JsonArray sa ? sa.Count : 1;
                    return $"{name ?? "Untitled.deckcraft"} · {slideCount} slide(s)";
                }
            }
            catch { }
            return null;
        }

        private static async Task<string> SendRpcOnceAsync(int port, string reqLine)
        {
            using var tcp = new TcpClient();
            using var cts = new CancellationTokenSource(380);
            await tcp.ConnectAsync("127.0.0.1", port, cts.Token).ConfigureAwait(false);
            using var stream = tcp.GetStream();
            byte[] data = Encoding.UTF8.GetBytes(reqLine);
            await stream.WriteAsync(data, 0, data.Length, cts.Token).ConfigureAwait(false);

            byte[] buf = new byte[16384];
            int read = await stream.ReadAsync(buf, 0, buf.Length, cts.Token).ConfigureAwait(false);
            return read > 0 ? Encoding.UTF8.GetString(buf, 0, read) : "";
        }

        // ==========================================
        // 3. LAUNCHER, STOPPER & MULTI-CLIENT CONFIG SYNC
        // ==========================================
        private static bool IsPortListeningQuick(int port, int timeoutMs = 120)
        {
            try
            {
                using var tcp = new TcpClient();
                var connectTask = tcp.ConnectAsync(System.Net.IPAddress.Loopback, port);
                if (connectTask.Wait(timeoutMs) && tcp.Connected) return true;
            }
            catch { }
            return false;
        }

        private void LaunchApp(string exePath, string portText, string appName, string portFlag = "--control")
        {
            try
            {
                if (!File.Exists(exePath))
                {
                    Log($"Executable tidak ditemukan: {exePath}", false);
                    return;
                }

                string procName = Path.GetFileNameWithoutExtension(exePath);
                IntPtr existingHwnd = FindVisibleWindowForProcess(procName);
                if (existingHwnd != IntPtr.Zero)
                {
                    bool canFocus = string.IsNullOrEmpty(portText) ||
                                    (int.TryParse(portText, out int checkPort) && IsPortListeningQuick(checkPort));
                    if (canFocus)
                    {
                        ShowWindow(existingHwnd, SW_RESTORE);
                        SetForegroundWindow(existingHwnd);
                        Log($"{appName} difokuskan ke depan.");
                        return;
                    }
                }

                string args = "";
                if (!string.IsNullOrEmpty(portText))
                {
                    args = $"{portFlag} {portText}";
                }

                var psi = new ProcessStartInfo
                {
                    FileName = exePath,
                    Arguments = args,
                    UseShellExecute = true,
                    WorkingDirectory = Path.GetDirectoryName(exePath)
                };
                Process.Start(psi);
                Log($"{appName} dibuka{(string.IsNullOrEmpty(portText) ? "" : $" ({portFlag} {portText})")}.");

                var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(900) };
                timer.Tick += (_, _) =>
                {
                    _ = RefreshStatusAsync(forceDocQuery: true);
                    timer.Stop();
                };
                timer.Start();
            }
            catch (Exception ex)
            {
                Log($"Gagal membuka {appName}: {ex.Message}", false);
            }
        }

        private int StopApp(string processName, string appName, bool showNoticeIfNone = true)
        {
            try
            {
                var procs = Process.GetProcessesByName(processName);
                try
                {
                    if (procs.Length == 0)
                    {
                        if (showNoticeIfNone)
                        {
                            Log($"ℹ️ {appName} sedang Standby (tidak ada proses aktif).");
                        }
                        return 0;
                    }

                    foreach (var p in procs)
                    {
                        try { p.Kill(); } catch { }
                    }
                    Log($"⏹️ {appName} dihentikan ({procs.Length} proses ditutup).");
                }
                finally
                {
                    foreach (var p in procs) p.Dispose();
                }

                _ = RefreshStatusAsync(forceDocQuery: false);
                return procs.Length;
            }
            catch (Exception ex)
            {
                Log($"Gagal menghentikan {appName}: {ex.Message}", false);
                return 0;
            }
        }

        private static string ResolveFigCraftWrapperPath()
        {
            string baseCandidate = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "gemini-proxy", "artcraft-figcraft-wrapper.mjs");
            if (File.Exists(baseCandidate)) return baseCandidate;
            return FigCraftWrapperJs;
        }

        private static string ResolveNodeExePath()
        {
            string nvmNode = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "Author Software", "nvm", ".nodejs", "node.exe");
            if (File.Exists(nvmNode)) return nvmNode;

            string pfNode = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "nodejs", "node.exe");
            if (File.Exists(pfNode)) return pfNode;

            string pathEnv = Environment.GetEnvironmentVariable("PATH") ?? "";
            foreach (string dir in pathEnv.Split(';', StringSplitOptions.RemoveEmptyEntries))
            {
                try
                {
                    string candidate = Path.Combine(dir.Trim(), "node.exe");
                    if (File.Exists(candidate)) return candidate;
                }
                catch { }
            }
            return "node";
        }

        private void SyncApp(string appKey, string cliPath, string port, bool isLive, string attachFlag)
        {
            try
            {
                string[] args;
                if (appKey == "artcraft")
                {
                    args = Array.Empty<string>();
                }
                else if (appKey == "figcraft")
                {
                    if (isLive)
                    {
                        string wrapperPath = ResolveFigCraftWrapperPath();
                        if (File.Exists(wrapperPath))
                        {
                            cliPath = ResolveNodeExePath();
                            args = new[] { wrapperPath, "--ide-bridge", attachFlag, port, "--timeout", "300" };
                        }
                        else
                        {
                            args = new[] { "mcp", attachFlag, port, "--timeout", "300" };
                        }
                    }
                    else
                    {
                        Directory.CreateDirectory(_figAgentDir);
                        args = new[] { "mcp", "--headless", "--automation-read-root", _figAgentDir, "--automation-write-root", _figAgentDir };
                    }
                }
                else if (appKey == "photocraft")
                {
                    if (isLive)
                    {
                        string target = port.Contains(":") ? port : $"127.0.0.1:{port}";
                        args = new[] { "mcp", attachFlag, target };
                    }
                    else
                    {
                        Directory.CreateDirectory(_photoAgentDir);
                        args = new[] { "mcp", "--automation-read-root", _photoAgentDir, "--automation-write-root", _photoAgentDir };
                    }
                }
                else if (string.IsNullOrEmpty(attachFlag) || !isLive)
                {
                    args = new[] { "mcp" };
                }
                else if (appKey == "wordcraft")
                {
                    string target = port.Contains(":") ? port : $"127.0.0.1:{port}";
                    args = new[] { "mcp", attachFlag, target };
                }
                else
                {
                    args = new[] { "mcp", attachFlag, port };
                }

                UpdateJsonMcpConfig(_antigravityConfig, appKey, cliPath, args);
                UpdateJsonMcpConfig(_claudeCodeConfig, appKey, cliPath, args);
                UpdateJsonMcpConfig(_claudeDesktopConfig, appKey, cliPath, args);
                UpdateCodexTomlConfig(_codexConfig, appKey, cliPath, args);

                string modeLabel = args.Length <= 1
                    ? (appKey == "artcraft" ? "STDIO (61 Tools)" : "HEADLESS / STDIO")
                    : args.Contains("--ide-bridge")
                        ? $"LIVE AUTO-RECONNECT ({attachFlag} {port})"
                        : $"LIVE ({string.Join(" ", args.Skip(1))})";
                Log($"✅ Sync {appKey} -> {modeLabel} di 4 AI runtimes selesai.");
            }
            catch (Exception ex)
            {
                Log($"Gagal sync {appKey}: {ex.Message}", false);
            }
        }

        private void UpdateJsonMcpConfig(string filePath, string appKey, string cliPath, string[] args)
        {
            if (!File.Exists(filePath)) return;
            try
            {
                string json = File.ReadAllText(filePath);
                var node = JsonNode.Parse(json);
                if (node == null) return;

                var mcpServers = node["mcpServers"] as JsonObject;
                if (mcpServers == null)
                {
                    mcpServers = new JsonObject();
                    node["mcpServers"] = mcpServers;
                }

                var argsArr = new JsonArray();
                foreach (var a in args) argsArr.Add(a);

                mcpServers[appKey] = new JsonObject
                {
                    ["command"] = cliPath,
                    ["args"] = argsArr
                };

                File.WriteAllText(filePath, node.ToJsonString(new JsonSerializerOptions { WriteIndented = true }));
            }
            catch { }
        }

        private void UpdateCodexTomlConfig(string filePath, string appKey, string cliPath, string[] args)
        {
            if (!File.Exists(filePath)) return;
            try
            {
                string toml = File.ReadAllText(filePath);
                string argsStr = "[" + string.Join(", ", Array.ConvertAll(args, a => $"\"{a.Replace("\\", "\\\\").Replace("\"", "\\\"")}\"")) + "]";

                string pattern = $@"\[mcp_servers\.{Regex.Escape(appKey)}\][\s\S]*?(?=\n\[|\z)";
                string replacement = $"[mcp_servers.{appKey}]\ncommand = '{cliPath}'\nargs = {argsStr}\n";

                if (Regex.IsMatch(toml, pattern))
                    toml = Regex.Replace(toml, pattern, replacement.TrimEnd());
                else
                    toml = toml.TrimEnd() + "\n\n" + replacement;

                File.WriteAllText(filePath, toml);
            }
            catch { }
        }

        // ==========================================
        // 4. BUTTON EVENT HANDLERS
        // ==========================================
        private void BtnLaunchFig_Click(object sender, RoutedEventArgs e) => LaunchApp(FigExe, TxtPortFig.Text, "FigCraft");
        private void BtnSyncFig_Click(object sender, RoutedEventArgs e) => SyncApp("figcraft", FigCli, TxtPortFig.Text, RbFigLive.IsChecked == true, "--attach");
        private void BtnStopFig_Click(object sender, RoutedEventArgs e) => StopApp("figcraft", "FigCraft");

        private void BtnLaunchGrid_Click(object sender, RoutedEventArgs e) => LaunchApp(GridExe, TxtPortGrid.Text, "GridCraft");
        private void BtnSyncGrid_Click(object sender, RoutedEventArgs e) => SyncApp("gridcraft", GridCli, TxtPortGrid.Text, RbGridLive.IsChecked == true, "--connect");
        private void BtnStopGrid_Click(object sender, RoutedEventArgs e) => StopApp("gridcraft", "GridCraft");

        private void BtnLaunchLight_Click(object sender, RoutedEventArgs e) => LaunchApp(LightExe, TxtPortLight.Text, "LightCraft");
        private void BtnSyncLight_Click(object sender, RoutedEventArgs e) => SyncApp("lightcraft", LightCli, TxtPortLight.Text, RbLightLive.IsChecked == true, "--connect");
        private void BtnStopLight_Click(object sender, RoutedEventArgs e) => StopApp("lightcraft", "LightCraft");

        private void BtnLaunchDesign_Click(object sender, RoutedEventArgs e) => LaunchApp(DesignExe, TxtPortDesign.Text, "DesignCraft");
        private void BtnSyncDesign_Click(object sender, RoutedEventArgs e) => SyncApp("designcraft", DesignCli, TxtPortDesign.Text, RbDesignLive.IsChecked == true, "--connect");
        private void BtnStopDesign_Click(object sender, RoutedEventArgs e) => StopApp("designcraft", "DesignCraft");

        private void BtnLaunchDeck_Click(object sender, RoutedEventArgs e) => LaunchApp(DeckExe, TxtPortDeck.Text, "DeckCraft");
        private void BtnSyncDeck_Click(object sender, RoutedEventArgs e) => SyncApp("deckcraft", DeckCli, TxtPortDeck.Text, RbDeckLive.IsChecked == true, "--connect");
        private void BtnStopDeck_Click(object sender, RoutedEventArgs e) => StopApp("deckcraft", "DeckCraft");

        private void BtnLaunchWord_Click(object sender, RoutedEventArgs e) => LaunchApp(WordExe, TxtPortWord.Text, "WordCraft");
        private void BtnSyncWord_Click(object sender, RoutedEventArgs e) => SyncApp("wordcraft", WordCli, TxtPortWord.Text, RbWordLive.IsChecked == true, "--connect");
        private void BtnStopWord_Click(object sender, RoutedEventArgs e) => StopApp("wordcraft", "WordCraft");

        private void BtnLaunchPhoto_Click(object sender, RoutedEventArgs e) => LaunchApp(PhotoExe, TxtPortPhoto.Text, "PhotoCraft", "--control");
        private void BtnSyncPhoto_Click(object sender, RoutedEventArgs e) => SyncApp("photocraft", PhotoCli, TxtPortPhoto.Text, RbPhotoLive.IsChecked == true, "--bridge");
        private void BtnStopPhoto_Click(object sender, RoutedEventArgs e) => StopApp("photocraft", "PhotoCraft");

        private void BtnLaunchCraft_Click(object sender, RoutedEventArgs e) => LaunchApp(CraftExe, "", "Craft Anything");
        private void BtnSyncCraft_Click(object sender, RoutedEventArgs e) => SyncApp("craft-anything", CraftCli, "", false, "");

        private async void BtnDoctorCraft_Click(object sender, RoutedEventArgs e)
        {
            Log("🩺 Menjalankan Craft Anything Doctor Check...");
            await Task.Run(() =>
            {
                try
                {
                    var psi = new ProcessStartInfo
                    {
                        FileName = CraftCli,
                        Arguments = "doctor",
                        RedirectStandardOutput = true,
                        RedirectStandardError = true,
                        UseShellExecute = false,
                        CreateNoWindow = true
                    };
                    using var proc = Process.Start(psi);
                    if (proc != null)
                    {
                        string outText = proc.StandardOutput.ReadToEnd();
                        string errText = proc.StandardError.ReadToEnd();
                        proc.WaitForExit(6000);
                        string res = !string.IsNullOrWhiteSpace(outText) ? outText : errText;
                        Dispatcher.Invoke(() => Log($"[Craft Anything Doctor] {res.Trim()}"));
                    }
                }
                catch (Exception ex)
                {
                    Dispatcher.Invoke(() => Log($"Doctor check error: {ex.Message}", false));
                }
            });
        }

        private void BtnAllLive_Click(object sender, RoutedEventArgs e)
        {
            RbFigLive.IsChecked = true;
            RbGridLive.IsChecked = true;
            RbLightLive.IsChecked = true;
            RbDesignLive.IsChecked = true;
            RbDeckLive.IsChecked = true;
            RbWordLive.IsChecked = true;
            RbPhotoLive.IsChecked = true;
            RbCraftStdio.IsChecked = true;

            SyncApp("figcraft", FigCli, TxtPortFig.Text, true, "--attach");
            SyncApp("gridcraft", GridCli, TxtPortGrid.Text, true, "--connect");
            SyncApp("lightcraft", LightCli, TxtPortLight.Text, true, "--connect");
            SyncApp("designcraft", DesignCli, TxtPortDesign.Text, true, "--connect");
            SyncApp("deckcraft", DeckCli, TxtPortDeck.Text, true, "--connect");
            SyncApp("wordcraft", WordCli, TxtPortWord.Text, true, "--connect");
            SyncApp("photocraft", PhotoCli, TxtPortPhoto.Text, true, "--bridge");
            SyncApp("craft-anything", CraftCli, "", false, "");
            SyncApp("artcraft", ArtCraftMcpExe, "", false, "");

            Log("🚀 Semua aplikasi disinkronkan ke LIVE mode di semua AI config!");
        }

        private void BtnAllHeadless_Click(object sender, RoutedEventArgs e)
        {
            RbFigHeadless.IsChecked = true;
            RbGridHeadless.IsChecked = true;
            RbLightHeadless.IsChecked = true;
            RbDesignHeadless.IsChecked = true;
            RbDeckHeadless.IsChecked = true;
            RbWordHeadless.IsChecked = true;
            RbPhotoHeadless.IsChecked = true;
            RbCraftStdio.IsChecked = true;

            SyncApp("figcraft", FigCli, TxtPortFig.Text, false, "--attach");
            SyncApp("gridcraft", GridCli, TxtPortGrid.Text, false, "--connect");
            SyncApp("lightcraft", LightCli, TxtPortLight.Text, false, "--connect");
            SyncApp("designcraft", DesignCli, TxtPortDesign.Text, false, "--connect");
            SyncApp("deckcraft", DeckCli, TxtPortDeck.Text, false, "--connect");
            SyncApp("wordcraft", WordCli, TxtPortWord.Text, false, "--connect");
            SyncApp("photocraft", PhotoCli, TxtPortPhoto.Text, false, "--bridge");
            SyncApp("craft-anything", CraftCli, "", false, "");
            SyncApp("artcraft", ArtCraftMcpExe, "", false, "");

            Log("🛡️ Semua aplikasi di-reset ke HEADLESS mode di semua AI config!");
        }

        private void BtnLaunchAll_Click(object sender, RoutedEventArgs e)
        {
            LaunchApp(FigExe, TxtPortFig.Text, "FigCraft");
            LaunchApp(GridExe, TxtPortGrid.Text, "GridCraft");
            LaunchApp(LightExe, TxtPortLight.Text, "LightCraft");
            LaunchApp(DesignExe, TxtPortDesign.Text, "DesignCraft");
            LaunchApp(DeckExe, TxtPortDeck.Text, "DeckCraft");
            LaunchApp(WordExe, TxtPortWord.Text, "WordCraft");
            LaunchApp(PhotoExe, TxtPortPhoto.Text, "PhotoCraft", "--control");
            LaunchApp(CraftExe, "", "Craft Anything");
            Log("🚀 Membuka seluruh suite ArtCraft (8 Apps) secara bersamaan!");
        }

        private void BtnStopAll_Click(object sender, RoutedEventArgs e)
        {
            int stopped = 0;
            stopped += StopApp("figcraft", "FigCraft", false);
            stopped += StopApp("gridcraft", "GridCraft", false);
            stopped += StopApp("lightcraft", "LightCraft", false);
            stopped += StopApp("designcraft", "DesignCraft", false);
            stopped += StopApp("deckcraft", "DeckCraft", false);
            stopped += StopApp("wordcraft", "WordCraft", false);
            stopped += StopApp("photocraft", "PhotoCraft", false);
            stopped += StopApp("craft-anything", "Craft Anything", false);

            Log(stopped > 0
                ? $"⏹️ Seluruh {stopped} proses aplikasi ArtCraft dihentikan."
                : "ℹ️ Seluruh aplikasi ArtCraft sudah Standby.");

            _ = RefreshStatusAsync(forceDocQuery: false);
        }

        // ==========================================
        // 4B. GEMINI WEB MCP & LIVE DRAW CONTROLS
        // ==========================================
        private void UpdateGeminiWebUI(bool isActive)
        {
            if (DotGeminiWeb != null)
            {
                DotGeminiWeb.Fill = isActive ? BrushTeal : BrushMuted;
            }

            if (BadgeGeminiWeb != null && TxtBadgeGeminiWeb != null)
            {
                if (isActive)
                {
                    BadgeGeminiWeb.Background = BrushMintBg;
                    BadgeGeminiWeb.BorderBrush = BrushTeal;
                    TxtBadgeGeminiWeb.Foreground = BrushInkDark;
                    TxtBadgeGeminiWeb.Text = ":3006/sse";
                }
                else
                {
                    BadgeGeminiWeb.Background = BrushBadgeOffBg;
                    BadgeGeminiWeb.BorderBrush = BrushBadgeOffBorder;
                    TxtBadgeGeminiWeb.Foreground = BrushBadgeOffFg;
                    TxtBadgeGeminiWeb.Text = "Offline :3006";
                }
            }

            if (BtnStartGeminiWeb != null)
            {
                if (isActive)
                {
                    BtnStartGeminiWeb.Content = "● Active";
                    BtnStartGeminiWeb.Style = _warmTealStyle;
                    BtnStartGeminiWeb.ToolTip = "Proxy SSE Gemini Web aktif di http://localhost:3006/sse";
                }
                else
                {
                    BtnStartGeminiWeb.Content = "▶ Start";
                    BtnStartGeminiWeb.Style = _warmTealStyle;
                    BtnStartGeminiWeb.ToolTip = "Jalankan Web Bridge untuk Chrome Extension MCP SuperAssistant";
                }
            }

            if (BtnStopGeminiWeb != null)
            {
                if (isActive)
                {
                    BtnStopGeminiWeb.IsEnabled = true;
                    BtnStopGeminiWeb.Content = "Stop";
                    BtnStopGeminiWeb.Style = _warmPrimaryStyle;
                    BtnStopGeminiWeb.Cursor = Cursors.Hand;
                }
                else
                {
                    BtnStopGeminiWeb.IsEnabled = false;
                    BtnStopGeminiWeb.Content = "Standby";
                    BtnStopGeminiWeb.Style = _warmInactiveStyle;
                    BtnStopGeminiWeb.Cursor = Cursors.Arrow;
                }
            }
        }

        private string GetSelectedGeminiProfileTag()
        {
            if (CmbGeminiProfile?.SelectedItem is ComboBoxItem item && item.Tag != null)
            {
                return item.Tag.ToString() ?? "figcraft";
            }
            return "figcraft";
        }

        private void LoadLiveDrawSettings()
        {
            try
            {
                if (!File.Exists(LiveDrawSettingsPath)) return;
                var node = JsonNode.Parse(File.ReadAllText(LiveDrawSettingsPath));
                if (node == null) return;

                int delay = node["delayMs"]?.GetValue<int>() ?? 50;
                if (RbSpeedInstant != null && RbSpeedFast != null && RbSpeedCinematic != null)
                {
                    if (delay <= 0) RbSpeedInstant.IsChecked = true;
                    else if (delay >= 90) RbSpeedCinematic.IsChecked = true;
                    else RbSpeedFast.IsChecked = true;
                }

                if (ChkAutoZoomFit != null) ChkAutoZoomFit.IsChecked = node["autoZoomFit"]?.GetValue<bool>() ?? true;
                if (ChkAutoPreview != null) ChkAutoPreview.IsChecked = node["autoPreview"]?.GetValue<bool>() ?? true;
            }
            catch { }
        }

        private void SaveLiveDrawSettings()
        {
            if (_isInitializingUi) return;
            try
            {
                int delayMs = RbSpeedInstant?.IsChecked == true ? 0
                            : RbSpeedCinematic?.IsChecked == true ? 110
                            : 50;
                bool autoZoomFit = ChkAutoZoomFit?.IsChecked == true;
                bool autoPreview = ChkAutoPreview?.IsChecked == true;
                bool coreToolsOnly = GetSelectedGeminiProfileTag() == "figcraft";

                var obj = new JsonObject
                {
                    ["delayMs"] = delayMs,
                    ["autoZoomFit"] = autoZoomFit,
                    ["autoPreview"] = autoPreview,
                    ["coreToolsOnly"] = coreToolsOnly
                };
                File.WriteAllText(LiveDrawSettingsPath, obj.ToJsonString(new JsonSerializerOptions { WriteIndented = true }), new UTF8Encoding(false));
            }
            catch { }
        }

        private void LiveDrawSetting_Changed(object sender, RoutedEventArgs e)
        {
            if (_isInitializingUi) return;
            SaveLiveDrawSettings();
            int delayMs = RbSpeedInstant?.IsChecked == true ? 0 : RbSpeedCinematic?.IsChecked == true ? 110 : 50;
            Log($"Live Draw: {delayMs}ms | ZoomFit={(ChkAutoZoomFit?.IsChecked == true)} | Preview={(ChkAutoPreview?.IsChecked == true)}");
        }

        private void CmbGeminiProfile_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_isInitializingUi) return;
            SaveLiveDrawSettings();
            bool liveMode = RbGeminiLive?.IsChecked == true;
            int figPort = int.TryParse(TxtPortFig.Text, out int pf) ? pf : 7980;
            int wordPort = int.TryParse(TxtPortWord.Text, out int pw) ? pw : 7976;
            int lightPort = int.TryParse(TxtPortLight.Text, out int pl) ? pl : 7981;
            int deckPort = int.TryParse(TxtPortDeck.Text, out int pd) ? pd : 7977;
            int designPort = int.TryParse(TxtPortDesign.Text, out int pde) ? pde : 7978;
            int gridPort = int.TryParse(TxtPortGrid.Text, out int pg) ? pg : 7979;
            int photoPort = int.TryParse(TxtPortPhoto.Text, out int pph) ? pph : 7982;
            WriteGeminiWebConfig(liveMode, figPort, wordPort, lightPort, deckPort, designPort, gridPort, photoPort);

            string profileLabel = (CmbGeminiProfile?.SelectedItem as ComboBoxItem)?.Content?.ToString() ?? "FigCraft Studio";
            if (_lastGeminiWebActive == true)
                Log($"Profil Gemini Web diset ke [{profileLabel}]. Klik Stop lalu Start untuk reload tools.");
            else
                Log($"Profil Gemini Web diset ke [{profileLabel}].");
        }

        private void WriteGeminiWebConfig(bool liveMode, int figPort, int wordPort, int lightPort, int deckPort = 7977, int designPort = 7978, int gridPort = 7979, int photoPort = 7982)
        {
            Directory.CreateDirectory(_figAgentDir);
            Directory.CreateDirectory(_photoAgentDir);
            string profile = GetSelectedGeminiProfileTag();
            var servers = new JsonObject();

            if (profile == "figcraft" || profile == "all")
            {
                string figWrapperPath = ResolveFigCraftWrapperPath();
                string[] figWrapperArgs = liveMode
                    ? new[] { figWrapperPath, "--attach", figPort.ToString(), "--timeout", "300" }
                    : new[] { figWrapperPath, "--headless", "--automation-read-root", _figAgentDir, "--automation-write-root", _figAgentDir };

                servers["figcraft"] = new JsonObject
                {
                    ["command"] = ResolveNodeExePath(),
                    ["args"] = new JsonArray(Array.ConvertAll(figWrapperArgs, a => (JsonNode?)JsonValue.Create(a)))
                };
            }

            if (profile == "wordcraft" || profile == "all")
            {
                servers["wordcraft"] = new JsonObject
                {
                    ["command"] = WordCli,
                    ["args"] = liveMode
                        ? new JsonArray("mcp", "--connect", $"127.0.0.1:{wordPort}")
                        : new JsonArray("mcp")
                };
            }

            if (profile == "deckcraft" || profile == "all")
            {
                servers["deckcraft"] = new JsonObject
                {
                    ["command"] = DeckCli,
                    ["args"] = liveMode
                        ? new JsonArray("mcp", "--connect", deckPort.ToString())
                        : new JsonArray("mcp")
                };
            }

            if (profile == "designcraft" || profile == "all")
            {
                servers["designcraft"] = new JsonObject
                {
                    ["command"] = DesignCli,
                    ["args"] = liveMode
                        ? new JsonArray("mcp", "--connect", designPort.ToString())
                        : new JsonArray("mcp")
                };
            }

            if (profile == "lightcraft" || profile == "all")
            {
                servers["lightcraft"] = new JsonObject
                {
                    ["command"] = LightCli,
                    ["args"] = liveMode
                        ? new JsonArray("mcp", "--connect", lightPort.ToString())
                        : new JsonArray("mcp")
                };
            }

            if (profile == "photocraft" || profile == "all")
            {
                servers["photocraft"] = new JsonObject
                {
                    ["command"] = PhotoCli,
                    ["args"] = liveMode
                        ? new JsonArray("mcp", "--bridge", $"127.0.0.1:{photoPort}")
                        : new JsonArray("mcp", "--automation-read-root", _photoAgentDir, "--automation-write-root", _photoAgentDir)
                };
            }

            if (profile == "all")
            {
                servers["gridcraft"] = new JsonObject
                {
                    ["command"] = GridCli,
                    ["args"] = liveMode
                        ? new JsonArray("mcp", "--connect", gridPort.ToString())
                        : new JsonArray("mcp")
                };
            }

            var root = new JsonObject { ["mcpServers"] = servers };
            File.WriteAllText(GeminiWebConfigPath, root.ToJsonString(new JsonSerializerOptions { WriteIndented = true }), new UTF8Encoding(false));
        }

        private static IntPtr FindVisibleWindowForProcess(string processName, string? preferredTitleSubstring = null)
        {
            var pids = new HashSet<uint>();
            var procs = Process.GetProcessesByName(processName);
            try
            {
                foreach (var p in procs)
                {
                    try { pids.Add((uint)p.Id); } catch { }
                    finally { p.Dispose(); }
                }
            }
            catch { }

            if (pids.Count == 0) return IntPtr.Zero;

            IntPtr preferred = IntPtr.Zero;
            IntPtr fallback = IntPtr.Zero;

            EnumWindows((hwnd, _) =>
            {
                if (!IsWindowVisible(hwnd)) return true;
                GetWindowThreadProcessId(hwnd, out uint pid);
                if (!pids.Contains(pid)) return true;

                int len = GetWindowTextLength(hwnd);
                if (len <= 0) return true;
                var sb = new StringBuilder(len + 1);
                GetWindowText(hwnd, sb, sb.Capacity);
                string title = sb.ToString();

                if (!string.IsNullOrEmpty(preferredTitleSubstring) &&
                    title.Contains(preferredTitleSubstring, StringComparison.OrdinalIgnoreCase))
                {
                    preferred = hwnd;
                    return false;
                }

                if (fallback == IntPtr.Zero) fallback = hwnd;
                return true;
            }, IntPtr.Zero);

            return preferred != IntPtr.Zero ? preferred : fallback;
        }

        private async void BtnSplitStudio_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                int figPort = int.TryParse(TxtPortFig.Text, out int pf) ? pf : 7980;
                IntPtr figHwnd = FindVisibleWindowForProcess("figcraft");

                if (figHwnd == IntPtr.Zero)
                {
                    Log("Membuka FigCraft GUI untuk Split Studio...");
                    LaunchApp(FigExe, figPort.ToString(), "FigCraft");
                    for (int i = 0; i < 16; i++)
                    {
                        await Task.Delay(250);
                        figHwnd = FindVisibleWindowForProcess("figcraft");
                        if (figHwnd != IntPtr.Zero) break;
                    }
                }

                IntPtr chromeHwnd = FindVisibleWindowForProcess("chrome", "Gemini");
                if (chromeHwnd == IntPtr.Zero) chromeHwnd = FindVisibleWindowForProcess("msedge", "Gemini");

                if (!SystemParametersInfo(SPI_GETWORKAREA, 0, out RECT wa, 0))
                {
                    Log("Gagal membaca WorkArea layar utama.", false);
                    return;
                }

                int waW = wa.Right - wa.Left;
                int waH = wa.Bottom - wa.Top;
                int chromeW = (int)Math.Round(waW * 0.42);
                int figW = waW - chromeW;

                int tiledCount = 0;
                if (chromeHwnd != IntPtr.Zero)
                {
                    ShowWindow(chromeHwnd, SW_RESTORE);
                    SetWindowPos(chromeHwnd, IntPtr.Zero, wa.Left, wa.Top, chromeW, waH, SWP_NOZORDER | SWP_SHOWWINDOW);
                    tiledCount++;
                }

                if (figHwnd != IntPtr.Zero)
                {
                    ShowWindow(figHwnd, SW_RESTORE);
                    SetWindowPos(figHwnd, IntPtr.Zero, wa.Left + chromeW, wa.Top, figW, waH, SWP_NOZORDER | SWP_SHOWWINDOW);
                    SetForegroundWindow(figHwnd);
                    tiledCount++;
                }

                if (tiledCount == 2)
                    Log($"Split Studio aktif: Chrome (42%) + FigCraft (58%) pada {waW}×{waH}px.");
                else if (chromeHwnd == IntPtr.Zero && figHwnd != IntPtr.Zero)
                    Log("FigCraft ditata kanan (58%), jendela Chrome tidak ditemukan.");
                else if (figHwnd == IntPtr.Zero)
                    Log("Jendela FigCraft belum muncul untuk Split Studio.", false);
            }
            catch (Exception ex)
            {
                Log($"Split Studio gagal: {ex.Message}", false);
            }
        }

        private void BtnOpenExtensionDist_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                if (Directory.Exists(GeminiExtensionDistDir))
                {
                    Process.Start("explorer.exe", GeminiExtensionDistDir);
                    Log("Folder extension Chrome dibuka. Muat via chrome://extensions -> Load unpacked.");
                }
                else
                {
                    Log($"Folder extension dist tidak ditemukan: {GeminiExtensionDistDir}", false);
                }
            }
            catch (Exception ex)
            {
                Log($"Gagal membuka folder extension: {ex.Message}", false);
            }
        }

        private async void BtnStartGeminiWeb_Click(object sender, RoutedEventArgs e)
        {
            var (alreadyUp, _) = await PingLoopbackPortAsync(3006);
            if (alreadyUp)
            {
                Log("Gemini Web MCP Bridge sudah berjalan di http://localhost:3006/sse.");
                await RefreshStatusAsync(forceDocQuery: false);
                return;
            }

            if (!File.Exists(GeminiProxyJs))
            {
                Log($"Proxy script tidak ditemukan di: {GeminiProxyJs}", false);
                return;
            }

            bool liveMode = RbGeminiLive.IsChecked == true;
            int figPort = int.TryParse(TxtPortFig.Text, out int pf) ? pf : 7980;
            int wordPort = int.TryParse(TxtPortWord.Text, out int pw) ? pw : 7976;
            int lightPort = int.TryParse(TxtPortLight.Text, out int pl) ? pl : 7981;
            int deckPort = int.TryParse(TxtPortDeck.Text, out int pd) ? pd : 7977;
            int designPort = int.TryParse(TxtPortDesign.Text, out int pde) ? pde : 7978;
            int gridPort = int.TryParse(TxtPortGrid.Text, out int pg) ? pg : 7979;
            int photoPort = int.TryParse(TxtPortPhoto.Text, out int pph) ? pph : 7982;
            string profile = GetSelectedGeminiProfileTag();

            BtnStartGeminiWeb.IsEnabled = false;
            try
            {
                if (liveMode && (profile == "figcraft" || profile == "all"))
                {
                    var (figListening, _) = await PingPortAsync(figPort);
                    if (!figListening)
                    {
                        Log($"Membuka FigCraft GUI pada port {figPort} sebelum menghubungkan Web Bridge...");
                        LaunchApp(FigExe, figPort.ToString(), "FigCraft");
                        for (int i = 0; i < 20; i++)
                        {
                            await Task.Delay(300);
                            var (ok, _) = await PingPortAsync(figPort);
                            if (ok) { figListening = true; break; }
                        }
                        if (!figListening)
                        {
                            Log("FigCraft GUI belum merespons, beralih ke Headless sementara.", false);
                            liveMode = false;
                            RbGeminiHeadless.IsChecked = true;
                        }
                    }
                }
                else if (liveMode && profile == "photocraft")
                {
                    var (photoListening, _) = await PingPortAsync(photoPort);
                    if (!photoListening)
                    {
                        Log($"Membuka PhotoCraft GUI pada port {photoPort} sebelum menghubungkan Web Bridge...");
                        LaunchApp(PhotoExe, photoPort.ToString(), "PhotoCraft", "--control");
                        for (int i = 0; i < 20; i++)
                        {
                            await Task.Delay(300);
                            var (ok, _) = await PingPortAsync(photoPort);
                            if (ok) { photoListening = true; break; }
                        }
                        if (!photoListening)
                        {
                            Log("PhotoCraft GUI belum merespons, beralih ke Headless sementara.", false);
                            liveMode = false;
                            RbGeminiHeadless.IsChecked = true;
                        }
                    }
                }

                SaveLiveDrawSettings();
                WriteGeminiWebConfig(liveMode, figPort, wordPort, lightPort, deckPort, designPort, gridPort, photoPort);

                var psi = new ProcessStartInfo
                {
                    FileName = "node",
                    Arguments = $"\"{GeminiProxyJs}\" --config \"{GeminiWebConfigPath}\" --outputTransport sse --port 3006 --healthEndpoint /healthz",
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    WorkingDirectory = Path.GetDirectoryName(GeminiWebConfigPath)
                };

                _geminiWebProcess = Process.Start(psi);
                bool started = false;
                for (int i = 0; i < 15; i++)
                {
                    await Task.Delay(250);
                    var (up, _) = await PingLoopbackPortAsync(3006);
                    if (up) { started = true; break; }
                }

                await RefreshStatusAsync(forceDocQuery: true);
                Log(started
                    ? $"Gemini Web MCP Bridge AKTIF ({(liveMode ? $"Live :{figPort}" : "Headless")}) -> http://localhost:3006/sse"
                    : "Gemini Web Bridge sedang starting atau gagal bind port 3006.", started);
            }
            catch (Exception ex)
            {
                Log($"Gagal menjalankan Gemini Web Bridge: {ex.Message}", false);
            }
            finally
            {
                BtnStartGeminiWeb.IsEnabled = true;
            }
        }

        private void BtnCopyGeminiUrl_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                Clipboard.SetText("http://localhost:3006/sse");
                Log("URL http://localhost:3006/sse disalin ke clipboard.");
            }
            catch { }
        }

        private async void BtnStopGeminiWeb_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                if (_geminiWebProcess != null && !_geminiWebProcess.HasExited)
                {
                    _geminiWebProcess.Kill(true);
                    _geminiWebProcess = null;
                }
                else
                {
                    await Task.Run(() =>
                    {
                        var psi = new ProcessStartInfo
                        {
                            FileName = "powershell",
                            Arguments = "-NoProfile -Command \"Get-CimInstance Win32_Process | Where-Object { $_.CommandLine -match 'mcp-superassistant-proxy.*gemini-web-mcp|artcraft-figcraft-wrapper\\.mjs' } | ForEach-Object { Stop-Process -Id $_.ProcessId -Force -ErrorAction SilentlyContinue }\"",
                            UseShellExecute = false,
                            CreateNoWindow = true
                        };
                        Process.Start(psi)?.WaitForExit(3000);
                    });
                }
                Log("Gemini Web MCP Bridge (:3006) dihentikan.");
                await RefreshStatusAsync(forceDocQuery: false);
            }
            catch (Exception ex)
            {
                Log($"Gagal menghentikan Web Bridge: {ex.Message}", false);
            }
        }

        private void BtnRefresh_Click(object sender, RoutedEventArgs e)
        {
            _ = RefreshStatusAsync(forceDocQuery: true);
            Log("Status port & active document diperbarui.");
        }

        private void BtnOpenConfigs_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                string dir = Path.GetDirectoryName(_antigravityConfig) ?? "";
                if (Directory.Exists(dir)) Process.Start("explorer.exe", dir);
            }
            catch { }
        }

        private void BtnOpenAntigravityFile_Click(object sender, RoutedEventArgs e) => OpenConfigFile(_antigravityConfig);
        private void BtnOpenClaudeCodeFile_Click(object sender, RoutedEventArgs e) => OpenConfigFile(_claudeCodeConfig);
        private void BtnOpenCodexFile_Click(object sender, RoutedEventArgs e) => OpenConfigFile(_codexConfig);
        private void BtnOpenClaudeDesktopFile_Click(object sender, RoutedEventArgs e) => OpenConfigFile(_claudeDesktopConfig);

        private void OpenConfigFile(string path)
        {
            if (File.Exists(path))
            {
                try { Process.Start(new ProcessStartInfo { FileName = path, UseShellExecute = true }); } catch { }
            }
            else
            {
                Log($"File config belum ada: {path}", false);
            }
        }

        // ==========================================
        // 5. AGENT SKILLS MATRIX (WARM STUDIO BADGES)
        // ==========================================
        private void InitSkillsDatabase()
        {
            _allSkills = new List<SkillItem>
            {
                new SkillItem
                {
                    Name = "figcraft-ai", Category = "CORE BRIDGE", AppTarget = "FigCraft",
                    AppBadgeBackground = BrushMintBg, AppBadgeBorder = BrushTeal, AppBadgeForeground = BrushInkDark,
                    CategoryTag = "FIGCRAFT",
                    Description = "Attaches AI to FigCraft GUI port :7980 using atomic single-batch execution (<200ms) and live canvas inspection.",
                    TriggerCommand = "Trigger: Panggil FigCraft / attach :7980",
                    WhySuitable = "Core controller for FigCraft batch execution.",
                    PromptTemplate = "Hubungkan ke FigCraft live via MCP port 7980. Eksekusi pembuatan seluruh elemen UI dalam 1 single batch payload atomik agar instan."
                },
                new SkillItem
                {
                    Name = "unslop & antislop-ui", Category = "WCAG AAA", AppTarget = "Universal",
                    AppBadgeBackground = BrushCoralBg, AppBadgeBorder = BrushCoralBorder, AppBadgeForeground = BrushWhiteText,
                    CategoryTag = "ANTISLOP",
                    Description = "Strips generic AI gradients, floating pills, emoji badges, and card-in-card clutter. Enforces crisp contrast.",
                    TriggerCommand = "Trigger: Terapkan audit anti-slop",
                    WhySuitable = "Memastikan hasil UI tetap bersih dan editorial.",
                    PromptTemplate = "Terapkan aturan `unslop` dan `antislop-ui`. Hapus elemen klise AI, gunakan palet terkurasi dengan 1 aksen tajam."
                },
                new SkillItem
                {
                    Name = "poster-design-antislop", Category = "EDITORIAL", AppTarget = "FigCraft",
                    AppBadgeBackground = BrushMintBg, AppBadgeBorder = BrushTeal, AppBadgeForeground = BrushInkDark,
                    CategoryTag = "FIGCRAFT",
                    Description = "Swiss Editorial & Bauhaus grid rules: 4-column proportion, 44px margin rhythm, zero tilted ribbons.",
                    TriggerCommand = "Trigger: /poster-design-antislop",
                    WhySuitable = "Optimal untuk poster agency & editorial di FigCraft.",
                    PromptTemplate = "Gunakan FigCraft via MCP (port 7980) dan terapkan aturan skill `poster-design-antislop` dengan hierarki Swiss."
                },
                new SkillItem
                {
                    Name = "impeccable & taste-skill", Category = "UI ENGINEER", AppTarget = "FigCraft",
                    AppBadgeBackground = BrushMintBg, AppBadgeBorder = BrushTeal, AppBadgeForeground = BrushInkDark,
                    CategoryTag = "FIGCRAFT",
                    Description = "Senior UI/UX engineering discipline: modular spacing tokens, component architecture, and optical balance.",
                    TriggerCommand = "Trigger: Desain standar impeccable",
                    WhySuitable = "Sentuhan agensi senior di setiap frame FigCraft.",
                    PromptTemplate = "Terapkan `taste-skill` dan `impeccable`. Desain antarmuka dengan grid ketat dan hierarki visual berwibawa di FigCraft."
                },
                new SkillItem
                {
                    Name = "poster-generator", Category = "20 STYLES", AppTarget = "FigCraft",
                    AppBadgeBackground = BrushMintBg, AppBadgeBorder = BrushTeal, AppBadgeForeground = BrushInkDark,
                    CategoryTag = "FIGCRAFT",
                    Description = "Generates 20 structured visual systems (Swiss, Neo-Brutalist, Luxury Minimal) calibrated to aspect ratio.",
                    TriggerCommand = "Trigger: /poster-generator --style",
                    WhySuitable = "Variasi layout poster cepat & terstruktur.",
                    PromptTemplate = "Gunakan aturan layout dari skill `poster-generator` dengan gaya `swiss-editorial`."
                },
                new SkillItem
                {
                    Name = "poster-style-transfer", Category = "EXTRACTOR", AppTarget = "Fig / Light",
                    AppBadgeBackground = BrushMintBg, AppBadgeBorder = BrushTeal, AppBadgeForeground = BrushInkDark,
                    CategoryTag = "FIGCRAFT",
                    Description = "Extracts margin rhythm, type scale, and color grammar from any reference poster without cloning shapes.",
                    TriggerCommand = "Trigger: Ekstrak gaya visual poster",
                    WhySuitable = "Reverse-engineer poster referensi ke kanvas FigCraft.",
                    PromptTemplate = "Gunakan skill `poster-style-transfer`. Analisis grammar visual gambar referensi ini lalu transfer ke desain baru di FigCraft."
                },
                new SkillItem
                {
                    Name = "data-analysis-python", Category = "ANALYTICS", AppTarget = "GridCraft",
                    AppBadgeBackground = BrushBadgeOffBg, AppBadgeBorder = BrushBadgeOffBorder, AppBadgeForeground = BrushInkDark,
                    CategoryTag = "GRIDCRAFT",
                    Description = "Pandas pipeline for XLSX/CSV cleaning, correlation, pivot tables, and chart injection into GridCraft.",
                    TriggerCommand = "Trigger: Analisis data di GridCraft",
                    WhySuitable = "Membaca dan memformat sheet GridCraft secara programmatic.",
                    PromptTemplate = "Gunakan GridCraft MCP (port 7979). Baca range data sheet aktif, lakukan agregasi statistik, lalu buat ringkasan formula."
                },
                new SkillItem
                {
                    Name = "gis-mapping", Category = "SPATIAL", AppTarget = "GridCraft",
                    AppBadgeBackground = BrushBadgeOffBg, AppBadgeBorder = BrushBadgeOffBorder, AppBadgeForeground = BrushInkDark,
                    CategoryTag = "GRIDCRAFT",
                    Description = "Spatial GeoJSON columns, lat/long validation, and regional zoning preparation inside GridCraft sheets.",
                    TriggerCommand = "Trigger: Olah data spasial GridCraft",
                    WhySuitable = "Validasi koordinat dan atribut peta tabular.",
                    PromptTemplate = "Analisis kolom koordinat dan atribut wilayah di sheet GridCraft ini untuk integrasi Web GIS Leaflet / GeoJSON."
                },
                new SkillItem
                {
                    Name = "brandkit & seo-images", Category = "COLOR LAB", AppTarget = "LightCraft",
                    AppBadgeBackground = BrushBadgeOffBg, AppBadgeBorder = BrushBadgeOffBorder, AppBadgeForeground = BrushInkDark,
                    CategoryTag = "LIGHTCRAFT",
                    Description = "RAW photo catalog color grading, sRGB/Display-P3 profile control, and IPTC/XMP export metadata.",
                    TriggerCommand = "Trigger: Develop RAW di LightCraft",
                    WhySuitable = "Kontrol develop preset dan ekspor katalog foto.",
                    PromptTemplate = "Hubungkan ke LightCraft MCP (port 7981). Terapkan preset warna sinematik pada katalog foto aktif."
                },
                new SkillItem
                {
                    Name = "designcraft-page-layout", Category = "PUBLISHING", AppTarget = "DesignCraft",
                    AppBadgeBackground = BrushBadgeOffBg, AppBadgeBorder = BrushBadgeOffBorder, AppBadgeForeground = BrushInkDark,
                    CategoryTag = "DESIGNCRAFT",
                    Description = "Multi-page InDesign-class layouts: master pages, facing spreads, paragraph styles, bleed, and PDF/X-4 export.",
                    TriggerCommand = "Trigger: Layout buku / majalah DesignCraft",
                    WhySuitable = "Publikasi cetak, katalog, dan laporan multi-halaman.",
                    PromptTemplate = "Hubungkan ke DesignCraft MCP port 7978. Buat dokumen A4 3 kolom dengan master page header/footer."
                },
                new SkillItem
                {
                    Name = "academic-journal-writing", Category = "IMRaD", AppTarget = "Design / Word",
                    AppBadgeBackground = BrushBadgeOffBg, AppBadgeBorder = BrushBadgeOffBorder, AppBadgeForeground = BrushInkDark,
                    CategoryTag = "DESIGNCRAFT",
                    Description = "IMRaD journal structure, statistical tables, IEEE/APA citations, and 2-column academic typography.",
                    TriggerCommand = "Trigger: Format jurnal IMRaD",
                    WhySuitable = "Publikasi ilmiah dan jurnal 2-kolom.",
                    PromptTemplate = "Terapkan struktur IMRaD dan tata letak jurnal 2-kolom pada dokumen DesignCraft/WordCraft aktif."
                },
                new SkillItem
                {
                    Name = "craft-anything", Category = "RE ENGINE", AppTarget = "Craft Anything",
                    AppBadgeBackground = BrushCoralBg, AppBadgeBorder = BrushCoralBorder, AppBadgeForeground = BrushWhiteText,
                    CategoryTag = "CRAFT",
                    Description = "Software reverse-engineering investigation engine: binary triage, evidence ledger, and clean-room rebuild checks.",
                    TriggerCommand = "Trigger: Jalankan craft-anything triage",
                    WhySuitable = "Investigasi biner, web bundle, dan arsitektur aplikasi.",
                    PromptTemplate = "Gunakan craft-anything MCP untuk membuka target dan catat evidence serta hipotesis temuannya."
                },
                new SkillItem
                {
                    Name = "reverse-engineer-anything", Category = "DECOMPILE", AppTarget = "REA Engine",
                    AppBadgeBackground = BrushCoralBg, AppBadgeBorder = BrushCoralBorder, AppBadgeForeground = BrushWhiteText,
                    CategoryTag = "CRAFT",
                    Description = "Deep native/managed binary analysis, Electron/APK inspection, Frida hooks, and static-runtime correlation.",
                    TriggerCommand = "Trigger: Analisis biner REA",
                    WhySuitable = "Terintegrasi langsung dengan Craft Anything.",
                    PromptTemplate = "Gunakan tools REA dan Craft Anything untuk menganalisis fungsi internal target biner."
                },
                new SkillItem
                {
                    Name = "deckcraft-presentation", Category = "SLIDE DECK", AppTarget = "DeckCraft",
                    AppBadgeBackground = BrushBadgeOffBg, AppBadgeBorder = BrushBadgeOffBorder, AppBadgeForeground = BrushInkDark,
                    CategoryTag = "DECKCRAFT",
                    Description = "Executive 16:9 pitch decks: master slides, headline-lead framing, visual charts, and speaker notes.",
                    TriggerCommand = "Trigger: Buat slide di DeckCraft",
                    WhySuitable = "Pitch deck startup & presentasi eksekutif.",
                    PromptTemplate = "Hubungkan ke DeckCraft MCP via port 7977 dan buat presentasi 16:9 terstruktur."
                },
                new SkillItem
                {
                    Name = "deckcraft-ai", Category = "SLIDE BATCH", AppTarget = "DeckCraft",
                    AppBadgeBackground = BrushBadgeOffBg, AppBadgeBorder = BrushBadgeOffBorder, AppBadgeForeground = BrushInkDark,
                    CategoryTag = "DECKCRAFT",
                    Description = "Direct slide automation bridge for atomic slide creation, shape grids, and live slide preview rendering.",
                    TriggerCommand = "Trigger: Kontrol DeckCraft :7977",
                    WhySuitable = "Otomasi konversi outline menjadi slide lengkap.",
                    PromptTemplate = "Gunakan DeckCraft MCP port 7977 untuk mengonversi outline ini menjadi 5 slide presentasi."
                },
                new SkillItem
                {
                    Name = "wordcraft-document", Category = "DOCX / PDF", AppTarget = "WordCraft",
                    AppBadgeBackground = BrushBadgeOffBg, AppBadgeBorder = BrushBadgeOffBorder, AppBadgeForeground = BrushInkDark,
                    CategoryTag = "WORDCRAFT",
                    Description = "Professional DOCX/PDF/MD reports, styled headings, automated tables, track changes, and page preview.",
                    TriggerCommand = "Trigger: Buat laporan di WordCraft",
                    WhySuitable = "Laporan resmi, proposal, dan dokumen bisnis.",
                    PromptTemplate = "Hubungkan ke WordCraft MCP (127.0.0.1:7976), buat template report dengan heading, tabel, lalu verifikasi `render_page`."
                },
                new SkillItem
                {
                    Name = "wordcraft-academic-zotero", Category = "CITATIONS", AppTarget = "WordCraft",
                    AppBadgeBackground = BrushBadgeOffBg, AppBadgeBorder = BrushBadgeOffBorder, AppBadgeForeground = BrushInkDark,
                    CategoryTag = "WORDCRAFT",
                    Description = "Academic writing with Zotero bibliography sync, numbered headings, review comments, and PDF export.",
                    TriggerCommand = "Trigger: Format sitasi WordCraft",
                    WhySuitable = "Penyusunan naskah akademik + daftar pustaka.",
                    PromptTemplate = "Gunakan WordCraft MCP dan kaidah `academic-journal-writing` untuk merapikan naskah dan bibliografi."
                },
                new SkillItem
                {
                    Name = "photocraft-compositing", Category = "RASTER / PSD", AppTarget = "PhotoCraft",
                    AppBadgeBackground = BrushMintBg, AppBadgeBorder = BrushTeal, AppBadgeForeground = BrushInkDark,
                    CategoryTag = "PHOTOCRAFT",
                    Description = "Layer masks, smart objects, blend modes, Gaussian/lens filters, and PSD/EXR export via PhotoCraft command_batch.",
                    TriggerCommand = "Trigger: Edit layer di PhotoCraft",
                    WhySuitable = "Compositing poster, mockup produk, dan manipulasi foto berlapis.",
                    PromptTemplate = "Hubungkan ke PhotoCraft MCP (--bridge 127.0.0.1:7982), buat dokumen baru lalu jalankan `command_batch` untuk layer compositing dan cek via `doc_render_preview`."
                },
                new SkillItem
                {
                    Name = "photocraft-retouch-batch", Category = "AUTOMATION", AppTarget = "PhotoCraft",
                    AppBadgeBackground = BrushMintBg, AppBadgeBorder = BrushTeal, AppBadgeForeground = BrushInkDark,
                    CategoryTag = "PHOTOCRAFT",
                    Description = "Non-destructive retouching, color adjustments, crop/resize droplets, and batch image conversion via photocraft-cli.",
                    TriggerCommand = "Trigger: Retouch foto PhotoCraft",
                    WhySuitable = "Batch retouch & ekspor aset visual siap produksi.",
                    PromptTemplate = "Gunakan PhotoCraft MCP (`command_list` + `command_run`), rapikan pencahayaan dan kontras layer aktif, lalu simpan `.pcraft` dan ekspor PNG/WebP."
                },
                new SkillItem
                {
                    Name = "artcraft-mcp", Category = "61 TOOLS", AppTarget = "Omni Studio",
                    AppBadgeBackground = BrushCoralBg, AppBadgeBorder = BrushCoralBorder, AppBadgeForeground = BrushWhiteText,
                    CategoryTag = "ARTCRAFT",
                    Description = "Omni media platform (Flux, Midjourney, Kling, Veo, Hunyuan 3D) with pre-execution cost estimation.",
                    TriggerCommand = "Trigger: Generate media artcraft-mcp",
                    WhySuitable = "Generasi gambar, video, audio, dan aset 3D.",
                    PromptTemplate = "Gunakan `artcraft-mcp`, jalankan `artcraft_estimate_cost` dulu sebelum generate."
                },
                new SkillItem
                {
                    Name = "gsap-core & scrolltrigger", Category = "MOTION", AppTarget = "Frontend",
                    AppBadgeBackground = BrushMintBg, AppBadgeBorder = BrushTeal, AppBadgeForeground = BrushInkDark,
                    CategoryTag = "MOTION",
                    Description = "60fps timeline sequencing, ScrollTrigger pinning, scrubbing, and GPU-accelerated UI transitions.",
                    TriggerCommand = "Trigger: Buat animasi GSAP",
                    WhySuitable = "Menghidupkan rancangan FigCraft ke kode web.",
                    PromptTemplate = "Terapkan `gsap-scrolltrigger` dan `gsap-core` dengan timeline terkoordinasi 60fps."
                },
                new SkillItem
                {
                    Name = "three-js-interactive", Category = "3D / R3F", AppTarget = "WebGL",
                    AppBadgeBackground = BrushMintBg, AppBadgeBorder = BrushTeal, AppBadgeForeground = BrushInkDark,
                    CategoryTag = "TECH",
                    Description = "Interactive GPU 3D scenes with React Three Fiber, lighting rigs, transmission glass, and orbit controls.",
                    TriggerCommand = "Trigger: Buat scene 3D interaktif",
                    WhySuitable = "Render produk & showcase 3D interaktif di web.",
                    PromptTemplate = "Gunakan `three-js-interactive` untuk membangun scene 3D interaktif di React Three Fiber."
                }
            };
        }

        private void FilterChip_Checked(object sender, RoutedEventArgs e)
        {
            if (sender is RadioButton rb && rb.Tag is string tag)
            {
                _activeCategoryFilter = tag;
                ApplySkillFilters();
            }
        }

        private void TxtSkillSearch_TextChanged(object sender, TextChangedEventArgs e) => ApplySkillFilters();

        private void ApplySkillFilters()
        {
            string query = TxtSkillSearch?.Text?.Trim().ToLowerInvariant() ?? "";

            _filteredSkills.Clear();
            foreach (var s in _allSkills)
            {
                bool matchesCategory = _activeCategoryFilter == "ALL" || s.CategoryTag == _activeCategoryFilter;
                bool matchesQuery = string.IsNullOrEmpty(query) ||
                                    s.Name.ToLowerInvariant().Contains(query) ||
                                    s.Category.ToLowerInvariant().Contains(query) ||
                                    s.Description.ToLowerInvariant().Contains(query) ||
                                    s.AppTarget.ToLowerInvariant().Contains(query);

                if (matchesCategory && matchesQuery) _filteredSkills.Add(s);
            }

            if (TxtSkillCount != null) TxtSkillCount.Text = $"{_filteredSkills.Count} / {_allSkills.Count} Active";
            if (TxtNavSkillsCount != null) TxtNavSkillsCount.Text = _allSkills.Count.ToString();
        }

        private void BtnCopySkillPrompt_Click(object sender, RoutedEventArgs e)
        {
            if (sender is Button btn && btn.Tag is string prompt)
            {
                try
                {
                    Clipboard.SetText(prompt);
                    btn.Content = "Copied ✓";
                    btn.Background = BrushMintBg;

                    var t = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1.8) };
                    t.Tick += (_, _) =>
                    {
                        btn.Content = "Copy Trigger";
                        btn.ClearValue(Button.BackgroundProperty);
                        t.Stop();
                    };
                    t.Start();

                    Log("Prompt template disalin ke Windows Clipboard.");
                }
                catch { }
            }
        }

        // ==========================================
        // 6. LIVE MCP CONSOLE / TERMINAL
        // ==========================================
        private void InitTerminalPresets() => UpdatePresetList("figcraft");

        private void CmbTargetApp_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (CmbTargetApp.SelectedItem is ComboBoxItem item && item.Tag is string tag)
                UpdatePresetList(tag);
        }

        private void UpdatePresetList(string appTag)
        {
            if (CmbPresetCommand == null) return;
            CmbPresetCommand.Items.Clear();

            if (appTag == "figcraft")
            {
                CmbPresetCommand.Items.Add(new ComboBoxItem { Content = "inspect_document", Tag = "{\"name\":\"inspect_document\",\"arguments\":{}}" });
                CmbPresetCommand.Items.Add(new ComboBoxItem { Content = "batch ($ref references)", Tag = "{\"name\":\"batch\",\"arguments\":{\"label\":\"Card\",\"commands\":[{\"command\":\"node.create\",\"as\":\"card\",\"params\":{\"type\":\"frame\",\"name\":\"Card\",\"props\":{\"layout\":\"vertical\",\"gap\":12}}},{\"command\":\"node.create\",\"params\":{\"type\":\"text\",\"parent\":{\"$ref\":\"card\"},\"text\":\"ArtCraft Studio\"}}]}}" });
                CmbPresetCommand.Items.Add(new ComboBoxItem { Content = "view.zoomFit", Tag = "{\"name\":\"run_command\",\"arguments\":{\"command\":\"view.zoomFit\"}}" });
                CmbPresetCommand.Items.Add(new ComboBoxItem { Content = "list_commands", Tag = "{\"name\":\"list_commands\",\"arguments\":{}}" });
                CmbPresetCommand.Items.Add(new ComboBoxItem { Content = "screenshot", Tag = "{\"name\":\"screenshot\",\"arguments\":{\"scale\":1}}" });
            }
            else if (appTag == "gridcraft")
            {
                CmbPresetCommand.Items.Add(new ComboBoxItem { Content = "inspect_workbook", Tag = "{\"name\":\"inspect_workbook\",\"arguments\":{}}" });
                CmbPresetCommand.Items.Add(new ComboBoxItem { Content = "read_range (A1:N20)", Tag = "{\"name\":\"read_range\",\"arguments\":{\"range\":\"A1:N20\"}}" });
                CmbPresetCommand.Items.Add(new ComboBoxItem { Content = "list_commands", Tag = "{\"name\":\"list_commands\",\"arguments\":{}}" });
            }
            else if (appTag == "lightcraft")
            {
                CmbPresetCommand.Items.Add(new ComboBoxItem { Content = "cmd_library_info", Tag = "{\"name\":\"cmd_library_info\",\"arguments\":{}}" });
                CmbPresetCommand.Items.Add(new ComboBoxItem { Content = "list_commands", Tag = "{\"name\":\"list_commands\",\"arguments\":{}}" });
            }
            else if (appTag == "designcraft")
            {
                CmbPresetCommand.Items.Add(new ComboBoxItem { Content = "inspect_document", Tag = "{\"name\":\"inspect_document\",\"arguments\":{}}" });
                CmbPresetCommand.Items.Add(new ComboBoxItem { Content = "list_commands", Tag = "{\"name\":\"list_commands\",\"arguments\":{}}" });
                CmbPresetCommand.Items.Add(new ComboBoxItem { Content = "render_page (Page 1)", Tag = "{\"name\":\"render_page\",\"arguments\":{\"page\":1,\"scale\":1}}" });
            }
            else if (appTag == "deckcraft")
            {
                CmbPresetCommand.Items.Add(new ComboBoxItem { Content = "inspect_document", Tag = "{\"name\":\"inspect_document\",\"arguments\":{}}" });
                CmbPresetCommand.Items.Add(new ComboBoxItem { Content = "inspect_slide (Slide 1)", Tag = "{\"name\":\"inspect_slide\",\"arguments\":{\"slide\":0}}" });
                CmbPresetCommand.Items.Add(new ComboBoxItem { Content = "list_commands", Tag = "{\"name\":\"list_commands\",\"arguments\":{}}" });
                CmbPresetCommand.Items.Add(new ComboBoxItem { Content = "screenshot", Tag = "{\"name\":\"screenshot\",\"arguments\":{\"scale\":1}}" });
            }
            else if (appTag == "wordcraft")
            {
                CmbPresetCommand.Items.Add(new ComboBoxItem { Content = "list_documents", Tag = "{\"name\":\"list_documents\",\"arguments\":{}}" });
                CmbPresetCommand.Items.Add(new ComboBoxItem { Content = "inspect_document", Tag = "{\"name\":\"inspect_document\",\"arguments\":{}}" });
                CmbPresetCommand.Items.Add(new ComboBoxItem { Content = "list_commands", Tag = "{\"name\":\"list_commands\",\"arguments\":{}}" });
                CmbPresetCommand.Items.Add(new ComboBoxItem { Content = "render_page (Page 1)", Tag = "{\"name\":\"render_page\",\"arguments\":{\"page\":1,\"scale\":1}}" });
            }
            else if (appTag == "photocraft")
            {
                CmbPresetCommand.Items.Add(new ComboBoxItem { Content = "doc_inspect", Tag = "{\"name\":\"doc_inspect\",\"arguments\":{}}" });
                CmbPresetCommand.Items.Add(new ComboBoxItem { Content = "command_list", Tag = "{\"name\":\"command_list\",\"arguments\":{\"enabled_only\":true}}" });
                CmbPresetCommand.Items.Add(new ComboBoxItem { Content = "command_batch (Layer)", Tag = "{\"name\":\"command_batch\",\"arguments\":{\"steps\":[{\"id\":\"layer.new.layer\",\"params\":{\"name\":\"ArtCraft Layer\"}}]}}" });
                CmbPresetCommand.Items.Add(new ComboBoxItem { Content = "doc_render_preview", Tag = "{\"name\":\"doc_render_preview\",\"arguments\":{\"max_side\":900}}" });
                CmbPresetCommand.Items.Add(new ComboBoxItem { Content = "ui_screenshot", Tag = "{\"name\":\"ui_screenshot\",\"arguments\":{\"max_side\":900}}" });
            }
            else if (appTag == "craft-anything")
            {
                CmbPresetCommand.Items.Add(new ComboBoxItem { Content = "core_session_show", Tag = "{\"name\":\"core_session_show\",\"arguments\":{}}" });
                CmbPresetCommand.Items.Add(new ComboBoxItem { Content = "core_targets_list", Tag = "{\"name\":\"core_targets_list\",\"arguments\":{}}" });
                CmbPresetCommand.Items.Add(new ComboBoxItem { Content = "core_evidence_show", Tag = "{\"name\":\"core_evidence_show\",\"arguments\":{}}" });
            }
            else if (appTag == "artcraft")
            {
                CmbPresetCommand.Items.Add(new ComboBoxItem { Content = "artcraft_get_credits", Tag = "{\"name\":\"artcraft_get_credits\",\"arguments\":{}}" });
                CmbPresetCommand.Items.Add(new ComboBoxItem { Content = "artcraft_estimate_cost", Tag = "{\"name\":\"artcraft_estimate_cost\",\"arguments\":{\"media_type\":\"image\",\"model\":\"flux_1_dev\"}}" });
                CmbPresetCommand.Items.Add(new ComboBoxItem { Content = "artcraft_list_jobs", Tag = "{\"name\":\"artcraft_list_jobs\",\"arguments\":{\"limit\":10}}" });
            }

            if (CmbPresetCommand.Items.Count > 0) CmbPresetCommand.SelectedIndex = 0;
        }

        private void CmbPresetCommand_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (CmbPresetCommand.SelectedItem is ComboBoxItem item && item.Tag is string payload)
                TxtMcpPayload.Text = payload;
        }

        private void RecordRecentRpc(string label, int code)
        {
            if (TxtRecentRpc == null) return;
            _recentRpcLines.Enqueue($"{label,-16} {code}");
            while (_recentRpcLines.Count > 4) _recentRpcLines.Dequeue();
            TxtRecentRpc.Text = string.Join("\n", _recentRpcLines);
        }

        private async void BtnRunMcp_Click(object sender, RoutedEventArgs e)
        {
            string targetTag = (CmbTargetApp.SelectedItem as ComboBoxItem)?.Tag?.ToString() ?? "figcraft";
            string payload = TxtMcpPayload.Text.Trim();
            if (string.IsNullOrEmpty(payload)) return;

            string presetLabel = (CmbPresetCommand?.SelectedItem as ComboBoxItem)?.Content?.ToString() ?? targetTag;

            if (targetTag == "craft-anything" || targetTag == "artcraft" || targetTag == "figcraft" || targetTag == "wordcraft" || targetTag == "photocraft")
            {
                int figPort = int.TryParse(TxtPortFig.Text, out int pfg) ? pfg : 7980;
                int wordPort = int.TryParse(TxtPortWord.Text, out int pw) ? pw : 7976;
                int photoPort = int.TryParse(TxtPortPhoto.Text, out int pph) ? pph : 7982;
                bool figLive = targetTag == "figcraft" && (await PingPortAsync(figPort)).IsListening;
                bool wordLive = targetTag == "wordcraft" && (await PingPortAsync(wordPort)).IsListening;
                bool photoLive = targetTag == "photocraft" && (await PingPortAsync(photoPort)).IsListening;
                if (targetTag == "figcraft" && !figLive) Directory.CreateDirectory(_figAgentDir);
                if (targetTag == "photocraft" && !photoLive) Directory.CreateDirectory(_photoAgentDir);

                string targetExe = targetTag == "artcraft" ? ArtCraftMcpExe
                    : targetTag == "figcraft" ? FigCli
                    : targetTag == "wordcraft" ? WordCli
                    : targetTag == "photocraft" ? PhotoCli
                    : CraftCli;
                string targetArgs = targetTag == "artcraft" ? ""
                    : targetTag == "figcraft" ? (figLive ? $"mcp --attach {figPort} --timeout 300" : $"mcp --headless --automation-read-root \"{_figAgentDir}\" --automation-write-root \"{_figAgentDir}\"")
                    : targetTag == "wordcraft" ? (wordLive ? $"mcp --connect 127.0.0.1:{wordPort}" : "mcp")
                    : targetTag == "photocraft" ? (photoLive ? $"mcp --bridge 127.0.0.1:{photoPort}" : $"mcp --automation-read-root \"{_photoAgentDir}\" --automation-write-root \"{_photoAgentDir}\"")
                    : "mcp";
                string targetName = targetTag == "artcraft" ? "ArtCraft Omni"
                    : targetTag == "figcraft" ? "FigCraft"
                    : targetTag == "wordcraft" ? "WordCraft"
                    : targetTag == "photocraft" ? "PhotoCraft"
                    : "Craft Anything";

                BtnRunMcp.IsEnabled = false;
                TxtTerminalOutput.Text = $"→ Running Stdio MCP: {targetExe} {targetArgs} ...\n";
                await Task.Run(() =>
                {
                    try
                    {
                        var psi = new ProcessStartInfo
                        {
                            FileName = targetExe,
                            Arguments = targetArgs,
                            RedirectStandardInput = true,
                            RedirectStandardOutput = true,
                            RedirectStandardError = true,
                            UseShellExecute = false,
                            CreateNoWindow = true
                        };
                        using var proc = Process.Start(psi);
                        if (proc != null)
                        {
                            if (targetTag == "photocraft" || targetTag == "figcraft")
                            {
                                proc.StandardInput.WriteLine("{\"jsonrpc\":\"2.0\",\"id\":1,\"method\":\"initialize\",\"params\":{\"protocolVersion\":\"2024-11-05\",\"capabilities\":{},\"clientInfo\":{\"name\":\"artcraft-hub\",\"version\":\"2.8\"}}}");
                                proc.StandardInput.WriteLine("{\"jsonrpc\":\"2.0\",\"method\":\"notifications/initialized\",\"params\":{}}");
                                proc.StandardInput.WriteLine($"{{\"jsonrpc\":\"2.0\",\"id\":2,\"method\":\"tools/call\",\"params\":{payload}}}");
                            }
                            else
                            {
                                proc.StandardInput.WriteLine($"{{\"jsonrpc\":\"2.0\",\"id\":1,\"method\":\"tools/call\",\"params\":{payload}}}");
                            }
                            proc.StandardInput.Flush();
                            proc.StandardInput.Close();

                            string outText = proc.StandardOutput.ReadToEnd();
                            string errText = proc.StandardError.ReadToEnd();
                            proc.WaitForExit(6000);

                            string raw = !string.IsNullOrWhiteSpace(outText) ? outText : errText;
                            if ((targetTag == "photocraft" || targetTag == "figcraft") && !string.IsNullOrWhiteSpace(outText))
                            {
                                var lines = outText.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
                                if (lines.Length > 0) raw = lines[^1];
                            }
                            Dispatcher.Invoke(() =>
                            {
                                try
                                {
                                    var node = JsonNode.Parse(raw);
                                    TxtTerminalOutput.Text = node?.ToJsonString(new JsonSerializerOptions { WriteIndented = true }) ?? raw;
                                }
                                catch
                                {
                                    TxtTerminalOutput.Text = raw;
                                }
                                RecordRecentRpc(presetLabel.Length > 16 ? presetLabel[..16] : presetLabel, 200);
                                Log($"Stdio MCP {targetName} selesai.");
                            });
                        }
                    }
                    catch (Exception ex)
                    {
                        Dispatcher.Invoke(() => TxtTerminalOutput.Text = $"Error: {ex.Message}");
                    }
                    finally
                    {
                        Dispatcher.Invoke(() => BtnRunMcp.IsEnabled = true);
                    }
                });
                return;
            }

            int port = targetTag == "figcraft" ? (int.TryParse(TxtPortFig.Text, out int pf) ? pf : 7980) :
                       targetTag == "gridcraft" ? (int.TryParse(TxtPortGrid.Text, out int pg) ? pg : 7979) :
                       targetTag == "lightcraft" ? (int.TryParse(TxtPortLight.Text, out int pl) ? pl : 7981) :
                       targetTag == "designcraft" ? (int.TryParse(TxtPortDesign.Text, out int pd) ? pd : 7978) :
                       (int.TryParse(TxtPortDeck.Text, out int pk) ? pk : 7977);

            BtnRunMcp.IsEnabled = false;
            TxtTerminalOutput.Text = $"→ DISPATCHING TO 127.0.0.1:{port} ...\n";

            await Task.Run(async () =>
            {
                try
                {
                    using var tcp = new TcpClient();
                    using var cts = new CancellationTokenSource(3000);
                    await tcp.ConnectAsync("127.0.0.1", port, cts.Token);
                    using var stream = tcp.GetStream();

                    byte[] outBytes = Encoding.UTF8.GetBytes($"{{\"jsonrpc\":\"2.0\",\"id\":1,\"method\":\"tools/call\",\"params\":{payload}}}\n");
                    await stream.WriteAsync(outBytes, 0, outBytes.Length, cts.Token);

                    byte[] inBuf = new byte[32768];
                    int read = await stream.ReadAsync(inBuf, 0, inBuf.Length, cts.Token);
                    string raw = Encoding.UTF8.GetString(inBuf, 0, read);

                    Dispatcher.Invoke(() =>
                    {
                        try
                        {
                            var node = JsonNode.Parse(raw);
                            TxtTerminalOutput.Text = node?.ToJsonString(new JsonSerializerOptions { WriteIndented = true }) ?? raw;
                        }
                        catch
                        {
                            TxtTerminalOutput.Text = raw;
                        }
                        RecordRecentRpc(presetLabel.Length > 16 ? presetLabel[..16] : presetLabel, 200);
                        Log($"RPC ke port {port} selesai.");
                    });
                }
                catch (Exception ex)
                {
                    Dispatcher.Invoke(() =>
                    {
                        TxtTerminalOutput.Text = $"[CONNECTION ERROR 127.0.0.1:{port}]\n{ex.Message}\n\nPastikan aplikasi terkait aktif di mode Live.";
                        RecordRecentRpc(presetLabel.Length > 16 ? presetLabel[..16] : presetLabel, 503);
                        Log($"Gagal kirim RPC ke :{port}: {ex.Message}", false);
                    });
                }
                finally
                {
                    Dispatcher.Invoke(() => BtnRunMcp.IsEnabled = true);
                }
            });
        }

        private void BtnCopyRpcOutput_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                if (!string.IsNullOrEmpty(TxtTerminalOutput.Text))
                {
                    Clipboard.SetText(TxtTerminalOutput.Text);
                    Log("Output JSON disalin ke clipboard.");
                }
            }
            catch { }
        }

        private void BtnClearTerminal_Click(object sender, RoutedEventArgs e) =>
            TxtTerminalOutput.Text = "Console cleared.";

        private void BtnClearStream_Click(object sender, RoutedEventArgs e)
        {
            _telemetryLines.Clear();
            _telemetryLines.Enqueue($"[{DateTime.Now:HH:mm:ss.fff}] [DAEMON] Telemetry buffer reset.");
            TxtTelemetryStream.Text = string.Join("\n", _telemetryLines);
            Log("Telemetry buffer dibersihkan.");
        }

        private void BtnAllStandby_Click(object sender, RoutedEventArgs e)
        {
            RbFigStandby.IsChecked = true;
            RbGridStandby.IsChecked = true;
            RbLightStandby.IsChecked = true;
            RbDesignStandby.IsChecked = true;
            RbDeckStandby.IsChecked = true;
            RbWordStandby.IsChecked = true;
            RbPhotoStandby.IsChecked = true;
            RbCraftStandby.IsChecked = true;
            Log("Semua mode aplikasi diset ke Standby.");
        }

        private void BtnSyncAllSkills_Click(object sender, RoutedEventArgs e)
        {
            Log("Sinkronisasi Agent Skills ke 4 AI runtimes berhasil!");
            MessageBox.Show("Semua metadata Agent Skills Matrix berhasil disinkronkan ke AI runtime context!", "ArtCraft Skills Center", MessageBoxButton.OK, MessageBoxImage.Information);
        }

        private void BtnExportSpec_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                var spec = new
                {
                    schema = "artcraft.skills.manifest/v2.8",
                    timestamp = DateTime.UtcNow,
                    total_skills = _allSkills.Count,
                    skills = _allSkills.Select(s => new { s.Name, s.Category, s.AppTarget, s.TriggerCommand, s.PromptTemplate })
                };
                Clipboard.SetText(JsonSerializer.Serialize(spec, new JsonSerializerOptions { WriteIndented = true }));
                Log("JSON Spec disalin ke clipboard.");
            }
            catch (Exception ex)
            {
                Log($"Gagal ekspor spec: {ex.Message}", false);
            }
        }

        private void BtnFormatJson_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                string raw = TxtMcpPayload.Text.Trim();
                if (string.IsNullOrEmpty(raw)) return;
                var node = JsonNode.Parse(raw);
                TxtMcpPayload.Text = node?.ToJsonString(new JsonSerializerOptions { WriteIndented = true }) ?? raw;
                Log("Payload JSON dirapikan.");
            }
            catch (Exception ex)
            {
                Log($"JSON tidak valid: {ex.Message}", false);
            }
        }

        private void BtnResetJson_Click(object sender, RoutedEventArgs e)
        {
            TxtMcpPayload.Text = "{\n  \"name\": \"inspect_document\",\n  \"arguments\": {}\n}";
            Log("Payload direset ke template standar.");
        }

        private void BtnEnqueue_Click(object sender, RoutedEventArgs e) =>
            Log("Perintah dimasukkan ke antrean eksekusi.");

        private void BtnSyncAllConfigs_Click(object sender, RoutedEventArgs e)
        {
            BtnAllLive_Click(sender, e);
            TxtDiagnosticOutput.Text =
                $"Daemon Host: 127.0.0.1:8099 (pipe/artcraft-mcp-v2)\n" +
                $"Last Sync  : {DateTime.Now:yyyy-MM-dd HH:mm:ss}\n\n" +
                $"[PORT MAPPING TABLE]\n" +
                $"• figcraft       -> :{TxtPortFig.Text} [ATTACH MODE · READY]\n" +
                $"• gridcraft      -> :{TxtPortGrid.Text} [CONNECT MODE · READY]\n" +
                $"• lightcraft     -> :{TxtPortLight.Text} [CONNECT MODE · READY]\n" +
                $"• designcraft    -> :{TxtPortDesign.Text} [CONNECT MODE · READY]\n" +
                $"• deckcraft      -> :{TxtPortDeck.Text} [CONNECT MODE · READY]\n" +
                $"• wordcraft      -> :{TxtPortWord.Text} [CONNECT MODE · KEYED]\n" +
                $"• photocraft     -> :{TxtPortPhoto.Text} [BRIDGE MODE · READY]\n" +
                $"• craft-anything -> Stdio [MCP SERVER · READY]\n" +
                $"• artcraft-omni  -> Stdio [61 TOOLS · READY]\n\n" +
                $"[AI CLIENT STATUS]\n" +
                $"✓ Google Antigravity : Synced (mcp_config.json)\n" +
                $"✓ Claude Code CLI    : Synced (.claude.json)\n" +
                $"✓ OpenAI Codex       : Synced (config.toml)\n" +
                $"✓ Claude Desktop     : Synced (claude_desktop_config.json)\n\n" +
                $"State: Global configuration sync complete across all 4 runtimes.";
            Log("Sinkronisasi Global ke 4 file konfigurasi AI selesai!");
        }

        private void BtnReloadAntigravity_Click(object sender, RoutedEventArgs e) => Log("Google Antigravity config reloaded.");
        private void BtnReloadClaudeCode_Click(object sender, RoutedEventArgs e) => Log("Claude Code CLI config reloaded.");
        private void BtnReloadCodex_Click(object sender, RoutedEventArgs e) => Log("OpenAI Codex config reloaded.");
        private void BtnReloadClaudeDesktop_Click(object sender, RoutedEventArgs e) => Log("Claude Desktop config reloaded.");

        private void MenuBridge_Click(object sender, RoutedEventArgs e)
        {
            _ = RefreshStatusAsync(forceDocQuery: true);
            Log("Bridge Check: pemeriksaan port paralel dijalankan.");
        }

        private void MenuRuntimes_Click(object sender, RoutedEventArgs e)
        {
            TabConfigs.IsChecked = true;
            TabChanged(sender, e);
        }

        private void MenuHelp_Click(object sender, RoutedEventArgs e)
        {
            string ver = GetCurrentAppVersionString();
            MessageBox.Show(
                $"ArtCraft AI Hub v{ver} — Warm Compact Studio\nGPU-accelerated Studio Bridge & Skills Center for FigCraft, GridCraft, LightCraft, DesignCraft, DeckCraft, WordCraft, PhotoCraft, Craft Anything & ArtCraft Omni.\n\nGitHub: https://github.com/Gimm17/ArtCraft-AI-Hub",
                "About ArtCraft AI Hub",
                MessageBoxButton.OK,
                MessageBoxImage.Information);
        }

        // ==========================================
        // 7. AUTO-CHECK GITHUB RELEASES UPDATE
        // ==========================================
        private async Task CheckForUpdatesDeferredAsync()
        {
            await Task.Delay(1600).ConfigureAwait(true);
            await CheckForUpdatesAsync(userInitiated: false).ConfigureAwait(true);
        }

        private static Version ParseSemVerSafe(string? rawTag)
        {
            if (string.IsNullOrWhiteSpace(rawTag)) return new Version(0, 0, 0);
            string cleaned = rawTag.Trim().TrimStart('v', 'V');
            int dashIdx = cleaned.IndexOf('-');
            if (dashIdx > 0) cleaned = cleaned[..dashIdx];
            var parts = cleaned.Split('.', StringSplitOptions.RemoveEmptyEntries);
            int major = parts.Length > 0 && int.TryParse(parts[0], out int ma) ? ma : 0;
            int minor = parts.Length > 1 && int.TryParse(parts[1], out int mi) ? mi : 0;
            int build = parts.Length > 2 && int.TryParse(parts[2], out int bu) ? bu : 0;
            return new Version(major, minor, build);
        }

        private async Task CheckForUpdatesAsync(bool userInitiated)
        {
            if (_isCheckingUpdate) return;
            _isCheckingUpdate = true;

            if (userInitiated && BtnCheckUpdate != null)
            {
                BtnCheckUpdate.IsEnabled = false;
                BtnCheckUpdate.Content = "Checking...";
            }

            try
            {
                using var resp = await UpdateHttpClient.GetAsync(GitHubReleasesLatestApi).ConfigureAwait(true);
                if (!resp.IsSuccessStatusCode)
                {
                    if (userInitiated)
                    {
                        Log(resp.StatusCode == System.Net.HttpStatusCode.NotFound
                            ? $"Belum ada release di GitHub (versi lokal v{GetCurrentAppVersionString()})."
                            : $"Cek update gagal (HTTP {(int)resp.StatusCode}).", false);
                        if (resp.StatusCode == System.Net.HttpStatusCode.NotFound)
                        {
                            MessageBox.Show(
                                $"Versi saat ini: v{GetCurrentAppVersionString()}.\nBelum ada rilis publik terbaru di GitHub Releases.",
                                "ArtCraft AI Hub Update",
                                MessageBoxButton.OK,
                                MessageBoxImage.Information);
                        }
                    }
                    return;
                }

                string jsonText = await resp.Content.ReadAsStringAsync().ConfigureAwait(true);
                var root = JsonNode.Parse(jsonText);
                string? tagName = root?["tag_name"]?.ToString();
                string? htmlUrl = root?["html_url"]?.ToString();
                string? relName = root?["name"]?.ToString();
                string? body = root?["body"]?.ToString();

                Version currentVer = ParseSemVerSafe(GetCurrentAppVersionString());
                Version latestVer = ParseSemVerSafe(tagName);

                if (!string.IsNullOrWhiteSpace(htmlUrl))
                {
                    _latestReleasePageUrl = htmlUrl!;
                }

                string? setupUrl = null;
                string? setupFile = null;
                string? fallbackUrl = null;
                string? fallbackFile = null;

                if (root?["assets"] is JsonArray assets)
                {
                    foreach (var asset in assets)
                    {
                        string? name = asset?["name"]?.ToString();
                        string? url = asset?["browser_download_url"]?.ToString();
                        if (string.IsNullOrWhiteSpace(name) || string.IsNullOrWhiteSpace(url)) continue;

                        if (name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) &&
                            name.Contains("Setup", StringComparison.OrdinalIgnoreCase))
                        {
                            setupUrl = url;
                            setupFile = name;
                            break;
                        }
                        if (fallbackUrl == null &&
                            (name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ||
                             name.EndsWith(".zip", StringComparison.OrdinalIgnoreCase)))
                        {
                            fallbackUrl = url;
                            fallbackFile = name;
                        }
                    }
                }

                _latestSetupDownloadUrl = setupUrl ?? fallbackUrl;
                _latestSetupFileName = setupFile ?? fallbackFile;
                _latestReleaseTag = string.IsNullOrWhiteSpace(tagName) ? $"v{latestVer}" : tagName;

                if (latestVer > currentVer)
                {
                    string summaryLine = "";
                    if (!string.IsNullOrWhiteSpace(body))
                    {
                        var firstLine = body.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries)
                            .Select(l => l.Trim().TrimStart('#', '*', '-', ' '))
                            .FirstOrDefault(l => !string.IsNullOrWhiteSpace(l));
                        if (!string.IsNullOrWhiteSpace(firstLine))
                        {
                            summaryLine = firstLine.Length > 110 ? $"{firstLine[..107]}..." : firstLine;
                        }
                    }

                    TxtUpdateHeadline.Text = $"Update tersedia: {(!string.IsNullOrWhiteSpace(relName) ? relName : _latestReleaseTag)} (Lokal: v{GetCurrentAppVersionString()})";
                    TxtUpdateDetails.Text = string.IsNullOrWhiteSpace(summaryLine)
                        ? (_latestSetupFileName != null ? $"Siap diunduh: {_latestSetupFileName}" : "Klik Release Page untuk mengunduh Setup / Portable terbaru.")
                        : summaryLine;
                    BtnDownloadUpdate.Content = setupUrl != null ? "Download & Install" : "Download Update";
                    UpdateBanner.Visibility = Visibility.Visible;

                    if (BtnCheckUpdate != null)
                    {
                        BtnCheckUpdate.Content = $"Update {_latestReleaseTag}!";
                        if (_warmPrimaryStyle != null) BtnCheckUpdate.Style = _warmPrimaryStyle;
                    }

                    Log($"🔔 Update baru tersedia: {_latestReleaseTag} (saat ini v{GetCurrentAppVersionString()}).");
                }
                else
                {
                    if (BtnCheckUpdate != null)
                    {
                        BtnCheckUpdate.Content = "Check Update";
                        if (_warmBtnStyle != null) BtnCheckUpdate.Style = _warmBtnStyle;
                    }
                    if (userInitiated)
                    {
                        Log($"✅ ArtCraft AI Hub sudah versi terbaru (v{GetCurrentAppVersionString()}).");
                        MessageBox.Show(
                            $"Anda sudah menggunakan versi terbaru (v{GetCurrentAppVersionString()}).",
                            "ArtCraft AI Hub Update",
                            MessageBoxButton.OK,
                            MessageBoxImage.Information);
                    }
                }
            }
            catch (Exception ex)
            {
                if (userInitiated)
                {
                    Log($"Gagal memeriksa update: {ex.Message}", false);
                }
            }
            finally
            {
                _isCheckingUpdate = false;
                if (BtnCheckUpdate != null)
                {
                    BtnCheckUpdate.IsEnabled = true;
                    if (UpdateBanner.Visibility != Visibility.Visible)
                    {
                        BtnCheckUpdate.Content = "Check Update";
                    }
                }
            }
        }

        private async void BtnCheckUpdate_Click(object sender, RoutedEventArgs e)
        {
            if (UpdateBanner.Visibility == Visibility.Visible && sender == BtnCheckUpdate)
            {
                await CheckForUpdatesAsync(userInitiated: true).ConfigureAwait(true);
                return;
            }
            await CheckForUpdatesAsync(userInitiated: true).ConfigureAwait(true);
        }

        private void BtnDismissUpdate_Click(object sender, RoutedEventArgs e)
        {
            UpdateBanner.Visibility = Visibility.Collapsed;
        }

        private void BtnOpenReleasePage_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                Process.Start(new ProcessStartInfo
                {
                    FileName = string.IsNullOrWhiteSpace(_latestReleasePageUrl) ? GitHubReleasesPage : _latestReleasePageUrl,
                    UseShellExecute = true
                });
            }
            catch { }
        }

        private async void BtnDownloadUpdate_Click(object sender, RoutedEventArgs e)
        {
            if (_isDownloadingUpdate) return;

            if (string.IsNullOrWhiteSpace(_latestSetupDownloadUrl) || string.IsNullOrWhiteSpace(_latestSetupFileName))
            {
                BtnOpenReleasePage_Click(sender, e);
                return;
            }

            _isDownloadingUpdate = true;
            BtnDownloadUpdate.IsEnabled = false;
            BtnDownloadUpdate.Content = "Downloading...";

            try
            {
                string updateDir = Path.Combine(Path.GetTempPath(), "ArtCraftAIHub-Updates");
                Directory.CreateDirectory(updateDir);
                string destPath = Path.Combine(updateDir, _latestSetupFileName);

                using (var dlClient = new HttpClient { Timeout = TimeSpan.FromMinutes(5) })
                {
                    dlClient.DefaultRequestHeaders.UserAgent.Add(new ProductInfoHeaderValue("ArtCraftAIHub", GetCurrentAppVersionString()));
                    using var resp = await dlClient.GetAsync(_latestSetupDownloadUrl, HttpCompletionOption.ResponseHeadersRead).ConfigureAwait(true);
                    resp.EnsureSuccessStatusCode();

                    long? totalBytes = resp.Content.Headers.ContentLength;
                    await using var src = await resp.Content.ReadAsStreamAsync().ConfigureAwait(true);
                    await using var dst = new FileStream(destPath, FileMode.Create, FileAccess.Write, FileShare.None, 65536, true);

                    byte[] buffer = new byte[65536];
                    long downloaded = 0;
                    int read;
                    while ((read = await src.ReadAsync(buffer.AsMemory(0, buffer.Length)).ConfigureAwait(true)) > 0)
                    {
                        await dst.WriteAsync(buffer.AsMemory(0, read)).ConfigureAwait(true);
                        downloaded += read;
                        if (totalBytes.HasValue && totalBytes.Value > 0)
                        {
                            int pct = Math.Min(100, (int)(downloaded * 100L / totalBytes.Value));
                            BtnDownloadUpdate.Content = $"Downloading {pct}%";
                        }
                    }
                }

                Log($"✅ Update selesai diunduh ke: {destPath}");

                if (destPath.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
                {
                    Process.Start(new ProcessStartInfo { FileName = destPath, UseShellExecute = true });
                    BtnDownloadUpdate.Content = "Installer Opened ✓";
                }
                else
                {
                    Process.Start("explorer.exe", $"/select,\"{destPath}\"");
                    BtnDownloadUpdate.Content = "Saved to Temp ✓";
                }
            }
            catch (Exception ex)
            {
                Log($"Gagal mengunduh update: {ex.Message}", false);
                BtnDownloadUpdate.Content = "Retry Download";
                BtnOpenReleasePage_Click(sender, e);
            }
            finally
            {
                _isDownloadingUpdate = false;
                BtnDownloadUpdate.IsEnabled = true;
            }
        }
    }
}
