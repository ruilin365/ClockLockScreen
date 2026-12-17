using System.IO;
using System.Windows;
using Brushes = System.Windows.Media.Brushes;
using ComputerLock.Interfaces;
using ComputerLock.Platforms;
using ComputerLock.Services;

namespace ComputerLock;

public partial class WindowMain : Window, IDisposable
{
    private readonly AppSettings _appSettings;
    private readonly IGlobalLockService _globalLockService;
    private readonly ILogger _logger;
    private readonly HotkeyHook _hotkeyHook;
    private readonly IStringLocalizer<Lang> _lang;
    private readonly IWindowsMessageBox _windowsMessageBox;
    private readonly ThemeSwitchService _themeSwitchService;
    private readonly AppSettingsProvider _appSettingsProvider;

    private bool _acrylicEnabled;

    [System.Runtime.InteropServices.DllImport("user32.dll", EntryPoint = "GetWindowLongPtr")]
    private static extern IntPtr GetWindowLongPtr(IntPtr hWnd, int nIndex);

    [System.Runtime.InteropServices.DllImport("user32.dll", EntryPoint = "SetWindowLongPtr")]
    private static extern IntPtr SetWindowLongPtr(IntPtr hWnd, int nIndex, IntPtr dwNewLong);

    private Window? _freezeWindow;
    private System.Windows.Threading.DispatcherTimer? _freezeHideTimer;
    private System.Drawing.Bitmap? _freezeFull;
    private System.Drawing.Rectangle _freezeRectPx;

    private readonly NotifyIcon _notifyIcon = new();
    private readonly ContextMenuStrip _contextMenuStrip = new();

    public WindowMain(AppSettings appSettings, IGlobalLockService globalLockService, ILogger logger, HotkeyHook hotkeyHook, IStringLocalizer<Lang> lang, IWindowsMessageBox windowsMessageBox, ThemeSwitchService themeSwitchService, AppSettingsProvider appSettingsProvider)
    {
        InitializeComponent();

        _themeSwitchService = themeSwitchService;
        _appSettingsProvider = appSettingsProvider;

        _appSettings = appSettings;
        _globalLockService = globalLockService;
        _logger = logger;
        _hotkeyHook = hotkeyHook;
        _lang = lang;
        _windowsMessageBox = windowsMessageBox;

        InitializeNotifyIcon();

        EnableAcrylicBackground();

        _logger.Info("系统启动");

        RegisterLockHotkeys();
        _hotkeyHook.HotkeyPressed += (id) =>
        {
            // 锁屏快捷键：id 对应某一组绑定，锁定时把该组的预设一起带进去
            var binding = _appSettings.FindBindingByHotkeyId(id);
            if (binding != null)
            {
                if (!_globalLockService.IsLocked)
                {
                    _logger.Info($"快捷键锁定（预设：{(binding.PresetId.IsEmpty() ? "跟随首选" : binding.PresetId)}）");
                    _globalLockService.Lock(binding.PresetId);
                }
                else if (_appSettings.ScreenUnlockMethod == ScreenUnlockMethods.Hotkey && _appSettings.IsUnlockUseLockHotkey)
                {
                    _logger.Info("快捷键解锁");
                    _globalLockService.Unlock();
                }
                return;
            }

            if (id == (int)HotkeyType.Unlock)
            {
                if (_globalLockService.IsLocked)
                {
                    _logger.Info("快捷键解锁（独立解锁）");
                    _globalLockService.Unlock();
                }
            }
        };

        if (_appSettings.LockOnStartup)
        {
            _logger.Info("程序启动时锁定屏幕");
            _globalLockService.Lock();
        }

        // 液态玻璃已从本版本移除（不再加载 dock-glass.js），底栏背景捕获管线一并停用。
        // HookDockCapture(); —— 保留方法定义备将来使用
        LocationChanged += (_, _) => HideDockFreeze();
        SizeChanged += (_, _) => HideDockFreeze();
    }

    private void Window_Loaded(object sender, RoutedEventArgs e)
    {
        ApplyWebViewTransparency();
        this.Title = Lang.Title;
        EnsureNormalSize();
        // 连锁屏快捷键都没有的时候不能藏到托盘 —— 那样用户既不知道有这程序，
        // 也没有任何入口去锁屏。先露出来，引导他在界面上设一个。
        var needHotkeyGuide = !_appSettings.HasAnyLockHotkey
                              && !_appSettings.HotkeyGuideShown;

        this.WindowState = _appSettings.IsHideWindowWhenLaunch && !needHotkeyGuide
            ? WindowState.Minimized
            : WindowState.Normal;
    }

    /// <summary>
    /// 正常显示时的默认窗口尺寸
    /// </summary>
    private const double NormalWidth = 1040d;
    private const double NormalHeight = 720d;
    private const double MinNormalWidth = 560d;
    private const double MinNormalHeight = 440d;

    /// <summary>
    /// 恢复上次拖出来的窗口大小；没有记录或记录异常时用默认尺寸。
    /// 如果窗口被压缩得比最小尺寸还小（标题栏文字竖排、内容挤成一团），撑回可用的尺寸并居中。
    /// </summary>
    private void EnsureNormalSize()
    {
        if (_appSettings.WindowWidth >= MinNormalWidth && _appSettings.WindowHeight >= MinNormalHeight)
        {
            Width = _appSettings.WindowWidth;
            Height = _appSettings.WindowHeight;
            return;
        }

        if (Width >= MinNormalWidth && Height >= MinNormalHeight)
        {
            return;
        }

        _logger.Info($"主窗口尺寸异常（{Width:0}x{Height:0}），恢复为 {NormalWidth:0}x{NormalHeight:0}");
        Width = NormalWidth;
        Height = NormalHeight;
        Left = Math.Max(0, (SystemParameters.PrimaryScreenWidth - NormalWidth) / 2);
        Top = Math.Max(0, (SystemParameters.PrimaryScreenHeight - NormalHeight) / 2);
    }

    /// <summary>
    /// 记住用户拖动出来的窗口大小，下次打开还是这个尺寸
    /// </summary>
    private void SaveWindowSize()
    {
        if (WindowState != WindowState.Normal)
        {
            return;
        }
        if (ActualWidth < MinNormalWidth || ActualHeight < MinNormalHeight)
        {
            return;
        }
        _appSettings.WindowWidth = Math.Round(ActualWidth);
        _appSettings.WindowHeight = Math.Round(ActualHeight);
        try
        {
            _appSettingsProvider.SaveSettings(_appSettings);
        }
        catch (Exception ex)
        {
            _logger.Error("保存窗口尺寸失败", ex);
        }
    }

    /// <summary>
    /// 开启 Windows 11 的亚克力背景。失败就保持原有不透明外观，不影响使用。
    /// </summary>
    private void EnableAcrylicBackground()
    {
        SourceInitialized += (_, _) =>
        {
            var isDark = ResolveIsDark();
            if (!AcrylicHelper.TryEnableAcrylic(this, isDark))
            {
                _logger.Info("亚克力背景 -> 不支持，使用普通背景");
                return;
            }

            _acrylicEnabled = true;
            Background = Brushes.Transparent;
            _logger.Info($"亚克力背景 -> 已启用（{(isDark ? "深色" : "浅色")}）");
            ApplyWebViewTransparency();

            _themeSwitchService.OnThemeChanged += theme =>
            {
                var dark = theme switch
                {
                    ThemeEnum.Dark => true,
                    ThemeEnum.Light => false,
                    _ => ResolveIsDark()
                };
                AcrylicHelper.TryEnableAcrylic(this, dark);
            };
        };
    }

    /// <summary>
    /// 让 WebView2 的背景透明，桌面/材质才能透过来
    /// </summary>
    private void ApplyWebViewTransparency()
    {
        if (!_acrylicEnabled)
        {
            return;
        }

        void Apply(object? sender, Microsoft.AspNetCore.Components.WebView.BlazorWebViewInitializedEventArgs e)
        {
            e.WebView.DefaultBackgroundColor = System.Drawing.Color.Transparent;
        }

        BlazorView.BlazorWebViewInitialized -= Apply;
        BlazorView.BlazorWebViewInitialized += Apply;

        if (BlazorView.WebView is not null)
        {
            BlazorView.WebView.DefaultBackgroundColor = System.Drawing.Color.Transparent;
        }
    }

    /// <summary>
    /// 底栏液态玻璃需要「底栏背后的真实画面」作纹理：网页里的 dock-glass.js 先隐藏底栏，
    /// 再 postMessage("dock-capture") 要一张整页截图，这里用 WebView2 的 CapturePreviewAsync
    /// 截图后原样传回（base64 PNG）。
    /// </summary>
    private void HookDockCapture()
    {
        BlazorView.BlazorWebViewInitialized += (_, e) => BindDockCapture(e.WebView);
        if (BlazorView.WebView != null)
        {
            BindDockCapture(BlazorView.WebView);
        }
    }

    private void BindDockCapture(Microsoft.Web.WebView2.Wpf.WebView2 webView)
    {
        var core = webView.CoreWebView2;
        if (core == null)
        {
            return;
        }
        core.WebMessageReceived -= CoreOnWebMessageReceived;
        core.WebMessageReceived += CoreOnWebMessageReceived;
        _ = core.CallDevToolsProtocolMethodAsync("Page.enable", "{}");
    }

    private async void CoreOnWebMessageReceived(object? sender, Microsoft.Web.WebView2.Core.CoreWebView2WebMessageReceivedEventArgs e)
    {
        string? message;
        try
        {
            message = e.TryGetWebMessageAsString();
        }
        catch
        {
            return;
        }
        if (sender is not Microsoft.Web.WebView2.Core.CoreWebView2 core || message == null)
        {
            return;
        }

        if (message == "dock-unfreeze")
        {
            HideDockFreeze();
            return;
        }

        if (message.StartsWith("dock-freeze:", StringComparison.Ordinal))
        {
            // 取背景纹理第 1 步：底栏还显示着，先抓一张它的静态快照贴到顶层遮罩窗口，
            // 之后网页把底栏藏起来截图时，用户看到的是这张不动的快照（不闪）
            await FreezeDockAsync(core, message.Substring("dock-freeze:".Length));
            try
            {
                core.PostWebMessageAsString("dock-frozen");
            }
            catch
            {
                // 网页侧有超时，会自行继续
            }
            return;
        }

        if (message != "dock-capture")
        {
            return;
        }

        await CaptureDockBackdropAsync(core);
    }

    /// <summary>
    /// 把 WebView 当前画面里底栏所在的矩形区域（网页 CSS 像素：x,y,w,h）用一张无边框顶层小窗口盖住。
    /// 不用普通 WPF 元素 / WindowsFormsHost：BlazorWebView 是原生子窗口（HwndHost），普通 WPF 元素盖不上去；
    /// 独立顶层窗口一定在最上面，而且不会被 WebView2 的截图截进去。
    /// </summary>
    private async Task FreezeDockAsync(Microsoft.Web.WebView2.Core.CoreWebView2 core, string payload)
    {
        try
        {
            var parts = payload.Split(',');
            if (parts.Length < 4)
            {
                return;
            }
            var inv = System.Globalization.CultureInfo.InvariantCulture;
            if (!double.TryParse(parts[0], System.Globalization.NumberStyles.Float, inv, out var x) ||
                !double.TryParse(parts[1], System.Globalization.NumberStyles.Float, inv, out var y) ||
                !double.TryParse(parts[2], System.Globalization.NumberStyles.Float, inv, out var w) ||
                !double.TryParse(parts[3], System.Globalization.NumberStyles.Float, inv, out var h) ||
                w <= 0 || h <= 0)
            {
                return;
            }

            var hostWidth = BlazorView.ActualWidth;
            var hostHeight = BlazorView.ActualHeight;
            if (hostWidth < 1 || hostHeight < 1)
            {
                return;
            }

            using var stream = new MemoryStream();
            await core.CapturePreviewAsync(Microsoft.Web.WebView2.Core.CoreWebView2CapturePreviewImageFormat.Png, stream);
            stream.Position = 0;
            using var full = new System.Drawing.Bitmap(stream);

            var scaleX = full.Width / hostWidth;
            var scaleY = full.Height / hostHeight;
            var cx = Math.Max(0, x);
            var cy = Math.Max(0, y);
            var cw = Math.Min(w, hostWidth - cx);
            var ch = Math.Min(h, hostHeight - cy);
            if (cw < 1 || ch < 1)
            {
                return;
            }
            var px = (int)Math.Floor(cx * scaleX);
            var py = (int)Math.Floor(cy * scaleY);
            var pw = Math.Max(1, Math.Min(full.Width - px, (int)Math.Ceiling(cw * scaleX)));
            var ph = Math.Max(1, Math.Min(full.Height - py, (int)Math.Ceiling(ch * scaleY)));
            if (px < 0 || py < 0 || px + pw > full.Width || py + ph > full.Height)
            {
                return;
            }

            // 留一份含底栏的整页图（像素坐标），后面校验「新截图里底栏是否真的没了」要用
            _freezeFull?.Dispose();
            _freezeFull = full.Clone(new System.Drawing.Rectangle(0, 0, full.Width, full.Height),
                System.Drawing.Imaging.PixelFormat.Format32bppArgb);
            _freezeRectPx = new System.Drawing.Rectangle(px, py, pw, ph);

            using var crop = full.Clone(_freezeRectPx, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
            using var png = new MemoryStream();
            crop.Save(png, System.Drawing.Imaging.ImageFormat.Png);
            png.Position = 0;
            var source = new System.Windows.Media.Imaging.BitmapImage();
            source.BeginInit();
            source.CacheOption = System.Windows.Media.Imaging.BitmapCacheOption.OnLoad;
            source.StreamSource = png;
            source.EndInit();
            source.Freeze();

            // 不再弹冻结快照小窗口（会在屏幕底栏上方露出一块快照方框）：
            // 这里只保留全页图 _freezeFull 供底栏是否隐藏干净的校验，网页侧直接隐藏底栏后截图
            _ = source;
        }
        catch (Exception ex)
        {
            _logger.Error("底栏冻结快照失败", ex);
        }
    }

    private void ShowFreezeWindow(System.Windows.Media.ImageSource source, double x, double y, double w, double h)
    {
        try
        {
            if (_freezeWindow == null)
            {
                var image = new System.Windows.Controls.Image
                {
                    Stretch = System.Windows.Media.Stretch.Fill,
                    IsHitTestVisible = false
                };
                _freezeWindow = new Window
                {
                    WindowStyle = WindowStyle.None,
                    ResizeMode = System.Windows.ResizeMode.NoResize,
                    ShowInTaskbar = false,
                    ShowActivated = false,
                    // 必须用透明分层窗口（WS_EX_LAYERED + 全透明背景）才保证彻底无边框/无标题栏：
                    // 普通 WindowStyle.None 窗口在部分环境仍会被系统画出标题栏和关闭按钮
                    AllowsTransparency = true,
                    Background = System.Windows.Media.Brushes.Transparent,
                    Owner = this,
                    Focusable = false,
                    IsHitTestVisible = false,
                    WindowStartupLocation = WindowStartupLocation.Manual,
                    Content = image
                };
                _freezeWindow.SourceInitialized += (_, _) =>
                {
                    // 纯展示：鼠标穿透（WS_EX_TRANSPARENT）+ 不抢激活（WS_EX_NOACTIVATE）
                    try
                    {
                        var hwnd = new System.Windows.Interop.WindowInteropHelper(_freezeWindow).Handle;
                        var ex = GetWindowLongPtr(hwnd, -20).ToInt64();
                        SetWindowLongPtr(hwnd, -20, new IntPtr(ex | 0x20 | 0x08000000));
                    }
                    catch
                    {
                        // 失败只影响穿透
                    }
                };
            }
            ((System.Windows.Controls.Image)_freezeWindow.Content).Source = source;
            var inWindow = BlazorView.TranslatePoint(new System.Windows.Point(Math.Max(0, x), Math.Max(0, y)), this);
            _freezeWindow.Left = Left + inWindow.X;
            _freezeWindow.Top = Top + inWindow.Y;
            _freezeWindow.Width = w;
            _freezeWindow.Height = h;
            if (!_freezeWindow.IsVisible)
            {
                _freezeWindow.Show();
            }
            // 兜底：网页侧若因标签页不可见/消息丢失没能发回 dock-unfreeze，1.2 秒后自动收起，
            // 绝不让这块快照小窗口滞留在屏幕上
            if (_freezeHideTimer == null)
            {
                _freezeHideTimer = new System.Windows.Threading.DispatcherTimer
                {
                    Interval = TimeSpan.FromMilliseconds(1200)
                };
                _freezeHideTimer.Tick += (_, _) =>
                {
                    _freezeHideTimer?.Stop();
                    HideDockFreeze();
                };
            }
            _freezeHideTimer.Stop();
            _freezeHideTimer.Start();
        }
        catch (Exception ex)
        {
            _logger.Error("显示底栏冻结快照失败", ex);
        }
    }

    private void HideDockFreeze()
    {
        try
        {
            _freezeHideTimer?.Stop();
            if (_freezeWindow != null && _freezeWindow.IsVisible)
            {
                _freezeWindow.Hide();
                ((System.Windows.Controls.Image)_freezeWindow.Content).Source = null;
            }
        }
        catch
        {
            // 关闭失败不影响主流程
        }
        _freezeFull?.Dispose();
        _freezeFull = null;
    }

    /// <summary>
    /// 抓「底栏背后的干净画面」：用 CDP Page.captureScreenshot 让渲染器直接出当前帧。
    /// 不用 CapturePreviewAsync：它拿到的是 WebView2 已经呈现过的旧帧（底栏还在里面），
    /// 那正是镜片/底座里出现两层底栏重影的来源。
    /// 出图后再和冻结图（含底栏）做像素比对：几乎一样说明底栏没藏干净，回 "stale" 让网页等一下重抓。
    /// </summary>
    private async Task CaptureDockBackdropAsync(Microsoft.Web.WebView2.Core.CoreWebView2 core)
    {
        try
        {
            await Task.Delay(40);
            var json = await core.CallDevToolsProtocolMethodAsync("Page.captureScreenshot", "{\"format\":\"png\"}");
            string? data = null;
            using (var doc = System.Text.Json.JsonDocument.Parse(json))
            {
                if (doc.RootElement.ValueKind == System.Text.Json.JsonValueKind.Object &&
                    doc.RootElement.TryGetProperty("data", out var d))
                {
                    data = d.GetString();
                }
            }
            if (string.IsNullOrEmpty(data))
            {
                core.PostWebMessageAsString("dock-capture:error");
                return;
            }
            if (IsDockStillVisible(data))
            {
                core.PostWebMessageAsString("dock-capture:stale");
                return;
            }
            core.PostWebMessageAsString("dock-capture:" + data);
        }
        catch (Exception ex)
        {
            _logger.Error("底栏玻璃截图失败", ex);
            try
            {
                core.PostWebMessageAsString("dock-capture:error");
            }
            catch
            {
                // 网页侧会超时恢复底栏显示
            }
        }
    }

    private bool IsDockStillVisible(string base64Png)
    {
        try
        {
            if (_freezeFull == null || _freezeRectPx.Width < 2 || _freezeRectPx.Height < 2)
            {
                return false;
            }
            using var ms = new MemoryStream(Convert.FromBase64String(base64Png));
            using var fresh = new System.Drawing.Bitmap(ms);
            if (fresh.Width != _freezeFull.Width || fresh.Height != _freezeFull.Height)
            {
                return false;
            }
            var r = _freezeRectPx;
            r.Intersect(new System.Drawing.Rectangle(0, 0, fresh.Width, fresh.Height));
            if (r.Width < 2 || r.Height < 2)
            {
                return false;
            }
            long sum = 0;
            long count = 0;
            for (var py = r.Top; py < r.Bottom; py += 4)
            {
                for (var px = r.Left; px < r.Right; px += 4)
                {
                    var a = _freezeFull.GetPixel(px, py);
                    var b = fresh.GetPixel(px, py);
                    sum += Math.Abs(a.R - b.R) + Math.Abs(a.G - b.G) + Math.Abs(a.B - b.B);
                    count += 3;
                }
            }
            return count > 0 && sum / (double)count < 1.0;
        }
        catch
        {
            return false;
        }
    }

    private bool ResolveIsDark()
    {
        if (_appSettings.AppTheme == ThemeEnum.Dark)
        {
            return true;
        }
        if (_appSettings.AppTheme == ThemeEnum.Light)
        {
            return false;
        }
        return IsSystemDark();
    }

    private static bool IsSystemDark()
    {
        try
        {
            using var key = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(
                @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
            return key?.GetValue("AppsUseLightTheme") is int value && value == 0;
        }
        catch
        {
            return false;
        }
    }

    private void InitializeNotifyIcon()
    {

        var btnShowWindow = new ToolStripMenuItem(Lang.ShowMainWindow);
        btnShowWindow.Click += (_, _) => ShowMainWindow();
        _contextMenuStrip.Items.Add(btnShowWindow);

        var btnLock = new ToolStripMenuItem(Lang.DoLock);
        btnLock.Click += (_, _) =>
        {
            _logger.Info("托盘锁定");
            _globalLockService.Lock();
        };
        _contextMenuStrip.Items.Add(btnLock);

        var btnClose = new ToolStripMenuItem(Lang.Exit);
        btnClose.Click += (_, _) =>
        {
            _logger.Info("托盘关闭");
            System.Windows.Application.Current.Shutdown();
        };
        _contextMenuStrip.Items.Add(btnClose);

        _notifyIcon.ContextMenuStrip = _contextMenuStrip;
        // 托盘用白色线条版（tray.ico），应用/窗体图标仍是 icon.ico
        var iconUri = new Uri($"pack://application:,,,/{System.Reflection.Assembly.GetEntryAssembly()!.GetName().Name};component/tray.ico");
        Stream iconStream = System.Windows.Application.GetResourceStream(iconUri).Stream;
        _notifyIcon.Icon = new Icon(iconStream);
        _notifyIcon.Text = Lang.Title;
        _notifyIcon.Click += (_, e) =>
        {
            var args = e as MouseEventArgs;
            if (args is not { Button: MouseButtons.Left })
            {
                return;
            }
            ShowMainWindow();
        };
        _notifyIcon.Visible = true;
    }

    private void ShowMainWindow()
    {
        EnsureNormalSize();
        this.ShowInTaskbar = true;
        this.WindowState = WindowState.Normal;
        this.Activate();
    }

    private void Window_StateChanged(object sender, EventArgs e)
    {
        if (this.WindowState == WindowState.Minimized)
        {
            this.ShowInTaskbar = false;
            return;
        }

        // 从最小化恢复的路径不止托盘菜单一个（点任务栏、Alt+Tab 都算），统一在这里兜住尺寸
        this.ShowInTaskbar = true;
        EnsureNormalSize();
    }

    private void Window_Closing(object sender, System.ComponentModel.CancelEventArgs e)
    {
        // 窗口可能以前台正常尺寸开着，关闭（或缩到托盘）前把尺寸记下来
        SaveWindowSize();

        if (_appSettings.IsHideWindowWhenClose)
        {
            this.WindowState = WindowState.Minimized;
            e.Cancel = true;
        }
    }
    private void Window_KeyDown(object sender, System.Windows.Input.KeyEventArgs e)
    {
        if (_appSettings.IsHideWindowWhenEsc)
        {
            if (e.Key == System.Windows.Input.Key.Escape)
            {
                this.WindowState = WindowState.Minimized;
                this.ShowInTaskbar = false;
            }
        }
    }

    /// <summary>
    /// 注册全部锁屏快捷键（多组：每组各自 id，解锁键 91 不受影响）
    /// </summary>
    private void RegisterLockHotkeys()
    {
        if (!_appSettings.HasAnyLockHotkey)
        {
            return;
        }

        _logger.Info($"注册锁屏热键，共 {_appSettings.LockHotkeys.Count} 组");
        var failures = LockHotkeys.RegisterAll(_hotkeyHook, _appSettings, _logger);
        foreach (var failure in failures)
        {
            _windowsMessageBox.Show($"{_lang["ExRegistFailed"]}{failure.Error.Message}");
        }
    }
    public void Dispose()
    {
        _logger.Info("系统资源释放，系统关闭");
        _notifyIcon.Dispose();
        _globalLockService.Dispose();
    }
}