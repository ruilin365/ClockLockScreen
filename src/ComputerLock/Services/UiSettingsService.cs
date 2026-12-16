namespace ComputerLock.Services;

/// <summary>
/// 界面外观设置变更通知：外观页改了主色调 / 液态玻璃 / 导航栏样式后，让主框架立刻重新渲染
/// </summary>
public class UiSettingsService
{
    public event Action? Changed;

    public void NotifyChanged()
    {
        Changed?.Invoke();
    }
}
