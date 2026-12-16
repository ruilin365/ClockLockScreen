namespace ComputerLock.Models;

/// <summary>
/// 一套锁屏外观的快照：模糊、遮罩、时钟、状态提示、锁定动画。
/// 和 AppSettings 里的外观字段同名同类型，靠反射整组复制，不逐个手写。
/// </summary>
public class LockAppearance
{
    public bool LockBlurEnabled { get; set; } = true;
    public LockBlurMode LockBlurMode { get; set; } = LockBlurMode.Frozen;
    public double LockBlurStrength { get; set; } = 8;
    public double LockBlurRefreshRate { get; set; } = 3;
    public double LockBlurLiveScale { get; set; } = 50;

    public bool LockMaskEnabled { get; set; } = true;
    public double LockMaskOpacity { get; set; } = 35;
    public ClockBackgroundMode MaskFillMode { get; set; } = ClockBackgroundMode.Solid;
    public string MaskColor1 { get; set; } = "#000000";
    public string MaskColor2 { get; set; } = "#000000";
    public double MaskAngle { get; set; } = 45;
    public string MaskPreset { get; set; } = "bg-black";
    public bool MaskAnimated { get; set; } = true;
    public double MaskSpeed { get; set; } = 175;

    public bool LockClockEnabled { get; set; } = true;
    public double ClockOpacity { get; set; } = 80;
    public string ClockFontId { get; set; } = ClockFonts.DefaultId;
    public double ClockOffsetY { get; set; }
    public double ClockCardRadius { get; set; } = 20;
    public double ClockCardShade { get; set; } = 90;
    public bool ClockCardBorder { get; set; } = true;
    public bool ClockSeamLine { get; set; } = true;
    public double ClockFlipSpeed { get; set; } = 100;
    public double AnimationFrameRate { get; set; } = 90;
    public double ClockScale { get; set; } = 130;
    public bool ClockShowSeconds { get; set; } = true;
    public double ClockCardGap { get; set; } = 12;
    public double ClockGroupGap { get; set; } = 35;

    public LockStatusDisplay LockStatusDisplay { get; set; } = LockStatusDisplay.BreathingTop;
    public string BreathingColor1 { get; set; } = "#2600FF";
    public string BreathingColor2 { get; set; } = "#FF0000";
    public string BreathingPreset { get; set; } = "ind-analog";
    public bool BreathingAnimated { get; set; } = true;
    public double BreathingSpeed { get; set; } = 100;

    public bool LockAnimation { get; set; } = true;
}

/// <summary>
/// 一套锁屏画面预设：名字 + 外观快照
/// </summary>
public class LockPreset
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public LockAppearance Appearance { get; set; } = new();
}

/// <summary>
/// 一组「锁屏快捷键 → 预设」绑定。
/// PresetId 为空表示跟随首选预设（也就是「跟随首选」）。
/// </summary>
public class LockHotkeyBinding
{
    public string HotkeyString { get; set; } = "";
    public string PresetId { get; set; } = "";
}

/// <summary>
/// 预设的 ID、名称与出厂定义
/// </summary>
public static class LockPresets
{
    /// <summary>「模糊时钟」：出厂默认外观（模糊 + 黑色半透明遮罩 + 翻页时钟）</summary>
    public const string BlurClockId = "builtin-blur-clock";

    /// <summary>「透明」：模糊/遮罩/时钟全关，只留顶部呼吸条</summary>
    public const string TransparentId = "builtin-transparent";

    /// <summary>
    /// 「编辑中」：只要在「显示与交互」里改了任意外观，就自动覆盖保存到这一套，
    /// 并把它设为首选，这样按「跟随首选」的快捷键或自动锁定时直接就是当前编辑的效果。
    /// </summary>
    public const string EditingId = "builtin-editing";

    /// <summary>
    /// 出厂预设。ID 固定，用户删掉后不会再自动复活（预设列表是用户数据）。
    /// </summary>
    public static List<LockPreset> CreateBuiltins()
    {
        // 注意：不能用 new AppSettings() 取默认值 —— AppSettings 的 LockPresets 初始化器会反过来调这里，无限递归
        var blurClock = new LockPreset
        {
            Id = BlurClockId,
            Name = "模糊时钟",
            Appearance = new LockAppearance()
        };

        var transparent = new LockPreset
        {
            Id = TransparentId,
            Name = "透明",
            Appearance = new LockAppearance()
        };
        transparent.Appearance.LockBlurEnabled = false;
        transparent.Appearance.LockMaskEnabled = false;
        transparent.Appearance.LockClockEnabled = false;
        transparent.Appearance.LockStatusDisplay = LockStatusDisplay.BreathingTop;

        var editing = new LockPreset
        {
            Id = EditingId,
            Name = "编辑中",
            Appearance = new LockAppearance()
        };

        return [blurClock, transparent, editing];
    }

    /// <summary>
    /// 把「模糊时钟」「透明」两个出厂预设的外观刷新成当前默认（类似色 + 动态渐变）。
    /// 用户自定义的预设不动。
    /// </summary>
    public static void RefreshBuiltinAppearances(Configuration.AppSettings settings)
    {
        settings.LockPresets ??= [];
        foreach (var builtin in CreateBuiltins())
        {
            // 「编辑中」由 SaveEditingPreset 按当前编辑的外观维护，不在这里刷新
            if (builtin.Id == EditingId)
            {
                continue;
            }
            var existing = settings.LockPresets.FirstOrDefault(x => x.Id == builtin.Id);
            if (existing != null)
            {
                existing.Appearance = builtin.Appearance;
            }
        }
    }

    /// <summary>
    /// 预设显示名：内置预设按当前语言显示，用户自定义的用保存时的名字
    /// </summary>
    public static string DisplayName(LockPreset preset, IStringLocalizer<Lang> lang)
    {
        return preset.Id switch
        {
            BlurClockId => lang["PresetBuiltinBlurClock"],
            TransparentId => lang["PresetBuiltinTransparent"],
            EditingId => lang["PresetBuiltinEditing"],
            _ => preset.Name
        };
    }
}
