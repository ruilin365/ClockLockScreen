# 时钟锁屏 0.9.1

`ClockLockScreen_v0.9.1_win_x64.zip` —— 解压后直接运行 `ClockLockScreen.exe`。

- 需要 [.NET 8 Desktop Runtime](https://aka.ms/dotnet/8.0/windowsdesktop-runtime-win-x64.exe) 与 [WebView2 Runtime](https://developer.microsoft.com/microsoft-edge/webview2/)（Win11 通常已内置）
- `fonts/`、`wwwroot/`、`WebView2Loader.dll` 必须和 exe 放在同一目录
- 直接从 0.9.0 覆盖升级即可，老配置自动沿用；换版本后重新拨一次「开机启动」开关

---

## 0.9.1 相比 0.9.0 更新了什么

### 1. 锁屏设置新增实时预览看板

![锁屏预览看板](https://raw.githubusercontent.com/ruilin365/ClockLockScreen/v0.9.1/previews/16-settings-preview.png)

- 放在「锁定设置」最上方，打开就能看到当前预设 / 自定义外观的锁屏效果
- 实时跟随设置变化：屏幕模糊、全屏遮罩、翻页时钟（字体 / 大小 / 间距 / 圆角 / 牌面浓度 / 中缝线）、状态提示（顶部呼吸条等），改哪项看板立刻刷新
- 壁纸跟随深浅色主题切换（浅色 / 深色各一张），时钟比例、字号、圆角、呼吸条位置按真实锁屏的公式等比换算
- 纯网页实时渲染（不是静态截图）

### 2. UI 优化

- 悬浮底栏重新加入液态玻璃质感：底栏磨砂、滑块清透折射玻璃（滑块不加模糊，文字图标清晰）、开关轨道磨砂 + 玻璃拇指；边缘带轻微折射与色散彩边，整体保持通透
- 滑块叠在图标上层；按住拖动时整体放大并可超出底栏，松手回弹
- 底栏尺寸与留白微调：按钮宽 90、底栏内边距 5，左右留白与上下留白等宽
- 其余若干视觉细节调整

---

# Clock Lock Screen 0.9.1

`ClockLockScreen_v0.9.1_win_x64.zip` — unzip and run `ClockLockScreen.exe`.

- Requires [.NET 8 Desktop Runtime](https://aka.ms/dotnet/8.0/windowsdesktop-runtime-win-x64.exe) and [WebView2 Runtime](https://developer.microsoft.com/microsoft-edge/webview2/) (preinstalled on most Windows 11)
- Keep `fonts/`, `wwwroot/` and `WebView2Loader.dll` next to the executable
- Upgrade directly over 0.9.0; existing settings are kept

---

## What changed in 0.9.1 since 0.9.0

### 1. A live lock-screen preview board in Lock Settings

![Lock-screen preview board](https://raw.githubusercontent.com/ruilin365/ClockLockScreen/v0.9.1/previews/16-settings-preview.png)

- Sits at the top of "Lock Settings" so you see the effect of the current preset / custom look right away
- Updates live as you change settings: screen blur, full-screen mask, flip clock (font / size / gaps / corner radius / card fill / seam line), status indicator (top breathing bar, etc.)
- Wallpaper follows the light / dark theme (one image each); clock size, font size, card radius and breathing-bar position are scaled from the real lock-screen formulas
- Rendered live in the page (not a static screenshot)

### 2. UI polish

- Liquid-glass look is back on the floating dock: frosted dock, clear refractive glass thumb (no blur on the thumb, so labels stay crisp), frosted switch track with a glass knob; subtle edge refraction and chromatic fringe keep it transparent-looking
- The thumb sits above the icons; press and drag makes it grow and pop outside the dock, springing back on release
- Dock geometry tuned: item width 90, dock padding 5, side padding equal to top/bottom padding
- Several other visual detail tweaks

---

完整说明见 [README](https://github.com/ruilin365/ClockLockScreen#readme) ｜ Full documentation in the [README](https://github.com/ruilin365/ClockLockScreen#readme)
