namespace ComputerLock.Interfaces;

/// <summary>
/// 锁定器接口，全局锁定：包括鼠标、键盘、任务管理器、系统快捷键等
/// </summary>
public interface IGlobalLockService : IDisposable
{
    bool IsLocked { get; }

    /// <summary>
    /// 锁定屏幕。presetId 为空时用「首选预设」，再无则用当前外观
    /// </summary>
    void Lock(string? presetId = null);

    void Unlock();

    /// <summary>
    /// 更新自动锁定设置
    /// </summary>    
    void UpdateAutoLockSettings();
}