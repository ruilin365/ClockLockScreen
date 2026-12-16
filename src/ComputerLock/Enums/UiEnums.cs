namespace ComputerLock.Enums;

/// <summary>
/// 界面液态玻璃效果档位
/// </summary>
public enum LiquidGlassMode
{
    /// <summary>关闭：不使用半透明玻璃效果</summary>
    None = 0,
    /// <summary>标准：适度磨砂玻璃</summary>
    Standard = 1,
    /// <summary>极致：更通透的磨砂玻璃 + 边缘高光与流动光泽</summary>
    Ultra = 2
}

/// <summary>
/// 导航栏样式
/// </summary>
public enum NavigationBarStyle
{
    /// <summary>悬浮底栏（窗口底部居中的胶囊导航）</summary>
    Floating = 0,
    /// <summary>侧边栏（固定在左侧）</summary>
    Sidebar = 1
}
