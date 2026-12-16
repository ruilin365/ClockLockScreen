# 时钟锁屏 0.9.0

离开电脑一会儿，AI Agent 还在跑、下载还没完、脚本还没结束 —— 既不能让电脑休眠，又不想让别人动你的屏幕。

## 下载

`ClockLockScreen_v0.9.0_win_x64.zip` —— 解压后直接运行 `ClockLockScreen.exe`。

- 需要 [.NET 8 Desktop Runtime](https://aka.ms/dotnet/8.0/windowsdesktop-runtime-win-x64.exe)
- 需要 [WebView2 Runtime](https://developer.microsoft.com/microsoft-edge/webview2/)（Win11 通常已内置）
- 首次运行请求管理员权限（锁屏与全局快捷键需要）
- `fonts/`、`wwwroot/`、`WebView2Loader.dll` 必须和 exe 放在同一目录
- 换版本时重新拨一次「开机启动」开关，计划任务才会指向新路径

> 从任意 0.8.x（含 0.8.6）直接升级即可，老配置自动迁移。
> 0.9.0 起不再包含实验性的液态玻璃效果，界面统一为干净的实色卡片风格，避免底栏闪烁与重影。

---

## 0.9.0 相比 0.8.6 更新了什么

### 1. 界面完全重做

- 全新的界面风格：圆角卡片、胶囊分段控件、Windows 11 风格开关与滑块；无边框自绘标题栏（可拖动、双击最大化）
- 导航栏两种样式：悬浮底栏（默认）与侧边栏，随时切换
- 主题：跟随系统 / 浅色 / 深色；8 个预设主色 + 自定义主色；深色下可开启「纯黑模式」
- 新 Logo：线条化的「时钟 + 锁」—— 圆形表盘就是锁体，时间指针就是锁芯；托盘图标为白色线条，标题栏与关于页 Logo 跟随主题切换，关于页去掉灰色圆形底
- 底栏、弹窗、开关等统一为实色卡片，不再使用液态玻璃折射（此前实验版的玻璃效果伴随闪烁、重影，已整体移除）

### 2. 锁屏画面预设：可保存多套

- 预设列表：把当前锁屏外观保存成预设、设为首选、删除；出厂自带「模糊时钟」「透明」，以及跟着当前设置走的「编辑中」
- 每个锁屏快捷键都能绑定自己的预设（用该组快捷键锁定时套用它）；不绑定则「跟随首选」
- 在「显示与交互」里改任何外观项，会自动写进「编辑中」预设并设为首选

### 3. 首次引导升级

- 没有锁屏快捷键时窗口不再缩进托盘，而是弹出「先设一个锁屏快捷键」引导；关掉后顶部留提示条，可随时补设
- 引导里可以直接选一个预设，或选「自定义」用原来的模糊 / 遮罩 / 时钟开关；选完立刻生效
- 引导里改的开关会同步写入「编辑中」预设并设为首选
- 「屏蔽任务管理器」默认改为**关闭**；开启前弹出二次确认，提示会修改 Windows 注册表策略、部分杀毒软件可能拦截或报警

### 4. 修复

- **「重置程序设置」真正生效**：此前删除配置后，退出时保存窗口尺寸又把旧设置写回 `config.json`，等于没重置；现在重置会回到干净的默认状态（重新走首次引导），并等旧进程退出后再启动新实例，避免单实例冲突
- 首次引导里设完快捷键，「锁定设置 → 锁屏快捷键」立即显示，不用再点一次「添加一组快捷键」
- 修复首次引导里改的画面开关没有写入「编辑中」预设、导致锁定仍用旧外观
- 修复「跟随系统」主题启动闪退
- 崩溃日志：未捕获异常会写到配置目录的 `crash.log`

### 5. 0.8.7 – 0.8.11 的新增（0.9.0 全部包含）

- **屏幕模糊**：定格（默认，锁屏瞬间截一张后固定）与实时（1–10 fps，分辨率 10%–100% 可调，默认 50%），强度 0–100% 可调
- **锁屏从「三选一」改为三层独立开关**：模糊 / 遮罩 / 翻页时钟任意组合，全关即完全透明
- **遮罩任意颜色**：纯色 / 网格渐变、8 套预设配色、自定义两个颜色、一键互换、渐变角度与流动速度、不透明度
- **恢复默认外观**：一键重置模糊、遮罩、时钟、状态提示；不动密码、快捷键、自动锁定、开机启动、语言、主题、自定义字体
- **「重置程序设置」一并关闭开机启动**（自启在计划任务里，不在配置文件中）
- 预览模式会现场补截底图并把设置窗口排除出取景，看到的画面和真实锁屏一致
- 默认值调整：模糊强度 8、黑色遮罩 35%、帧率 90fps、时钟缩放 130%、显示秒、牌面圆角 20、牌面浓度 90

## 其余功能（0.8.6 已有）

- **翻页动画**：上半翻落、下半翻起，靠裁剪保证不叠影；数字间距与时分秒间距分开调
- **7 款开源字体**：Bebas Neue（默认）/ Barlow Condensed / Oswald / Archivo Narrow / Anton / Orbitron / Share Tech Mono，均为 SIL OFL 授权；也支持导入自己的 `.ttf` / `.otf`
- **全部可调**：时钟不透明度、大小、垂直位置、数字间距、组间距、翻页速度、帧率（10–240fps）、圆角、牌面浓度、边框、中缝线 —— 都是滑块，支持两位小数直接输入
- **配色**：8 套网格渐变配色（参考 WLED）、12 套光条配色，支持动态流动
- **状态提示**：顶部呼吸条 / 左上角圆点 / 右上角圆点 / 不显示
- **解锁方式**：锁屏快捷键（可多组）、解锁热键、密码解锁；自动锁定、开机启动、关闭主窗口行为、Windows 锁屏集成
- **预览模式**：不锁屏，把效果叠在桌面最上层，边调边看
- **解锁后自动回收内存**

---

# Clock Lock Screen 0.9.0

Your AI agent is still running, a download is halfway done, a script hasn't finished — you step away, but the PC must not sleep and nobody should touch your screen.

## Download

`ClockLockScreen_v0.9.0_win_x64.zip` — unzip and run `ClockLockScreen.exe`.

- Requires [.NET 8 Desktop Runtime](https://aka.ms/dotnet/8.0/windowsdesktop-runtime-win-x64.exe)
- Requires [WebView2 Runtime](https://developer.microsoft.com/microsoft-edge/webview2/) (preinstalled on most Windows 11)
- Administrator rights are requested on first run (locking and global hotkeys)
- Keep `fonts/`, `wwwroot/` and `WebView2Loader.dll` next to the executable
- Toggle autostart off and on again after upgrading, so the scheduled task points at the new path

> Upgrading from any 0.8.x (including 0.8.6) works directly; existing settings migrate automatically.
> Experimental liquid glass is no longer included as of 0.9.0 — the interface uses clean solid cards instead, avoiding the flicker and ghosting the glass dock had.

---

## What changed in 0.9.0 since 0.8.6

### 1. Completely redesigned interface

- A new look throughout: rounded cards, pill segmented controls, Windows 11 style switches and sliders; a borderless custom title bar (drag to move, double-click to maximise)
- Two navigation styles: floating dock (default) or sidebar, switchable any time
- Theme: System / Light / Dark; 8 preset accent colours + a custom colour; a Pure Black mode for dark theme
- New logo: a line-art "clock + lock" — the round dial is the lock body and the hands are the key cylinder. The tray icon is white line art; the title bar and About page logo follow the theme; the grey circle behind the About logo is gone
- Dock, dialogs and switches are solid cards now — no liquid-glass refraction (the experimental glass suffered from flicker and ghosting and has been removed entirely)

### 2. Lock-screen presets: save as many looks as you like

- Preset list: save the current lock-screen appearance as a preset, set it as preferred, or delete it. Built-ins include "Blur + clock", "Transparent", and "Editing" which follows your current settings
- Every lock hotkey can be bound to its own preset (locking with that hotkey applies it); leave it unbound to follow the preferred preset
- Changing any appearance option under "Display & Interaction" automatically updates the "Editing" preset and makes it preferred

### 3. First-run guide upgraded

- With no lock hotkey the window no longer hides in the tray — a "Set a lock hotkey" guide opens instead; a banner stays at the top afterwards with a button to set it any time
- In the guide you can pick a preset directly, or choose "Custom" and use the original blur / mask / clock switches — changes apply immediately
- Switches changed in the guide are written into the "Editing" preset and made preferred
- "Block Task Manager" is now **off by default**; turning it on asks for confirmation first, explaining that it changes a Windows registry policy and that some antivirus software may block or flag it

### 4. Fixes

- **"Reset settings" actually works now**: it used to delete the config, then the exit-time save of the window size wrote the old settings straight back into `config.json`. A reset now returns to a clean default state (the first-run guide appears again) and waits for the old process to exit before starting the new one, avoiding the single-instance clash
- After setting a hotkey in the first-run guide, it shows up immediately under "Lock settings → Lock hotkey" — no need to click "Add a hotkey" first
- Fixed appearance switches changed in the guide not being saved into the "Editing" preset, which left locking on the old look
- Fixed a crash on startup when the theme is set to "Follow system"
- Crash log: unhandled exceptions are appended to `crash.log` in the config directory

### 5. What 0.8.7 – 0.8.11 added (all included in 0.9.0)

- **Screen blur**: Frozen (default — one snapshot at lock time) and Live (1–10 fps, capture resolution 10%–100%, default 50%), strength 0–100%
- **From "pick one of three" to three independent layers**: blur / mask / flip clock combine freely; all off means fully transparent
- **Mask in any colour**: solid or mesh gradient, 8 preset palettes, two custom colours with a swap button, gradient angle and flow speed, opacity
- **Restore default appearance**: one click resets blur, mask, clock and indicator; password, hotkeys, auto-lock, autostart, language, theme and imported fonts are untouched
- **"Reset settings" also disables autostart** (autostart lives in a scheduled task, not the config file)
- Preview now captures the backdrop on demand and keeps the settings window out of the capture, so it matches the real lock screen
- New defaults: blur strength 8, black mask 35%, 90 fps, clock scale 130%, seconds shown, card radius 20, card fill 90

## Already in 0.8.6

- **Flip animation**: the top half falls, the bottom half rises, clipped so nothing ghosts; separate digit gap and group gap
- **7 bundled open-source fonts**: Bebas Neue (default) / Barlow Condensed / Oswald / Archivo Narrow / Anton / Orbitron / Share Tech Mono, all SIL OFL; import your own `.ttf` / `.otf`
- **Everything adjustable**: clock opacity, size, vertical position, digit gap, group gap, flip speed, frame rate (10–240 fps), corner radius, card fill, border, seam line — all sliders with two-decimal direct input
- **Colours**: 8 mesh-gradient presets (inspired by WLED), 12 indicator palettes, with optional flow
- **Status indicator**: top breathing bar / top-left dot / top-right dot / none
- **Unlocking**: lock hotkeys (multiple groups), unlock hotkey, password; auto-lock, autostart, close-window behaviour, Windows lock integration
- **Preview mode**: overlays the effect on your desktop without locking, so you can tune while watching
- **Memory is reclaimed automatically after unlocking**

---

完整说明见 [README](https://github.com/ruilin365/ClockLockScreen#readme) ｜ Full documentation in the [README](https://github.com/ruilin365/ClockLockScreen#readme)
