using ComputerLock.Interfaces;
using JiuLing.TitleBarKit;
using System.Drawing;

namespace ComputerLock.Shared;

public partial class MainLayout : IDisposable
{
    private bool _isDarkMode;
    private MudThemeProvider _mudThemeProvider = null!;
    private MudTheme _customTheme = null!;

    [Inject]
    private TitleBarService TitleBarService { get; set; } = null!;

    [Inject]
    private AppSettings AppSettings { get; set; } = null!;

    [Inject]
    private IStringLocalizer<Lang> Lang { get; set; } = null!;

    [Inject]
    private IGlobalLockService GlobalLockService { get; set; } = null!;

    [Inject]
    private ILogger Logger { get; set; } = null!;

    [Inject]
    private ISnackbar Snackbar { get; set; } = null!;

    [Inject]
    private ThemeSwitchService ThemeSwitchService { get; set; } = null!;

    [Inject]
    private UiSettingsService UiSettingsService { get; set; } = null!;

    [Inject]
    private IDialogService DialogService { get; set; } = null!;

    [Inject]
    private NavigationManager Navigation { get; set; } = null!;

    /// <summary>
    /// 悬浮底栏的玻璃滑块停在哪个导航项下（按 5 个固定路由的顺序）
    /// </summary>
    private static readonly string[] NavRoutes =
    [
        "lock-settings", "unlock-settings", "general-settings", "about"
    ];

    private int _activeNavIndex;

    private int ResolveNavIndex(string? location)
    {
        if (string.IsNullOrEmpty(location))
        {
            return 0;
        }
        var path = location;
        var query = path.IndexOfAny(['?', '#']);
        if (query >= 0)
        {
            path = path[..query];
        }
        // 取最后一段路径做「相等」比较：不能用 EndsWith，
        // 否则 "unlock-settings" 会被 "lock-settings" 抢先匹配到，底栏滑块永远停在第一项
        path = path.TrimEnd('/');
        var slash = path.LastIndexOf('/');
        var segment = slash >= 0 ? path[(slash + 1)..] : path;
        for (var i = 0; i < NavRoutes.Length; i++)
        {
            if (string.Equals(segment, NavRoutes[i], StringComparison.OrdinalIgnoreCase))
            {
                return i;
            }
        }
        return 0;
    }

    private void OnLocationChanged(object? sender, Microsoft.AspNetCore.Components.Routing.LocationChangedEventArgs e)
    {
        _activeNavIndex = ResolveNavIndex(e.Location);
        _ = InvokeAsync(StateHasChanged);
    }

    /// <summary>
    /// 当前导航栏样式：悬浮底栏（默认）或侧边栏
    /// </summary>
    private bool IsSidebar => AppSettings.NavigationBarStyle == NavigationBarStyle.Sidebar;

    /// <summary>
    /// 玻璃效果已从本版本移除：固定走无玻璃样式（底栏实色、弹窗实色、开关/分段不毛玻璃）。
    /// 仍保留 glass-none 类名，让 app.css 里的无玻璃覆盖规则生效。
    /// </summary>
    private string GlassClass => "glass-none";

    /// <summary>
    /// 当前主色调（非法值退回默认蓝）
    /// </summary>
    private string AccentHex => NormalizeColor(AppSettings.AccentColor, "#0078D4");

    protected override async Task OnInitializedAsync()
    {
        await base.OnInitializedAsync();

        _customTheme = BuildTheme();

        await SwitchThemeAsync(AppSettings.AppTheme);

        _activeNavIndex = ResolveNavIndex(Navigation.Uri);
        Navigation.LocationChanged += OnLocationChanged;
        ThemeSwitchService.OnThemeChanged += OnThemeChanged;
        UiSettingsService.Changed += OnUiSettingsChanged;
    }

    /// <summary>
    /// 首次渲染后 MudThemeProvider 才被 @ref 绑定，主题设成「跟随系统」时要在这里重新取一次，
    /// 否则拿不到真实的系统主题
    /// </summary>
    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        await base.OnAfterRenderAsync(firstRender);

        if (!firstRender)
        {
            return;
        }

        if (AppSettings.AppTheme == ThemeEnum.System && _mudThemeProvider != null)
        {
            await SwitchThemeAsync(ThemeEnum.System);
        }

        // 没有锁屏快捷键的话，除了托盘就没别的入口了，第一次启动引导一次
        if (!AppSettings.HasAnyLockHotkey && !AppSettings.HotkeyGuideShown)
        {
            // 等界面完全就绪，否则对话框可能挂在半渲染的容器上
            await Task.Delay(400);
            await ShowHotkeyGuideAsync();
        }
    }

    /// <summary>
    /// 按当前主色调和明暗模式生成 MudBlazor 主题
    /// </summary>
    private MudTheme BuildTheme()
    {
        var accent = AccentHex;
        var accentDark = AdjustForDark(accent);

        return new MudTheme()
        {
            LayoutProperties = new LayoutProperties
            {
                AppbarHeight = "40px",
                DrawerWidthLeft = "210px",
                DefaultBorderRadius = "12px"
            },

            PaletteLight = new PaletteLight()
            {
                Primary = accent,
                Secondary = accent,
                Tertiary = accent,
                AppbarBackground = "#00000000",
                AppbarText = accent,
                Background = "#EEF0F4",
                Surface = "#FBFBFE",
                DrawerBackground = "#FBFBFE",
                DrawerText = "#1A1C1E",
                TextPrimary = "#1A1C1E",
                TextSecondary = "#5D6167",
                LinesDefault = "#00000014",
                ActionDefault = "#4A4D52",
                HoverOpacity = 0.06,
                Success = "#34A853",
                Error = "#E5484D",
                Warning = "#F5A524",
                Info = "#3B82F6"
            },

            PaletteDark = new PaletteDark()
            {
                Primary = accentDark,
                Secondary = accentDark,
                Tertiary = accentDark,
                AppbarBackground = "#00000000",
                AppbarText = accentDark,
                Background = "#0F1115",
                Surface = "#1A1D23",
                DrawerBackground = "#1A1D23",
                DrawerText = "#E8EAED",
                TextPrimary = "#E8EAED",
                TextSecondary = "#A2A6AE",
                LinesDefault = "#FFFFFF14",
                ActionDefault = "#B6BAC2",
                HoverOpacity = 0.06,
                Success = "#5BD27A",
                Error = "#FF6B6E",
                Warning = "#FFC857",
                Info = "#6CB6FF"
            }
        };
    }

    private async void OnThemeChanged(ThemeEnum theme)
    {
        await InvokeAsync(async () =>
        {
            await SwitchThemeAsync(theme);
        });
    }

    private void OnUiSettingsChanged()
    {
        _ = InvokeAsync(() =>
        {
            _customTheme = BuildTheme();
            StateHasChanged();
        });
    }

    /// <summary>
    /// 弹出「设置锁屏快捷键」引导
    /// </summary>
    private async Task ShowHotkeyGuideAsync()
    {
        var options = new DialogOptions
        {
            CloseButton = false,
            MaxWidth = MaxWidth.Small,
            FullWidth = true,
            CloseOnEscapeKey = true
        };

        var dialog = await DialogService.ShowAsync<HotkeyGuide>("", options);
        await dialog.Result;
        await InvokeAsync(StateHasChanged);
    }

    private async Task SwitchThemeAsync(ThemeEnum theme)
    {
        _isDarkMode = theme switch
        {
            // OnInitializedAsync 阶段 @ref 还没绑定，_mudThemeProvider 是 null，
            // 直接 await 会 NRE 导致启动闪退（默认设置就是「跟随系统」）。这时先读注册表。
            ThemeEnum.System => _mudThemeProvider != null
                ? await _mudThemeProvider.GetSystemDarkModeAsync()
                : IsSystemDarkMode(),
            ThemeEnum.Light => false,
            ThemeEnum.Dark => true,
            _ => _isDarkMode
        };
        await InvokeAsync(StateHasChanged);
    }

    /// <summary>
    /// 把主色调往白色方向提亮一点，深色模式下更醒目
    /// </summary>
    internal static string AdjustForDark(string hex)
    {
        try
        {
            var c = ColorTranslator.FromHtml(hex);
            const double ratio = 0.32;
            var r = (int)Math.Round(c.R + ((255 - c.R) * ratio));
            var g = (int)Math.Round(c.G + ((255 - c.G) * ratio));
            var b = (int)Math.Round(c.B + ((255 - c.B) * ratio));
            return $"#{r:X2}{g:X2}{b:X2}";
        }
        catch
        {
            return hex;
        }
    }

    private static string NormalizeColor(string? input, string fallback)
    {
        if (string.IsNullOrWhiteSpace(input))
        {
            return fallback;
        }
        var value = input.Trim();
        if (!value.StartsWith('#'))
        {
            value = "#" + value;
        }
        return value.Length == 7 || value.Length == 9 ? value : fallback;
    }

    /// <summary>
    /// 读注册表判断系统是否为深色模式（不依赖 MudThemeProvider）
    /// </summary>
    private static bool IsSystemDarkMode()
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

    private void MouseDown()
    {
        TitleBarService.DragHandler.DragMove();
    }

    public void Dispose()
    {
        Navigation.LocationChanged -= OnLocationChanged;
        ThemeSwitchService.OnThemeChanged -= OnThemeChanged;
        UiSettingsService.Changed -= OnUiSettingsChanged;
    }
}
