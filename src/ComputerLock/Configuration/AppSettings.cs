using System.Text.Json.Serialization;

using ComputerLock.Models;

namespace ComputerLock.Configuration;
public class AppSettings
{
    [JsonIgnore]
    private HotkeyTools? _hotkeyTools;

    public void Initialize(HotkeyTools hotkeyTools)
    {
        _hotkeyTools = hotkeyTools;
    }

    /// <summary>
    /// 主题
    /// </summary>
    [JsonPropertyName("AppThemeInt")]
    public ThemeEnum AppTheme { get; set; } = ThemeEnum.System;

    /// <summary>
    /// 按下 ESC 键后最小化到托盘
    /// </summary>
    public bool IsHideWindowWhenEsc { get; set; } = false;

    /// <summary>
    /// 关闭窗口时最小化到托盘
    /// </summary>
    public bool IsHideWindowWhenClose { get; set; } = true;

    /// <summary>
    /// 启动后最小化到托盘
    /// </summary>
    public bool IsHideWindowWhenLaunch { get; set; } = true;

    /// <summary>
    /// 自动移动鼠标
    /// </summary>
    public bool IsDisableWindowsLock { get; set; } = true;

    /// <summary>
    /// Windows 锁定时自动解锁程序
    /// </summary>
    public bool IsUnlockWhenWindowsLock { get; set; } = true;

    /// <summary>
    /// 锁定时显示动画
    /// </summary>
    public bool LockAnimation { get; set; } = true;

    /// <summary>
    /// 锁定提示
    /// </summary>
    public bool LockTips { get; set; } = false;

    /// <summary>
    /// 自定义锁定提示文案
    /// </summary>
    public string? LockTipsMessage { get; set; }

    /// <summary>
    /// 程序启动时锁定
    /// </summary>
    public bool LockOnStartup { get; set; } = false;

    /// <summary>
    /// 自动锁定的秒数
    /// </summary>
    public int AutoLockSecond { get; set; } = 0;

    /// <summary>
    /// 自动锁定的分钟数
    /// </summary>
    public int AutoLockMinute => AutoLockSecond / 60;

    /// <summary>
    /// 密码框的位置
    /// </summary>
    public ScreenLocationEnum PasswordInputLocation { get; set; } = ScreenLocationEnum.Center;

    /// <summary>
    /// 语言
    /// </summary>
    public LangEnum Lang { get; set; } = LangEnum.zh;

    /// <summary>
    /// 解锁密码
    /// </summary>
    public string Password { get; set; } = "";

    /// <summary>
    /// 锁屏快捷键（兼容旧配置：指向第一组）。真正的数据在 LockHotkeys 列表里
    /// </summary>
    [JsonPropertyName("ShortcutKeyForLock")]
    public string LockHotkeyString
    {
        get => LockHotkeys.FirstOrDefault()?.HotkeyString ?? "";
        set
        {
            var value2 = value ?? "";
            if (value2.IsEmpty() && LockHotkeys.Count == 0)
            {
                return;
            }

            if (LockHotkeys.Count == 0)
            {
                LockHotkeys.Add(new LockHotkeyBinding());
            }
            LockHotkeys[0].HotkeyString = value2;
        }
    }

    /// <summary>
    /// 锁屏快捷键(映射到按键名称，用于主界面显示)
    /// </summary>
    [JsonIgnore]
    public string LockHotkeyDisplay => _hotkeyTools?.StringKeyToDisplay(LockHotkeyString) ?? "";

    /// <summary>
    /// 锁屏快捷键（第一组，兼容旧调用）
    /// </summary>
    [JsonIgnore]
    public Hotkey? LockHotkey => _hotkeyTools?.StringKeyToHotkey(LockHotkeyString);

    /// <summary>
    /// 多组锁屏快捷键：每组 = 快捷键 + 对应预设
    /// </summary>
    public List<LockHotkeyBinding> LockHotkeys { get; set; } = [];

    /// <summary>
    /// 锁屏画面预设列表（出厂自带「模糊时钟」「透明」两套）
    /// </summary>
    public List<LockPreset> LockPresets { get; set; } = Models.LockPresets.CreateBuiltins();

    /// <summary>
    /// 首选预设 Id。无操作自动锁定、启动锁定这些"没有指定快捷键"的场合用它；
    /// 默认为「编辑中」，在「显示与交互」里一改外观就会自动覆盖保存到这一套并设为首选。
    /// </summary>
    public string PreferredPresetId { get; set; } = Models.LockPresets.EditingId;

    /// <summary>
    /// 有没有任何一组锁屏快捷键
    /// </summary>
    [JsonIgnore]
    public bool HasAnyLockHotkey => LockHotkeys.Any(x => x.HotkeyString.IsNotEmpty());

    /// <summary>
    /// 所有有效锁屏热键（解析后）
    /// </summary>
    [JsonIgnore]
    public List<Hotkey> ParsedLockHotkeys => LockHotkeys
        .Select(x => _hotkeyTools?.StringKeyToHotkey(x.HotkeyString))
        .Where(x => x != null)
        .Select(x => x!)
        .ToList();

    /// <summary>
    /// 把字符串快捷键解析成 Hotkey（给注册辅助用）
    /// </summary>
    public Hotkey? HotkeyFromString(string shortcutKey) => _hotkeyTools?.StringKeyToHotkey(shortcutKey);

    /// <summary>
    /// 按 id 找对应的快捷键绑定（HotkeyHook 回调里用）
    /// </summary>
    public LockHotkeyBinding? FindBindingByHotkeyId(int hotkeyId)
    {
        if (hotkeyId == (int)HotkeyType.Lock)
        {
            // 旧 id 兜底：等同于第一组
            return LockHotkeys.FirstOrDefault();
        }

        if (!Models.LockHotkeys.IsLockId(hotkeyId))
        {
            return null;
        }

        var index = Models.LockHotkeys.IndexOf(hotkeyId);
        return index >= 0 && index < LockHotkeys.Count ? LockHotkeys[index] : null;
    }

    /// <summary>
    /// 解析本次锁定该用哪套预设：显式指定的 &gt; 首选 &gt; null（用当前外观）
    /// </summary>
    public LockPreset? ResolveLockPreset(string? presetId)
    {
        if (presetId.IsNotEmpty())
        {
            return LockPresets.FirstOrDefault(x => x.Id == presetId);
        }

        if (PreferredPresetId.IsNotEmpty())
        {
            return LockPresets.FirstOrDefault(x => x.Id == PreferredPresetId);
        }

        return null;
    }

    /// <summary>
    /// 把当前外观覆盖保存到「编辑中」预设，并把它设为首选。
    /// 「显示与交互」里任何外观改动都走这里：改完直接按跟随首选的快捷键（或等自动锁定）就能试到当前效果。
    /// </summary>
    public void SaveEditingPreset()
    {
        var preset = LockPresets.FirstOrDefault(x => x.Id == Models.LockPresets.EditingId);
        if (preset == null)
        {
            preset = new LockPreset { Id = Models.LockPresets.EditingId, Name = "编辑中" };
            LockPresets.Add(preset);
        }
        preset.Appearance = CaptureAppearance();
        PreferredPresetId = Models.LockPresets.EditingId;
    }

    /// <summary>
    /// 把当前外观拷贝成一份快照
    /// </summary>
    public LockAppearance CaptureAppearance()
    {
        var result = new LockAppearance();
        var sourceType = typeof(AppSettings);
        var targetType = typeof(LockAppearance);
        foreach (var name in AppearancePropertyNames)
        {
            var source = sourceType.GetProperty(name);
            var target = targetType.GetProperty(name);
            if (source == null || target == null || !target.CanWrite)
            {
                continue;
            }
            target.SetValue(result, source.GetValue(this));
        }
        return result;
    }

    /// <summary>
    /// 把一份外观快照套到当前设置上
    /// </summary>
    public void ApplyAppearance(LockAppearance appearance)
    {
        var sourceType = typeof(LockAppearance);
        var targetType = typeof(AppSettings);
        foreach (var name in AppearancePropertyNames)
        {
            var source = sourceType.GetProperty(name);
            var target = targetType.GetProperty(name);
            if (source == null || target == null || !target.CanWrite)
            {
                continue;
            }
            target.SetValue(this, source.GetValue(appearance));
        }
    }

    /// <summary>
    /// 解锁时使用锁屏快捷键
    /// </summary>
    public bool IsUnlockUseLockHotkey { get; set; } = true;

    /// <summary>
    /// 解锁快捷键
    /// </summary>
    public string UnlockHotkeyString { get; set; } = "";

    /// <summary>
    /// 解锁快捷键
    /// </summary>
    [JsonIgnore]
    public Hotkey? UnlockHotkey => _hotkeyTools?.StringKeyToHotkey(UnlockHotkeyString);

    /// <summary>
    /// 启用密码框
    /// </summary>
    public bool EnablePasswordBox { get; set; } = true;

    /// <summary>
    /// 自动隐藏密码框
    /// </summary>
    public bool IsHidePasswordWindow { get; set; } = true;

    /// <summary>
    /// 密码框激活方式
    /// </summary>
    public PasswordBoxActiveMethodEnum PasswordBoxActiveMethod { get; set; } = PasswordBoxActiveMethodEnum.KeyboardDown | PasswordBoxActiveMethodEnum.MouseDown;

    /// <summary>
    /// 自动隐藏鼠标光标
    /// </summary>
    public bool IsHideMouseCursor { get; set; } = false;

    /// <summary>
    /// 屏幕解锁方式
    /// </summary>
    public ScreenUnlockMethods ScreenUnlockMethod { get; set; } = ScreenUnlockMethods.Hotkey;

    /// <summary>
    /// 锁屏状态展示
    /// </summary>
    public LockStatusDisplay LockStatusDisplay { get; set; } = LockStatusDisplay.BreathingTop;

    /// <summary>
    /// 启用软件渲染
    /// </summary>
    public bool IsEnableSoftwareRendering { get; set; } = true;

    /// <summary>
    /// 锁定后执行关机/休眠（秒）
    /// </summary>
    public int AutoPowerSecond { get; set; } = 0;

    /// <summary>
    /// 锁定后执行关机/休眠（分钟）
    /// </summary>
    public int AutoPowerMinute => AutoPowerSecond / 60;

    /// <summary>
    /// 锁定后自动执行的电源操作类型
    /// </summary>
    public PowerActionType AutoPowerActionType { get; set; } = PowerActionType.Shutdown;

    /// <summary>
    /// 锁屏样式：0 完全透明 / 1 黑色遮罩 / 2 翻页时钟
    /// 已被三个独立开关取代，只为读取老配置保留
    /// </summary>
    [Obsolete("已改为 LockBlurEnabled / LockMaskEnabled / LockClockEnabled 三个独立开关")]
    public LockScreenStyle LockStyle { get; set; } = LockScreenStyle.Clock;

    /// <summary>
    /// 屏幕模糊（毛玻璃）开关
    /// </summary>
    public bool LockBlurEnabled { get; set; } = true;

    /// <summary>
    /// 模糊实现方式：实时（DWM 材质）/ 定格（截屏后自模糊）
    /// </summary>
    public LockBlurMode LockBlurMode { get; set; } = LockBlurMode.Frozen;

    /// <summary>
    /// 定格模式的模糊程度（0-100，对应模糊半径）。
    /// 默认给得很轻，太糊就只剩一片色块，看不出背后有没有东西在动
    /// </summary>
    public double LockBlurStrength { get; set; } = 8;

    /// <summary>
    /// 实时模式的取景刷新频率（1-10 fps）。越高越跟得上屏幕变化，也越费 CPU
    /// </summary>
    public double LockBlurRefreshRate { get; set; } = 3;

    /// <summary>
    /// 实时取景的截取分辨率（相对屏幕原分辨率的百分比，10–100）。
    /// 越高越清晰，但每帧要处理的像素数按面积增长，CPU 占用也跟着涨。
    /// 默认给 50：再往下省不了多少 CPU，边缘的彩色镶边却明显起来。
    /// </summary>
    public double LockBlurLiveScale { get; set; } = 50;

    /// <summary>
    /// 全屏遮罩开关。遮罩就是铺满整屏的一层颜色，可以是任意纯色或渐变，
    /// 本质上就是一个「能指定颜色的全屏蒙版」
    /// </summary>
    public bool LockMaskEnabled { get; set; } = true;

    /// <summary>
    /// 翻页时钟开关
    /// </summary>
    public bool LockClockEnabled { get; set; } = true;

    /// <summary>
    /// 遮罩的不透明度（0-100）
    /// </summary>
    public double LockMaskOpacity { get; set; } = 35;

    /// <summary>
    /// 遮罩填充方式：纯色 / 渐变
    /// </summary>
    public ClockBackgroundMode MaskFillMode { get; set; } = ClockBackgroundMode.Solid;

    /// <summary>
    /// 遮罩颜色（纯色时使用，渐变时为起始色）
    /// </summary>
    public string MaskColor1 { get; set; } = "#000000";

    /// <summary>
    /// 遮罩颜色（渐变时为结束色）
    /// </summary>
    public string MaskColor2 { get; set; } = "#000000";

    /// <summary>
    /// 遮罩渐变角度（0-360，0 为从左到右）
    /// </summary>
    public double MaskAngle { get; set; } = 45;

    /// <summary>
    /// 遮罩当前选中的预设配色 Id，空表示自定义
    /// </summary>
    public string MaskPreset { get; set; } = "bg-black";

    /// <summary>
    /// 遮罩渐变是否流动
    /// </summary>
    public bool MaskAnimated { get; set; } = true;

    /// <summary>
    /// 遮罩渐变流动速度百分比（50-300）
    /// </summary>
    public double MaskSpeed { get; set; } = 175;

    /// <summary>
    /// 锁定时屏蔽任务管理器。
    /// 走的是注册表策略 DisableTaskMgr，部分杀软会当恶意行为拦截。
    /// </summary>
    public bool LockDisableTaskManager { get; set; }

    /// <summary>
    /// 是否已经提示过「设置锁屏快捷键」。
    /// 只在第一次缺快捷键时弹一次，之后只在界面上留提示条。
    /// </summary>
    public bool HotkeyGuideShown { get; set; }

    /// <summary>
    /// 是否已经把「时钟背景」迁移成「遮罩颜色」。
    /// 老配置里没有这个字段，读出来是 false，正好用来做一次性迁移。
    /// </summary>
    public bool MaskFillMigrated { get; set; }

    /// <summary>
    /// 翻页时钟（数字与牌面）的不透明度（0-100）
    /// </summary>
    public double ClockOpacity { get; set; } = 80;

    /// <summary>
    /// 时钟字体预设 Id（见 ClockFonts）
    /// </summary>
    public string ClockFontId { get; set; } = ClockFonts.DefaultId;

    /// <summary>
    /// 用户导入的字体文件路径（ClockFontId 为 custom 时使用）
    /// </summary>
    public string ClockCustomFontPath { get; set; } = "";

    /// <summary>
    /// 用户导入字体的家族名
    /// </summary>
    public string ClockCustomFontName { get; set; } = "";

    /// <summary>
    /// 时钟垂直位置偏移，屏幕高度的百分比（-30 ~ 30）
    /// </summary>
    public double ClockOffsetY { get; set; }

    /// <summary>
    /// 牌面圆角（0-60）
    /// </summary>
    public double ClockCardRadius { get; set; } = 20;

    /// <summary>
    /// 牌面浓度：牌面底色的不透明度（0-100，0 只剩数字）
    /// </summary>
    public double ClockCardShade { get; set; } = 90;

    /// <summary>
    /// 是否显示牌面边框
    /// </summary>
    public bool ClockCardBorder { get; set; } = true;

    /// <summary>
    /// 是否显示牌面中缝
    /// </summary>
    public bool ClockSeamLine { get; set; } = true;

    /// <summary>
    /// 翻页速度百分比（50-200，越大越快）
    /// </summary>
    public double ClockFlipSpeed { get; set; } = 100;

    /// <summary>
    /// 动画帧率上限（15-60）。翻页、光条、背景漂移都受它约束，调低省 CPU，调高更顺
    /// </summary>
    public double AnimationFrameRate { get; set; } = 90;

    /// <summary>
    /// 时钟大小百分比（50-150）
    /// </summary>
    public double ClockScale { get; set; } = 130;

    /// <summary>
    /// 翻页时钟是否显示秒
    /// </summary>
    public bool ClockShowSeconds { get; set; } = true;

    /// <summary>
    /// 时分秒各自两位数字之间的间距（像素，0-80）
    /// </summary>
    public double ClockCardGap { get; set; } = 12;

    /// <summary>
    /// 时 / 分 / 秒 三组之间的间距（像素，0-160）
    /// </summary>
    public double ClockGroupGap { get; set; } = 35;

    /// <summary>
    /// 锁屏状态提示（呼吸灯/圆点）的起始颜色，两个颜色相同时为单色
    /// </summary>
    public string BreathingColor1 { get; set; } = "#2600FF";

    /// <summary>
    /// 锁屏状态提示（呼吸灯/圆点）的结束颜色
    /// </summary>
    public string BreathingColor2 { get; set; } = "#FF0000";

    /// <summary>
    /// 状态提示当前选中的预设方案 Id，空表示自定义
    /// </summary>
    public string BreathingPreset { get; set; } = "ind-analog";

    /// <summary>
    /// 状态提示（顶部光条）渐变是否流动
    /// </summary>
    public bool BreathingAnimated { get; set; } = true;

    /// <summary>
    /// 状态提示流动速度百分比
    /// </summary>
    public double BreathingSpeed { get; set; } = 100;

    /// <summary>
    /// 是否已经把默认外观迁移到「类似色 + 动态渐变」。
    /// 老配置里没有这个字段，读出来是 false，正好用来做一次性迁移。
    /// </summary>
    public bool AnalogDefaultApplied { get; set; }

    /// <summary>
    /// 是否已经把默认全屏效果改回「纯黑单色」（只保留顶部呼吸条为类似色 + 动态渐变）。
    /// </summary>
    public bool SolidMaskDefaultApplied { get; set; }

    /// <summary>
    /// 界面主色调（十六进制），用于按钮、开关、选中态等
    /// </summary>
    public string AccentColor { get; set; } = "#0078D4";

    /// <summary>
    /// 液态玻璃效果档位，默认极致
    /// </summary>
    public LiquidGlassMode LiquidGlass { get; set; } = LiquidGlassMode.Ultra;

    /// <summary>
    /// 导航栏样式，默认悬浮底栏
    /// </summary>
    public NavigationBarStyle NavigationBarStyle { get; set; } = NavigationBarStyle.Floating;

    /// <summary>
    /// 纯黑模式（深色主题下使用纯黑背景）
    /// </summary>
    public bool PureBlack { get; set; } = false;

    /// <summary>
    /// 是否已经把界面默认值迁移到「液态玻璃极致档 + 悬浮底栏」。
    /// 老配置里没有这个字段，读出来是 false，正好用来做一次性迁移。
    /// </summary>
    public bool UiDefaultsApplied { get; set; }

    /// <summary>
    /// 主窗口宽度（0 表示使用默认尺寸）
    /// </summary>
    public double WindowWidth { get; set; }

    /// <summary>
    /// 主窗口高度（0 表示使用默认尺寸）
    /// </summary>
    public double WindowHeight { get; set; }

    /// <summary>
    /// 是否已经把老配置迁移到「纯黑纯色背景」这套默认值。
    /// 老配置文件里没有这个字段，反序列化后是 false，正好用来做一次性迁移。
    /// </summary>
    public bool DefaultBackgroundApplied { get; set; }

    /// <summary>
    /// 是否已经把老配置的默认字体迁移到 Bebas Neue，作用同上
    /// </summary>
    public bool DefaultFontApplied { get; set; }

    /// <summary>
    /// 「恢复默认」的作用范围：只碰锁屏画面的外观。
    /// 密码、快捷键、自动锁定、开机启动这些个人设置一律不动。
    /// </summary>
    public static readonly string[] AppearancePropertyNames =
    [
        nameof(LockBlurEnabled), nameof(LockBlurMode), nameof(LockBlurStrength), nameof(LockBlurRefreshRate),
        nameof(LockBlurLiveScale),
        nameof(LockMaskEnabled), nameof(LockMaskOpacity), nameof(MaskFillMode), nameof(MaskColor1),
        nameof(MaskColor2), nameof(MaskAngle), nameof(MaskPreset), nameof(MaskAnimated), nameof(MaskSpeed),
        nameof(LockClockEnabled), nameof(ClockOpacity), nameof(ClockFontId), nameof(ClockOffsetY),
        nameof(ClockCardRadius), nameof(ClockCardShade), nameof(ClockCardBorder), nameof(ClockSeamLine),
        nameof(ClockFlipSpeed), nameof(AnimationFrameRate), nameof(ClockScale), nameof(ClockShowSeconds),
        nameof(ClockCardGap), nameof(ClockGroupGap),
        nameof(LockStatusDisplay), nameof(BreathingColor1), nameof(BreathingColor2),
        nameof(BreathingPreset), nameof(BreathingAnimated), nameof(BreathingSpeed),
        nameof(LockAnimation)
    ];

    /// <summary>
    /// 把锁屏画面的外观恢复成出厂默认。
    /// 迁移标记一律不碰，否则下次启动会再迁移一遍，把刚恢复的设置又覆盖掉。
    /// </summary>
    public void ResetAppearance()
    {
        var defaults = new AppSettings();
        var type = typeof(AppSettings);
        foreach (var name in AppearancePropertyNames)
        {
            var property = type.GetProperty(name);
            if (property is not { CanWrite: true })
            {
                continue;
            }
            property.SetValue(this, property.GetValue(defaults));
        }
    }

    /// <summary>
    /// 是否已经把「锁屏样式三选一」拆成模糊/遮罩/时钟三个独立开关。
    /// 老配置里没有这个字段，读出来是 false，正好用来做一次性迁移。
    /// </summary>
    public bool SplitLockLayersApplied { get; set; }

    /// <summary>
    /// 设置被当前页面以外的地方改动时触发（例如首次引导弹窗里设快捷键、选外观预设），
    /// 让各页面（锁定设置等）刷新自己绑定的字段。
    /// </summary>
    public event Action? Changed;

    public void NotifyChanged() => Changed?.Invoke();
}
