namespace ComputerLock.Models;

/// <summary>
/// 多组锁屏快捷键的 id 约定与注册辅助。
/// HotkeyHook 注册时用的 id 就是 WM_HOTKEY 的 wParam：锁屏组用 100 + 组索引，
/// 解锁快捷键仍是 HotkeyType.Unlock(91)，互不冲突。
/// </summary>
public static class LockHotkeys
{
    public const int IdBase = 100;

    /// <summary>最多允许的快捷键组数（也是 id 预留的上限）</summary>
    public const int MaxGroups = 20;

    public static int IdForIndex(int index) => IdBase + index;

    public static bool IsLockId(int id) => id >= IdBase && id < IdBase + MaxGroups;

    public static int IndexOf(int id) => id - IdBase;

    /// <summary>
    /// 注销全部锁屏组热键。解锁键(91)不动 —— 它归 GlobalLockService 管
    /// </summary>
    public static void UnregisterAll(HotkeyHook hook)
    {
        for (var i = 0; i < MaxGroups; i++)
        {
            hook.Unregister(IdBase + i);
        }
    }

    /// <summary>
    /// 按当前绑定重新注册全部锁屏热键，返回注册失败的项。
    /// 即使某个组没设快捷键，它的索引也要占位 —— id 是跟着组索引走的，不能挤位。
    /// </summary>
    public static List<(int Index, string Hotkey, Exception Error)> RegisterAll(
        HotkeyHook hook, AppSettings settings, ILogger? logger = null)
    {
        UnregisterAll(hook);

        var failures = new List<(int, string, Exception)>();
        var count = Math.Min(settings.LockHotkeys.Count, MaxGroups);

        for (var i = 0; i < count; i++)
        {
            var binding = settings.LockHotkeys[i];
            if (binding.HotkeyString.IsEmpty())
            {
                continue;
            }

            var hotkey = settings.HotkeyFromString(binding.HotkeyString);
            if (hotkey == null)
            {
                continue;
            }

            try
            {
                hook.Register(IdForIndex(i), hotkey);
            }
            catch (Exception ex)
            {
                logger?.Error($"注册锁屏热键失败（第 {i + 1} 组）", ex);
                failures.Add((i, binding.HotkeyString, ex));
            }
        }

        return failures;
    }
}
