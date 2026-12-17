using ComputerLock.Interfaces;
using ComputerLock.Models;
using ComputerLock.Services;
using Microsoft.AspNetCore.Components.Web;
using MudExtensions;

namespace ComputerLock.Components.Settings;

public partial class LockSettings : IDisposable
{
    [Inject]
    private AppSettings AppSettings { get; set; } = null!;

    [Inject]
    private AppSettingsProvider AppSettingsProvider { get; set; } = null!;

    [Inject]
    private IStringLocalizer<Lang> Lang { get; set; } = null!;

    [Inject]
    private ISnackbar Snackbar { get; set; } = null!;

    [Inject]
    private IDialogService DialogService { get; set; } = null!;


    [Inject]
    private IGlobalLockService GlobalLockService { get; set; } = null!;

    [Inject]
    private HotkeyHook HotkeyHook { get; set; } = null!;

    [Inject]
    private HotkeyTools HotkeyTools { get; set; } = null!;

    [Inject]
    private ILogger Logger { get; set; } = null!;

    [Inject]
    private PowerManager PowerManager { get; set; } = null!;

    [Inject]
    private LockPreviewService LockPreview { get; set; } = null!;

    private bool _isPreviewing;
    private DateTime _lastPreviewRefresh = DateTime.MinValue;
    private CancellationTokenSource? _persistCts;

    protected override void OnInitialized()
    {
        base.OnInitialized();
        _isPreviewing = LockPreview.IsRunning;
        LockPreview.Stopped += OnPreviewStopped;
        // 首次引导弹窗里改了快捷键 / 外观预设，也要立刻反映到本页
        AppSettings.Changed += OnAppSettingsChanged;
    }

    /// <summary>
    /// 当前页面以外的改动（首次引导等）→ 刷新界面
    /// </summary>
    private void OnAppSettingsChanged()
    {
        _ = InvokeAsync(StateHasChanged);
    }

    /// <summary>
    /// 预览被服务自己关掉时，把界面上的开关也拨回来
    /// </summary>
    private void OnPreviewStopped()
    {
        _ = InvokeAsync(() =>
        {
            _isPreviewing = false;
            StateHasChanged();
        });
    }

    private MudTextFieldExtended<string>? _textTipsMessageRef;
    private bool _lockTipsMessageEdit;
    public string LockTipsMessage
    {
        get => AppSettings.LockTipsMessage.IsEmpty()
            ? Lang["LockTipsValue"] // 显示默认文案
            : AppSettings.LockTipsMessage;
        set => AppSettings.LockTipsMessage = value;
    }
    private async Task EnableTipsMessageEditing()
    {
        _lockTipsMessageEdit = true;
        // 等待渲染后再聚焦，否则焦点可能丢失
        await Task.Delay(1);
        _textTipsMessageRef?.FocusAsync();
    }

    private void TipsMessageBlur(FocusEventArgs args)
    {
        TipsMessageFinishEditing();
    }
    private void TipsMessageKeyDown(KeyboardEventArgs args)
    {
        if (args.Key == "Enter")
        {
            TipsMessageFinishEditing();
        }
    }
    private void TipsMessageFinishEditing()
    {
        if (!_lockTipsMessageEdit)
        {
            return;
        }
        _lockTipsMessageEdit = false;
    }

    /// <param name="appearance">
    /// 是否改的是「显示与交互」里的外观。是的话先把当前外观覆盖保存到「编辑中」预设并设为首选，
    /// 这样改完立刻按快捷键试用/等自动锁定，看到的就是正在编辑的效果。
    /// </param>
    private void SaveSettings(bool appearance = false)
    {
        if (appearance)
        {
            AppSettings.SaveEditingPreset();
        }
        AppSettingsProvider.SaveSettings(AppSettings);
        // 预览开着的时候，改一项就立刻反映到画面上
        LockPreview.Refresh(AppSettings);
        _lastPreviewRefresh = DateTime.UtcNow;
        // 通知效果看板等独立组件刷新（它们不接收参数，不一定跟着本页重绘）
        AppSettings.NotifyChanged();
    }

    /// <summary>
    /// 拖动滑块时用：数值实时更新，但预览限流刷新、落盘防抖，
    /// 否则每一像素都重建一次渐变背景，画面反而卡。
    /// 滑块都长在「显示与交互」里，所以这里同样要同步「编辑中」预设。
    /// </summary>
    private void SaveSettingsLive()
    {
        AppSettings.SaveEditingPreset();
        AppSettings.NotifyChanged();
        var now = DateTime.UtcNow;
        if ((now - _lastPreviewRefresh).TotalMilliseconds >= 50)
        {
            _lastPreviewRefresh = now;
            LockPreview.Refresh(AppSettings);
        }

        _persistCts?.Cancel();
        _persistCts = new CancellationTokenSource();
        _ = PersistLaterAsync(_persistCts.Token);
    }

    private async Task PersistLaterAsync(CancellationToken token)
    {
        try
        {
            await Task.Delay(300, token);
        }
        catch (OperationCanceledException)
        {
            return;
        }

        if (token.IsCancellationRequested)
        {
            return;
        }

        await InvokeAsync(() => AppSettingsProvider.SaveSettings(AppSettings));
    }

    private void TogglePreview(bool isOn)
    {
        _isPreviewing = isOn;
        if (isOn)
        {
            LockPreview.Start(AppSettings, Logger);
        }
        else
        {
            LockPreview.Stop();
        }
    }

    public void Dispose()
    {
        LockPreview.Stopped -= OnPreviewStopped;
        AppSettings.Changed -= OnAppSettingsChanged;

        // 还在防抖窗口里就离开页面的话，补一次落盘，别把最后一次拖动丢了
        if (_persistCts is { IsCancellationRequested: false })
        {
            _persistCts.Cancel();
            AppSettingsProvider.SaveSettings(AppSettings);
        }

        // 离开设置页就把预览关掉，避免留一层看不见的全屏窗口
        if (_isPreviewing)
        {
            _isPreviewing = false;
            LockPreview.Stop();
        }
    }

    /// <summary>
    /// 把锁屏画面外观恢复成默认（不动密码、快捷键、自动锁定）
    /// </summary>
    private void ResetAppearanceToDefault()
    {
        AppSettings.ResetAppearance();
        SaveSettings(true);
        StateHasChanged();
        Snackbar.Add(Lang["ResetAppearanceDone"], Severity.Success);
    }

    /// <summary>
    /// 模糊方式：定格（截一张）或实时（跟着屏幕刷新）
    /// </summary>
    private void BlurModeChanged(LockBlurMode mode)
    {
        AppSettings.LockBlurMode = mode;
        SaveSettings(true);
    }

    /// <summary>
    /// 是否已经导入过自定义字体
    /// </summary>
    private bool HasCustomFont =>
        !string.IsNullOrWhiteSpace(AppSettings.ClockCustomFontPath)
        && System.IO.File.Exists(AppSettings.ClockCustomFontPath);

    private string CustomFontCaption =>
        string.IsNullOrWhiteSpace(AppSettings.ClockCustomFontName)
            ? System.IO.Path.GetFileNameWithoutExtension(AppSettings.ClockCustomFontPath)
            : AppSettings.ClockCustomFontName;

    /// <summary>
    /// 让 WinForms 对话框认 WPF 窗口做宿主
    /// </summary>
    private sealed class WindowHandle(IntPtr handle) : System.Windows.Forms.IWin32Window
    {
        public IntPtr Handle { get; } = handle;
    }

    private void ClockFontChanged(string fontId)
    {
        AppSettings.ClockFontId = fontId;
        SaveSettings(true);
    }

    /// <summary>
    /// 选一个本地 ttf/otf，复制到程序目录后立即启用
    /// </summary>
    private void ImportFont()
    {
        using var dialog = new System.Windows.Forms.OpenFileDialog
        {
            Title = Lang["ClockFontImport"],
            Filter = "字体文件 (*.ttf;*.otf)|*.ttf;*.otf|所有文件 (*.*)|*.*",
            CheckFileExists = true,
            Multiselect = false
        };

        // 设置窗口可能是 Topmost，给对话框指定宿主，避免它跑到窗口后面
        var owner = System.Windows.Application.Current?.MainWindow;
        var handle = owner == null ? IntPtr.Zero : new System.Windows.Interop.WindowInteropHelper(owner).Handle;
        var result = handle == IntPtr.Zero
            ? dialog.ShowDialog()
            : dialog.ShowDialog(new WindowHandle(handle));

        if (result != System.Windows.Forms.DialogResult.OK)
        {
            return;
        }

        try
        {
            var family = ClockFonts.ReadFamilyName(dialog.FileName);
            if (string.IsNullOrWhiteSpace(family))
            {
                Snackbar.Add(Lang["ClockFontImportFailed"], Severity.Error);
                return;
            }

            var saved = ClockFonts.Import(dialog.FileName);
            AppSettings.ClockCustomFontPath = saved;
            AppSettings.ClockCustomFontName = family;
            AppSettings.ClockFontId = ClockFonts.CustomId;
            SaveSettings(true);
            Snackbar.Add($"{Lang["ClockFontImportOk"]}：{family}", Severity.Success);
        }
        catch (Exception ex)
        {
            Logger.Error("导入字体失败", ex);
            Snackbar.Add(Lang["ClockFontImportFailed"], Severity.Error);
        }
    }

    private void MaskFillModeChanged(ClockBackgroundMode mode)
    {
        AppSettings.MaskFillMode = mode;
        // 刚切到渐变时，如果还没选过预设，给一套默认配色
        if (mode == ClockBackgroundMode.Gradient
            && string.IsNullOrEmpty(AppSettings.MaskPreset)
            && string.IsNullOrWhiteSpace(AppSettings.MaskColor1))
        {
            ApplyMaskPreset(ColorPresets.Find(ColorPresets.Background, "bg-aurora") ?? ColorPresets.Background[0]);
            return;
        }
        SaveSettings(true);
    }

    #region 遮罩配色

    private void ApplyMaskPreset(ColorPreset preset)
    {
        AppSettings.MaskPreset = preset.Id;
        // 同时把首尾色写进自定义槽，切到自定义时有个合理的起点
        AppSettings.MaskColor1 = preset.Stops[0].Hex;
        AppSettings.MaskColor2 = preset.Stops[^1].Hex;
        SaveSettings(true);
    }

    private void MaskColor1Changed(ChangeEventArgs args)
    {
        if (args.Value?.ToString() is not { Length: > 0 } value)
        {
            return;
        }
        AppSettings.MaskColor1 = NormalizeColor(value);
        AppSettings.MaskPreset = "";   // 手改过颜色就不再算预设
        SaveSettings(true);
    }

    private void MaskColor2Changed(ChangeEventArgs args)
    {
        if (args.Value?.ToString() is not { Length: > 0 } value)
        {
            return;
        }
        AppSettings.MaskColor2 = NormalizeColor(value);
        AppSettings.MaskPreset = "";
        SaveSettings(true);
    }

    private void SwapMaskColors()
    {
        (AppSettings.MaskColor1, AppSettings.MaskColor2) =
            (AppSettings.MaskColor2, AppSettings.MaskColor1);
        AppSettings.MaskPreset = "";
        SaveSettings(true);
    }

    #endregion

    #region 状态提示配色

    private void ApplyBreathingPreset(ColorPreset preset)
    {
        AppSettings.BreathingPreset = preset.Id;
        AppSettings.BreathingColor1 = preset.Stops[0].Hex;
        AppSettings.BreathingColor2 = preset.Stops[^1].Hex;
        SaveSettings(true);
    }

    private void BreathingColor1Changed(ChangeEventArgs args)
    {
        if (args.Value?.ToString() is not { Length: > 0 } value)
        {
            return;
        }
        AppSettings.BreathingColor1 = NormalizeColor(value);
        AppSettings.BreathingPreset = "";
        SaveSettings(true);
    }

    private void BreathingColor2Changed(ChangeEventArgs args)
    {
        if (args.Value?.ToString() is not { Length: > 0 } value)
        {
            return;
        }
        AppSettings.BreathingColor2 = NormalizeColor(value);
        AppSettings.BreathingPreset = "";
        SaveSettings(true);
    }

    private void SwapBreathingColors()
    {
        (AppSettings.BreathingColor1, AppSettings.BreathingColor2) =
            (AppSettings.BreathingColor2, AppSettings.BreathingColor1);
        AppSettings.BreathingPreset = "";
        SaveSettings(true);
    }

    #endregion

    private static string NormalizeColor(string input)
    {
        var color = input.Trim();
        return color.StartsWith('#') ? color : $"#{color}";
    }

    private void LockStatusDisplayChanged(LockStatusDisplay lockStatusDisplay)
    {
        AppSettings.LockStatusDisplay = lockStatusDisplay;
        SaveSettings(true);
    }

    private void AutoLockChanged(int autoLockMinute)
    {
        AppSettings.AutoLockSecond = autoLockMinute * 60;
        SaveSettings();
        GlobalLockService.UpdateAutoLockSettings();
    }
    #region 锁屏快捷键组

    private void AddBinding()
    {
        if (AppSettings.LockHotkeys.Count >= LockHotkeys.MaxGroups)
        {
            return;
        }

        AppSettings.LockHotkeys.Add(new LockHotkeyBinding());
        SaveSettings();
        StateHasChanged();
    }

    private async Task RemoveBindingAsync(int index)
    {
        if (index < 0 || index >= AppSettings.LockHotkeys.Count)
        {
            return;
        }

        var binding = AppSettings.LockHotkeys[index];
        var display = binding.HotkeyString.IsNotEmpty()
            ? HotkeyTools.StringKeyToDisplay(binding.HotkeyString)
            : Lang["LockHotkeyNotSet"];
        var options = new DialogOptions { NoHeader = true, CloseOnEscapeKey = false, BackdropClick = false, BackgroundClass = "dialog-backdrop-filter" };
        bool? result = await DialogService.ShowMessageBox(
            "",
            string.Format(Lang["LockHotkeyRemoveConfirm"], display),
            options: options,
            yesText: Lang["Delete"],
            cancelText: Lang["Cancel"]);
        if (result != true)
        {
            return;
        }

        AppSettings.LockHotkeys.RemoveAt(index);
        SaveSettings();
        // 组索引变了，id 跟着变，必须整体重注册
        RegisterLockHotkeys();
        StateHasChanged();
    }

    private Task SetBindingHotkey(int index, string hotkey)
    {
        if (index < 0 || index >= AppSettings.LockHotkeys.Count)
        {
            return Task.CompletedTask;
        }

        // 检查快捷键是否与解锁快捷键相同
        if (hotkey.IsNotEmpty() && hotkey == AppSettings.UnlockHotkeyString)
        {
            Snackbar.Add(Lang["HotkeyDuplicateError"], Severity.Error);
            return Task.CompletedTask;
        }

        // 同一把快捷键不能绑两组
        if (hotkey.IsNotEmpty()
            && AppSettings.LockHotkeys.Where((_, i) => i != index).Any(b => b.HotkeyString == hotkey))
        {
            Snackbar.Add(Lang["HotkeyDuplicateInGroup"], Severity.Error);
            return Task.CompletedTask;
        }

        AppSettings.LockHotkeys[index].HotkeyString = hotkey;
        SaveSettings();
        RegisterLockHotkeys();
        StateHasChanged();
        return Task.CompletedTask;
    }

    private void ClearBindingHotkey(int index)
    {
        if (index < 0 || index >= AppSettings.LockHotkeys.Count)
        {
            return;
        }

        AppSettings.LockHotkeys[index].HotkeyString = "";
        SaveSettings();
        RegisterLockHotkeys();
        StateHasChanged();
    }

    private void ChangeBindingPreset(int index, string presetId)
    {
        if (index < 0 || index >= AppSettings.LockHotkeys.Count)
        {
            return;
        }

        // 热键没变，只是换预设，不需要重新注册
        AppSettings.LockHotkeys[index].PresetId = presetId ?? "";
        SaveSettings();
    }

    public void RegisterLockHotkeys()
    {
        var failures = LockHotkeys.RegisterAll(HotkeyHook, AppSettings, Logger);
        foreach (var failure in failures)
        {
            Snackbar.Add($"{Lang["ExRegistFailed"]}{failure.Error.Message}", Severity.Error);
        }
    }

    #endregion

    #region 预设

    private async Task SaveCurrentAsPreset()
    {
        var defaultName = NextCustomPresetName();
        var options = new DialogOptions
        {
            MaxWidth = MaxWidth.ExtraSmall,
            FullWidth = true
        };
        var parameters = new DialogParameters
        {
            { "DefaultName", defaultName }
        };

        var dialog = await DialogService.ShowAsync<PresetNameDialog>("", parameters, options);
        var result = await dialog.Result;
        if (result == null || result.Canceled)
        {
            return;
        }

        var name = (result.Data?.ToString() ?? "").Trim();
        if (name.IsEmpty())
        {
            name = defaultName;
        }

        var existing = AppSettings.LockPresets.FirstOrDefault(x => x.Name == name);
        if (existing != null)
        {
            existing.Appearance = AppSettings.CaptureAppearance();
            Snackbar.Add(Lang["PresetOverwritten"], Severity.Success);
        }
        else
        {
            AppSettings.LockPresets.Add(new LockPreset
            {
                Id = Guid.NewGuid().ToString("N"),
                Name = name,
                Appearance = AppSettings.CaptureAppearance()
            });
            Snackbar.Add(Lang["PresetSaved"], Severity.Success);
        }

        SaveSettings();
        StateHasChanged();
    }

    /// <summary>
    /// 默认名字：自定义1、自定义2……取第一个没被占用的编号
    /// </summary>
    private string NextCustomPresetName()
    {
        var prefix = Lang["PresetCustomPrefix"];
        var n = 1;
        while (AppSettings.LockPresets.Any(p => p.Name == $"{prefix}{n}"))
        {
            n++;
        }
        return $"{prefix}{n}";
    }

    /// <summary>
    /// 屏蔽任务管理器会改注册表策略，可能被安全软件拦截：开启前先二次确认
    /// </summary>
    private async Task DisableTaskManagerChanged(bool value)
    {
        if (!value)
        {
            AppSettings.LockDisableTaskManager = false;
            SaveSettings();
            return;
        }

        var options = new DialogOptions { NoHeader = true, CloseOnEscapeKey = true, BackgroundClass = "dialog-backdrop-filter" };
        bool? confirmed = await DialogService.ShowMessageBox(
            Lang["DisableTaskManagerConfirmTitle"],
            Lang["DisableTaskManagerConfirmBody"],
            options: options,
            yesText: Lang["Save"],
            cancelText: Lang["Cancel"]);
        if (confirmed != true)
        {
            StateHasChanged();
            return;
        }

        AppSettings.LockDisableTaskManager = true;
        SaveSettings();
    }

    private void SetPreferredPreset(string presetId)
    {
        AppSettings.PreferredPresetId = presetId;
        SaveSettings();
        Snackbar.Add(Lang["PresetPreferredDone"], Severity.Success);
        StateHasChanged();
    }

    private void DeletePreset(string presetId)
    {
        // 「编辑中」是自动维护的，不参与删除
        if (presetId == LockPresets.EditingId)
        {
            return;
        }
        var preset = AppSettings.LockPresets.FirstOrDefault(x => x.Id == presetId);
        if (preset == null)
        {
            return;
        }

        AppSettings.LockPresets.Remove(preset);

        // 首选和快捷键如果引用的是它，退回「跟随首选/当前外观」
        if (AppSettings.PreferredPresetId == presetId)
        {
            AppSettings.PreferredPresetId = "";
        }
        foreach (var binding in AppSettings.LockHotkeys.Where(b => b.PresetId == presetId))
        {
            binding.PresetId = "";
        }

        SaveSettings();
        Snackbar.Add(Lang["PresetDeleted"], Severity.Success);
        StateHasChanged();
    }

    #endregion

    private void AutoPowerChanged(int autoPowerMinute)
    {
        AppSettings.AutoPowerSecond = autoPowerMinute * 60;
        SaveSettings();
    }

    private void PowerActionTypeChanged(PowerActionType powerActionType)
    {
        if (powerActionType == PowerActionType.Hibernate && !PowerManager.IsHibernateSupported())
        {
            Snackbar.Add("系统可能未启用休眠功能，该功能可能无效。", Severity.Error);
            return;
        }
        AppSettings.AutoPowerActionType = powerActionType;
        SaveSettings();
    }
}