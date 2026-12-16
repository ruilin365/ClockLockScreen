namespace ComputerLock.Components;
public partial class HotkeyInput
{
    private string _lockHotkeyDisplay =>
        Hotkey.IsEmpty() && EmptyText.IsNotEmpty()
            ? EmptyText
            : (HotkeyTools.StringKeyToDisplay(Hotkey) ?? "");

    [Parameter]
    public string Title { get; set; } = null!;

    [Parameter]
    public bool Disabled { get; set; } = false;

    /// <summary>
    /// 标题和按钮排在同一行（列表里用）
    /// </summary>
    [Parameter]
    public bool Inline { get; set; } = false;

    /// <summary>
    /// 是否显示按钮旁边的「删除」文字按钮；列表里由外层统一提供删除整行的按钮
    /// </summary>
    [Parameter]
    public bool ShowClear { get; set; } = true;

    /// <summary>
    /// 还没设置快捷键时按钮上显示的文字
    /// </summary>
    [Parameter]
    public string EmptyText { get; set; } = "";

    [Parameter]
    public string Hotkey { get; set; } = null!;

    [Parameter]
    public EventCallback<string> OnHotkeySet { get; set; }

    [Parameter]
    public EventCallback OnHotkeyClear { get; set; }


    [Inject]
    private IStringLocalizer<Lang> Lang { get; set; } = null!;

    [Inject]
    private IDialogService Dialog { get; set; } = null!;

    [Inject]
    private HotkeyTools HotkeyTools { get; set; } = null!;


    private async Task SetShortcutKey()
    {
        var options = new DialogOptions { NoHeader = true, CloseOnEscapeKey = false, BackdropClick = false, BackgroundClass = "dialog-backdrop-filter" };
        var dialog = await Dialog.ShowAsync<HotkeySetting>("", options);
        var result = await dialog.Result;
        if (result!.Canceled)
        {
            return;
        }

        await OnHotkeySet.InvokeAsync(result.Data!.ToString());
    }

    private async Task ClearShortcutKey()
    {
        await OnHotkeyClear.InvokeAsync();
    }
}
