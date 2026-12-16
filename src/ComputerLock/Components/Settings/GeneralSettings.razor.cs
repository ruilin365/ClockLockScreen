using System.Diagnostics;
using Microsoft.AspNetCore.Components.Web;
using System.IO;
using Application = System.Windows.Application;
namespace ComputerLock.Components.Settings;

public partial class GeneralSettings
{
    private bool _isAutostart;
    private readonly string _logPath = Path.Combine(Environment.CurrentDirectory, "log");
    private bool _logLoadingOk;
    private double _logFilesSize;

    [Inject]
    private AppSettings AppSettings { get; set; } = null!;
    [Inject]
    private AppSettingsProvider AppSettingsProvider { get; set; } = null!;
    [Inject]
    private IStringLocalizer<Lang> Lang { get; set; } = null!;
    [Inject]
    private AutostartHook AutostartHook { get; set; } = null!;
    [Inject]
    private ISnackbar Snackbar { get; set; } = null!;
    [Inject]
    private IDialogService DialogService { get; set; } = null!;
    [Inject]
    private ThemeSwitchService ThemeSwitchService { get; set; } = null!;

    [Inject]
    private UiSettingsService UiSettingsService { get; set; } = null!;

    private static readonly string[] AccentColors =
    [
        "#0078D4", "#4F46E5", "#8B5CF6", "#EC4899",
        "#EF4444", "#F97316", "#22C55E", "#06B6D4"
    ];

    protected override async Task OnInitializedAsync()
    {
        await base.OnInitializedAsync();
        _isAutostart = AutostartHook.IsAutostart();
        await CalcLogSizeAsync();
    }

    private void AutostartChange(bool isChecked)
    {
        if (isChecked)
        {
            AutostartHook.EnabledAutostart();
        }
        else
        {
            AutostartHook.DisabledAutostart();
        }
        _isAutostart = AutostartHook.IsAutostart();
    }

    private void SoftwareRenderingChange(bool isChecked)
    {
        AppSettings.IsEnableSoftwareRendering = isChecked;
        SaveSettings();
        RestartTips();
    }

    private void SaveSettings()
    {
        AppSettingsProvider.SaveSettings(AppSettings);
    }

    private CloseWindowAction CloseWindowActionValue => AppSettings.IsHideWindowWhenClose ? CloseWindowAction.MinimizeToTray : CloseWindowAction.Exit;

    private void CloseWindowActionChanged(CloseWindowAction action)
    {
        AppSettings.IsHideWindowWhenClose = action == CloseWindowAction.MinimizeToTray;
        SaveSettings();
    }

    private void ThemeChanged(ThemeEnum theme)
    {
        AppSettings.AppTheme = theme;
        SaveSettings();
        UiSettingsService.NotifyChanged();
        ThemeSwitchService.SetDarkMode(theme);
    }

    /// <summary>
    /// 改了主色调 / 液态玻璃 / 导航样式：保存后通知主框架立刻重新渲染
    /// </summary>
    private void SaveAndNotify()
    {
        SaveSettings();
        UiSettingsService.NotifyChanged();
    }

    private void AccentChanged(string hex)
    {
        AppSettings.AccentColor = hex;
        SaveAndNotify();
    }

    private void AccentCustomChanged(ChangeEventArgs args)
    {
        if (args.Value?.ToString() is not { Length: > 0 } value)
        {
            return;
        }
        AppSettings.AccentColor = value.StartsWith('#') ? value : $"#{value}";
        SaveAndNotify();
    }

    private void NavStyleChanged(NavigationBarStyle style)
    {
        AppSettings.NavigationBarStyle = style;
        SaveAndNotify();
    }

    private Task LangValueChanged(string lang)
    {
        LangEnum langEnum = (LangEnum)Enum.Parse(typeof(LangEnum), lang);
        AppSettings.Lang = langEnum;
        SaveSettings();
        RestartTips();
        return Task.CompletedTask;
    }

    private void RestartTips()
    {
        Snackbar.Configuration.NewestOnTop = true;
        Snackbar.Configuration.VisibleStateDuration = int.MaxValue;
        Snackbar.Configuration.ShowCloseIcon = true;
        Snackbar.Configuration.SnackbarVariant = Variant.Text;
        Snackbar.Add("重启后生效 Take effect after restart", Severity.Normal, config =>
        {
            config.Action = "重启 Restart";
            config.HideIcon = true;
            config.ActionColor = MudBlazor.Color.Warning;
            config.ActionVariant = Variant.Outlined;
            config.OnClick = _ =>
            {
                Restart();
                return Task.CompletedTask;
            };
        });
    }

    private void Restart()
    {
        if (Application.Current.MainWindow == null)
        {
            return;
        }

        // 经 cmd 延迟约 2 秒再起新实例：先让本进程正常退出（释放单实例互斥锁、注销热键、清理托盘），
        // 否则新进程会撞上旧进程还占着的互斥锁，弹「程序已经运行」后直接退出。
        var exe = Environment.ProcessPath;
        if (!string.IsNullOrEmpty(exe))
        {
            try
            {
                Process.Start(new ProcessStartInfo("cmd.exe")
                {
                    Arguments = $"/c ping -n 3 127.0.0.1 >nul & start \"\" \"{exe}\"",
                    CreateNoWindow = true,
                    UseShellExecute = false,
                    WindowStyle = ProcessWindowStyle.Hidden,
                    WorkingDirectory = Path.GetDirectoryName(exe) ?? "",
                });
            }
            catch
            {
                // 拉不起新进程就算了，至少当前进程正常退出
            }
        }

        Application.Current.Shutdown();
    }

    private void OpenLogPath()
    {
        Process.Start("explorer.exe", _logPath);
    }

    private async Task ClearLogAsync()
    {
        var options = new DialogOptions { NoHeader = true, CloseOnEscapeKey = false, BackdropClick = false, BackgroundClass = "dialog-backdrop-filter" };
        bool? result = await DialogService.ShowMessageBox(
            "",
            Lang["RemoveLogsConfirm"],
            options: options,
            yesText: Lang["Delete"],
            cancelText: Lang["Cancel"]);
        if (result != true)
        {
            return;
        }

        try
        {
            if (!Directory.Exists(_logPath))
            {
                return;
            }
            var files = Directory.GetFiles(_logPath);
            foreach (var file in files)
            {
                File.Delete(file);
            }

            Snackbar.Add(Lang["RemoveLogsOk"], Severity.Success);
            await CalcLogSizeAsync();
        }
        catch (Exception ex)
        {
            Snackbar.Add($"日志文件删除失败：{ex.Message}", Severity.Error);
        }
    }

    private async Task CalcLogSizeAsync()
    {
        try
        {
            _logFilesSize = 0;
            _logLoadingOk = false;
            await InvokeAsync(StateHasChanged);

            if (!Directory.Exists(_logPath))
            {
                return;
            }
            var files = Directory.GetFiles(_logPath);
            foreach (var file in files)
            {
                var fi = new FileInfo(file);
                _logFilesSize += fi.Length;
            }
        }
        catch (Exception ex)
        {
            Snackbar.Add($"日志文件计算失败：{ex.Message}", Severity.Error);
        }
        finally
        {
            _logLoadingOk = true;
            await InvokeAsync(StateHasChanged);
        }
    }

    private async Task ResetSettingsAsync()
    {
        var options = new DialogOptions { NoHeader = true, CloseOnEscapeKey = false, BackdropClick = false, BackgroundClass = "dialog-backdrop-filter" };
        bool? result = await DialogService.ShowMessageBox(
            "",
            Lang["ResetSettingsMessage"],
            options: options,
            yesText: Lang["Save"],
            cancelText: Lang["Cancel"]);
        if (result != true)
        {
            return;
        }

        // 内存里的这项如果是 true，关闭主窗口会被 Window_Closing 拦成「最小化到托盘」，
        // 重启时旧进程可能退不掉（还占着单实例互斥锁，新进程会弹“程序已经运行”）。
        // 重置本来就该回到默认 false，这里同时改内存值，不落盘。
        AppSettings.IsHideWindowWhenClose = false;

        AppSettingsProvider.RemoveSettings();

        // 开机自启存在「计划任务」里，不在配置文件里，重置设置时要一并关掉，
        // 否则重置完下一次开机又自己起来了
        AutostartHook.DisabledAutostart();

        Restart();
    }
}