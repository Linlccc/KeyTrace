<p align="center">
  <img src="docs/logo/logo.svg" width="112" height="112" alt="KeyTrace logo" />
</p>

<h1 align="center">KeyTrace · 键鼠使用统计</h1>

<p align="center">基于 <strong>AwAUI + .NET 11 + C# 14</strong> 构建的像素风键盘 / 鼠标使用统计桌面工具 · <strong>AwAUI 24 小时 AI 造物赛</strong>参赛作品 <code>#AwAUI24H</code></p>

KeyTrace 在后台通过全局输入钩子静默记录每一次按键、鼠标点击、滚轮与指针移动，数据只保存在本机 SQLite 中；界面全部由 AwAUI 自绘，采用 4px 网格、1px 墨线、硬投影与阶梯色带的像素风（Pixel Art）设计语言——暖纸底与深海墨底两套主题只共用 25 个十六进制色值，内嵌 Fusion Pixel 像素字体与 16×16 像素图标，把今日实时输入舞台、分时活跃趋势、104 键键盘热力图、交互式鼠标热力图、输入事件流与数据洞察整合在同一个桌面应用里，帮助你了解自己的输入习惯与工作节奏。

## 界面截图

> 以下截图由项目自带的无头渲染工具 `tools/KeyTrace.Preview` 对真实界面实际渲染生成（用法见「无头预览」）。

| 界面 | 浅色 | 深色 |
| --- | --- | --- |
| 今日实时 | ![今日实时 · 浅色](docs/screenshots/live-light.png) | ![今日实时 · 深色](docs/screenshots/live-dark.png) |
| 总览 | ![总览 · 浅色](docs/screenshots/dashboard-light.png) | ![总览 · 深色](docs/screenshots/dashboard-dark.png) |
| 键盘热力图 | ![键盘热力图 · 浅色](docs/screenshots/keyboard-light.png) | ![键盘热力图 · 深色](docs/screenshots/keyboard-dark.png) |
| 鼠标分析 | ![鼠标分析 · 浅色](docs/screenshots/mouse-light.png) | ![鼠标分析 · 深色](docs/screenshots/mouse-dark.png) |
| 输入记录 | ![输入记录 · 浅色](docs/screenshots/history-light.png) | ![输入记录 · 深色](docs/screenshots/history-dark.png) |
| 设置 | ![设置 · 浅色](docs/screenshots/settings-light.png) | ![设置 · 深色](docs/screenshots/settings-dark.png) |
| 托盘菜单 | ![托盘菜单 · 浅色](docs/screenshots/tray-light.png) | ![托盘菜单 · 深色](docs/screenshots/tray-dark.png) |

## 界面实现（AwAUI 像素风）

界面不依赖任何第三方设计系统或组件库，全部基于 AwAUI 的布局 / 自绘能力与项目内自绘像素组件实现，视觉遵循 [pixel-art-web-design](https://github.com/CacinieP/pixel-art-web-design) 的像素风 SOP：

- **风格配置（四滑块）**：
  - **archetype family**：像素风（Pixel Art / 复古像素桌面与自绘像素仪器面板），延续「记录仪 / 输入账本（Input Ledger）」的产品概念；
  - **shading depth — stepped**：不使用渐变，所有明暗由 4 阶中性色与 sea / gold / coral / leaf 四条 3–5 阶色带（如 `#bfe3d0 → #6fb7a5 → #3d8078 → #245055`）分阶表达；
  - **outline strength — hard**：1px 墨线 `#1a1a2e` 勾边（控件与面板 2px），配 `0 4px 0 0` 硬投影与 1px 内 / 外 bevel（左上亮边、右下暗边）；
  - **animation budget — none**：无 transition、无 keyframes、无连续补间、无缩放 / 位移过渡，交互反馈全部由即时状态切换表达；
  - **light source**：左上光源——键帽与面板左上沿为亮边、右下沿为暗边，投影固定落向右下。
- **网格与几何**：4px 基准单位（间距、投影偏移均为 4px 倍数），1px 像素线，所有容器 / 按钮 / 键帽 / 输入框一律直角（无圆角）；字号只用 12 / 24 / 36px 三档像素字号。
- **25 色调色板**：`Styles/app.css` 全部规则只使用 25 个 hex 色值（浅 / 深主题共用）。固定色带：墨 `#1a1a2e`、纸 `#f4f1e8`、海绿 `#bfe3d0 / #6fb7a5 / #3d8078 / #245055`、金黄 `#ffe6a3 / #f2c14e / #c98a3a / #7a5230`、珊瑚 `#ffb08a / #e86a5a / #b23a48 / #6e2740`、叶绿 `#d4e39a / #94b86a / #5a8055 / #335043` 与深色中性阶 `#101020 / #24243d / #3a3a55 / #0a0a16 / #8d91a3` 等。浅色主题以暖纸 `#e8e2d0` 为底、`#f4f1e8` 为面板底并铺 4px 网格线；深色主题翻转为 `#101020` 底、`#1a1a2e` 面板与 `#24243d` 次级面板；全界面不使用任何紫色 / 粉紫。状态类通过覆写局部变量切换（暂停 `--kt-hero-bg: #245055`、异常 `#6e2740`），不引入新色。
- **主题 token 与样式管线**：语义变量（`--kt-bg` / `--kt-panel` / `--kt-panel-2` / `--kt-fg` / `--kt-muted` / `--kt-border` / `--kt-shadow` / `--kt-bevel-hi` / `--kt-bevel-lo` / `--kt-hero-*` / `--kt-heat-0..5` 等）定义在 `.kt-shell` 上，深色主题由 `:root[data-kt-theme="dark"] .kt-shell` 整体覆盖；视觉规则全部手写在 `Styles/app.css` 的 `@layer components` 中（`kt-*` / `kb-*` / `keycap-*` / `mouse-*` / `heat-*` 等）。Tailwind v4 只承担布局（`flex` / `grid` / 4px 倍数间距 / 尺寸 / 任意值），项目通过 `AwAUITailwindStylesheet` + `AwAUITailwindSource` + `AdditionalFiles ... AwAUITailwind="Source"` 把 `app.css`、`.awaui` 标记与 C# 源码中的类名一起编译进 `KeyTraceTailwind`，因此标记里的 `w-[236px]`、`grid-cols-4` 等写法均可生效。
- **自绘像素组件**：`Views/Components/` 内置 `KtInput`、`KtSwitch`、`KtChipGroup`、`KtDatePicker`（绝对定位弹层）、`KtAlert`、`KtBarChart`、`KtLineChart`、`KtDonutChart`、`KtSparkline` 等；顶部 HUD、底部游戏快捷栏、主题化实时读数条（Hero）、账本式指标卡（`StatCard`）与状态标签由页面模板与代码直接拼装。按钮为 2px 墨框 + 2px 硬投影；焦点态统一 `:focus-visible` 3px 珊瑚色描边并偏移 3px；文本选区为金黄 `#f2c14e` 底 + 墨字；`kbd` 键帽为纸底 1px 墨框 + 2px 硬投影（修饰键为 `#ffe6a3`）；滚动条统一使用 `#3a3a55` 滑块与透明轨道。
- **16×16 像素图标与字体**：`Native/AppIcons.cs` 以逐行像素字符画拼出 16×16 整像素矩形路径（`shape-rendering="crispEdges"`、单色填充 `currentColor`，随外层颜色与主题着色），在界面中以 16px / 32px 整数倍显示；字体为内嵌的 **Fusion Pixel 12px Proportional（zh-Hans）**（SIL OFL 1.1，5.1 MB OTF，嵌入程序集资源），正文 12px、面板标题 24px、实时时钟 36px，不使用任何抗锯齿的现代无衬线字体。
- **自绘像素窗口标题栏**：主窗口使用 AwAUI `WindowDecorations.ExtendClientArea` 去掉系统标题栏与边框，并以 `WindowCornerPreference.None` 保持直角、`BorderColor` 透明去掉 DWM 边框线；顶部 32px 高的自绘像素标题栏（`kt-titlebar`，基于 `data-window-region` 声明 `caption` / `minimize` / `maximize` / `close`）包含三色方块灯、居中窗口标题与最小化 / 最大化还原 / 关闭按钮（`AppIcons` 中的 16×16 像素窗控图标），同时保留原生拖动、双击最大化、贴边分屏、Windows 11 Snap Layouts、缩放边缘与系统菜单；macOS 同样使用自绘标题栏与居中标题：左侧三色方块灯直接作为窗口按钮（珊瑚 = 关闭、金黄 = 最小化、海绿 = 最大化 / 还原，悬停以 2px 墨框反馈），不再显示右侧窗控按钮，并在窗口挂载、打开及状态变化时通过 NSWindow `standardWindowButton:` 隐藏系统交通灯（`Native/MacWindowChrome.cs`）；`Window.Theme` 继续同步原生 DWM / 系统菜单深浅色。
- **游戏化主框架**：主窗口采用「顶部 HUD + 中央舞台 + 底部快捷栏」布局：56px 高的 HUD 整合品牌砖、当前页面阶段编号（01–06）、页面标题与副标题、时间范围页签与实时时钟；中间内容区全宽可滚动，各页面共用同一舞台内边距；底部 64px 高的快捷栏居中排列 6 个 96×48 导航槽（顺序为 01 实时 / 02 总览 / 03 键盘 / 04 鼠标 / 05 记录 / 06 设置，默认打开实时页，当前页以金黄高亮与硬投影呈现按下态），左侧显示记录状态灯与状态说明，右侧显示版本号与暂停 / 继续按钮；标题栏、HUD 与快捷栏形成统一的街机框架，并随主题切换配色——浅色主题使用暖纸底与墨字，深色主题使用暗夜底与米黄字。
- **页面视觉**：总览页为随主题配色的实时读数条（大号时钟 + 三个 8px 方块灯）+ 4 张账本式指标卡 + 像素柱状图 + 数据洞察 + 常用按键排行；今日实时页以随主题切换配色的「输入舞台」为核心——顶部 4 张计分卡（今日按键 / 点击 / 滚轮 / 指针里程），中央 104 键实时键盘（按下键帽金黄点亮 + 亮边光环）、五键像素鼠标（左 / 右 / 中滚轮 / 双侧键实时高亮与按住计数）与指针雷达（多屏等比地图 + 金黄十字线 + 珊瑚准星），四周环绕连击能量格、当前按住筹码、最近输入日志、指针坐标卡与今日主力装备卡；键盘页为 36px 高键帽的 104 键热力板（6 阶热力色 `sw-0..5` + 实时点亮）与单键详情；鼠标页为像素双屏示意图 + 方块热力鼠标 + 堆叠条 + 像素环图；记录页为账本式行列表（序号、时间、像素图标、标题、详情与定位）；设置页含三张按当前界面布局绘制的像素骨架缩略预览主题卡（浅色 / 深色 / 跟随系统左右分屏对照）；托盘菜单叠放在自绘像素桌面与任务栏上，采用与主界面相同的 2px 墨框面板、Hero 与硬投影。
- **图表**：柱状图展示分时 / 每日按键（珊瑚 `#e86a5a`）与点击（海绿 `#6fb7a5`）趋势，折线图展示每日移动距离趋势（`#3d8078`），环形图以珊瑚 / 海绿 / 金黄 / 叶绿展示点击构成；指标卡内嵌像素柱 `Sparkline` 迷你趋势图，单日范围下滚轮改为上下方向对比条、移动改为足球场折算；长周期（>14 天）自动改用「日」标签避免类目标签被截断。全部图表由 AwAUI 绘图表面直接绘制，无渐变填充与装饰性动画。

## 功能特性

- **全局输入记录**：通过 SharpHook 全局钩子后台记录按键、鼠标点击（左 / 右 / 中 / 侧键 1 / 侧键 2）、垂直与横向滚轮、鼠标移动距离，事件持久化到本地 SQLite。
- **今日实时**：默认首屏，游戏化实时输入舞台——顶部 4 张计分卡随今日累计秒级刷新；中央输入舞台（随主题切换暖纸 / 暗夜配色）实时点亮 104 键键盘的按下键帽、五键像素鼠标的按下区域（含当前按住数量）与多显示器指针雷达（约 30fps 刷新指针所在屏幕、九宫格区域、屏内比例与全局坐标）；左侧显示输入连击（1.5 秒内连续输入累计、停手 2 秒清零，含最佳连击与 8 段能量格）、当前按住的按键 / 鼠标筹码与最近 5 条输入日志；右侧显示指针坐标与屏幕规格、今日主力（最常按键、鼠标主力、活跃时长、平均手速、峰值时段、连续活跃）。该页固定展示「今天」，与其它页面共享的时间范围选择器互不影响。
- **总览**：实时计数条（今日按键 / 点击 / 滚轮 / 移动距离，秒级刷新）、核心指标卡（含与上一周期的环比变化）、分时活跃柱状图、数据洞察（活跃时长、连续活跃天数、最近一次输入、高峰时段、最常用按键、最活跃日期）、常用按键排行、多日范围下的每日趋势图、鼠标点击构成。
- **活跃时长口径**：基于分钟级活跃记录，连续 N 分钟无输入视为空闲（阈值可在设置中调整），两端会话合并计算。
- **键盘热力图**：完整 104 键布局（功能键区 + 主键区 + 编辑区 + 数字小键盘），按按下次数相对最高频按键分级着色；实时监听按键状态，物理按下时对应键帽同步点亮；点击任意键帽查看单键详情（次数、占比、每活跃分钟频率、使用排名）；多日范围展示组合键排行（Ctrl / Alt / Shift / Win 组合；macOS 显示为 Ctrl / Option / Shift / Cmd，键盘底行同步为 macOS 修饰键顺序）。
- **鼠标分析**：屏幕与指针（按系统显示器的实际相对位置等比绘制全部屏幕，实时标记鼠标所在显示器、全局坐标、屏内比例与九宫格区域，移动时约 30fps 刷新，显示器增减或缩放变化自动重排）；交互式鼠标热力图（左键 / 右键 / 中键 / 侧键 1 / 侧键 2 按点击次数相对最高频按键分级着色，实时点击时对应区域同步点亮，点击任意按键区域查看点击次数、占比、每活跃分钟频率与使用排名等详情）；按键点击分布（堆叠条 + 明细列表）、左右键占比、滚轮上下方向对比（配色与每日趋势图一致）与净滚动结论、横向滚轮统计、每日滚轮与移动趋势图、按小时的点击时段分布与峰值提示，并标注移动距离的统计口径。
- **输入记录**：服务端分页的事件流（可翻页 / 跳页），支持按 键盘 / 鼠标 / 滚轮 筛选、按关键词或按键码搜索、点击「定位」跳转到指定时间点，鼠标与滚轮事件显示坐标。
- **数据导出与备份**：
  - 导出统计报表（汇总 CSV，带 UTF-8 BOM 便于 Excel 打开；完整 JSON，含区间、汇总、环比、按键 / 鼠标 / 组合键分布与逐时逐日趋势）；
  - 导出原始事件明细 CSV（遵循当前筛选与时间锚点）；
  - 一键备份 / 恢复 SQLite 数据库（备份为单文件，恢复旧版备份时自动重建汇总表）。
- **时间范围**：今天、昨天、近 7 天、近 30 天、本月、自定义起止日期；跨页面共享，自定义范围显示日期选择器。
- **主题**：跟随系统 / 浅色 / 深色 三档，在设置页以与当前界面布局一致的像素骨架预览卡片选择（浅色 / 深色 / 跟随系统左右分屏），实时切换；内容面板、滚动条、自绘标题栏、HUD、底部快捷栏、实时读数条、今日实时页输入舞台与托盘菜单全部随主题整体切换——浅色主题统一为暖纸底，深色主题为暗夜底。
- **设置**：开机自启动、静默启动、关闭窗口最小化到托盘、暂停 / 继续记录、全局快捷键录制（支持重新录制 / 恢复默认 / 禁用，并显示注册状态，区分平台不支持 / 按键不支持 / 配置无效 / 被占用）、分别开关键盘与鼠标记录、空闲判定阈值（1–120 分钟）、数据保留时长（30 / 90 / 180 / 365 天 / 永久，到期自动清理并回收磁盘空间）、排除应用（仅 Windows：命中时自动暂停记录，支持手动添加或捕获前台应用，附提权窗口 UIPI 限制说明）、macOS 辅助功能权限卡片（打开系统设置 / 重新检测权限）、数据目录打开（AwAUI `Launcher`，不可用时回退系统 Shell）、本地数据概况、两步确认清空全部记录。
- **健壮性**：钩子异常退出自动重启；系统锁屏 / 睡眠自动暂停并在恢复后继续（目前仅 Windows）；macOS 非静默启动时弹出“辅助功能”授权提示，未授权时持续检测并在授权后自动开始记录，可在设置页打开系统设置或重新检测；Linux 钩子启动失败时提示检查 `/dev/input` 与 `/dev/uinput` 权限或改用 X11 会话，并记录实际加载的钩子后端，Wayland 下通过相对移动事件统计指针距离；托盘图标随记录状态切换像素配色（记录中珊瑚键帽 + 叶绿角标 / 已暂停海绿键帽 + 金黄角标 / 异常金黄键帽 + 珊瑚角标），单击（左键）直接唤出与主界面同风格的自绘像素托盘菜单，不再有双击行为——头部面板展示记录状态、时钟与今日按键 / 点击 / 滚轮汇总，操作行提供打开主面板、设置、暂停 / 继续记录（附当前快捷键键帽）、打开数据目录与退出，GPU 渲染下为无圆角、2px 墨框 + 硬投影的透明像素面板，软件渲染或透明不可用时自动回退为不透明窗口；弹窗位置由 AwAUI `Screens` 工作区计算（Windows / Linux 贴近主显示器右下角，macOS 贴近主显示器右上角），经 AwAUI `Window.Activate()` 激活到前台，点击其他位置或失焦（`Deactivated`）自动关闭；单实例运行，重复启动唤起已有窗口（无托盘环境也可借此重新呼出主窗口）。
- **其他**：界面功能图标为内联的 16×16 像素 SVG（整像素矩形路径，无第三方图标库；macOS 标题栏三色灯的悬停符号为 12×12）；应用 / 托盘图标由代码按 16×16 像素网格最近邻放大生成，Windows 可执行文件与 macOS `.app` 另内嵌由同一渲染器导出的 `.ico` / `.icns`。

## 运行步骤

### 环境要求

- **.NET SDK 11.0.100**（`global.json` 已固定 `11.0.100` 并设置 `rollForward: latestFeature`，更新的 11.0.x 功能带亦可直接使用）
- **Windows 10 / 11 x64**（本项目在 Windows 11 x64 上开发与验证）、**macOS 12+（x64 / arm64）**、**Linux x64 / arm64**；工程按目标 RID 条件引用 AwAUI `Desktop.Windows` / `Desktop.macOS` / `Desktop.Linux` 桌面后端，SharpHook 与 AwAUI 本身均为跨平台库
  - **跨平台实现**：托盘单击菜单与托盘定位（AwAUI `Screens`）、屏幕与指针板块的显示器枚举（AwAUI `Screens`，Windows / macOS / X11 分别读取显示器布局与缩放）、弹窗激活（`Window.Activate()`）与失焦关闭（`Deactivated`）、无系统边框的自绘标题栏（`WindowDecorations.ExtendClientArea` + `data-window-region` 声明式命中测试，`Window.Minimize()` / `ToggleMaximize()` / `Close()`；macOS 额外隐藏系统交通灯，见 `Native/MacWindowChrome.cs`）、原生窗口主题深浅色（`Window.Theme`）、系统深浅色偏好监听（`IAppearancePreference`，X11 / Wayland 经平台服务接入，Windows / macOS 在窗口挂载时提前接入，避免非 Windows 首屏浅色闪烁）、数据目录打开（AwAUI `Launcher`，不可用时回退系统 Shell）、全局快捷键（`GlobalHotKeyService`）、开机自启动（AutoLaunch：Windows 注册表 Run 项 / macOS LaunchAgent / Linux XDG autostart）均走 AwAUI / 跨平台库能力，除 macOS 的三处最小 ObjC 调用（隐藏系统交通灯 `Native/MacWindowChrome.cs`、状态栏图标 `Native/MacTrayIcon.cs`、Dock 图标显隐 `Native/MacDockPolicy.cs`）外不依赖项目内 P/Invoke
  - **macOS**：输入监听需要授予「辅助功能」权限。非静默启动时通过 SharpHook `UioHookProvider.IsAxApiEnabled(true)` 弹出系统授权提示；未授权时状态为“缺少权限”，看门狗每 2 秒检测并在授权后自动启动钩子，设置页提供“打开系统设置”与“重新检测权限”。快捷键主键范围按 macOS 过滤（不支持 F13–F24 / Insert / PrintScreen / Pause，注册失败时区分按键不支持 / 配置无效 / 被占用），界面与快捷键修饰键显示为 Option / Cmd。发布包为 NativeAOT 并打包成 `KeyTrace.app`（ad-hoc 签名）；首次打开若被 Gatekeeper 拦截可执行 `xattr -dr com.apple.quarantine KeyTrace.app`；AutoLaunch 1.0.1 生成 LaunchAgent plist 时未对路径做 XML 转义，请将程序放在不含 `&` / `<` 等字符的路径下。菜单栏图标（`NSStatusItem`）在其他平台走 AwAUI `TrayIconProvider`，macOS 上改由 `Native/MacTrayIcon.cs` 创建同属 AwAUI `TrayIcon` 事件模型的状态栏项：监听 `NSApplicationDidFinishLaunchingNotification`，在应用完成启动后再挂载（启动时若事件循环已在运行则立即创建，若通知晚于创建则重建），图标由 `AppIconFactory` 的像素位图最近邻缩放为 32×32 后按 16pt 显示，并在配置完成后显式切换一次 `setVisible:` 以适配 macOS 26 的场景化状态项；图像创建失败时回退为 `KT` 文本标题以免完全不可见；若菜单栏仍未出现图标，可在「系统设置 → 菜单栏 → 允许在菜单栏显示」中确认 KeyTrace 已开启，并查看 `~/Library/Application Support/KeyTrace/logs/app-*.log` 中的 `Tray icon created.` / `Tray icon is unavailable` / `macOS status item created (image=..., visible=...)` 日志；标题栏左侧三色灯直接作为关闭（珊瑚）/ 最小化（金黄）/ 最大化或还原（海绿）按钮，悬停或键盘聚焦时在灯上显示 12×12 像素符号（× / − / 方框 / 重叠双框），Windows 端保持原有右侧窗控按钮；Dock / Finder 图标由 `.app/Contents/Resources/KeyTrace.icns` 决定（macOS 不向窗口传 `WindowOptions.Icon`，避免 AwAUI 用低分辨率位图覆盖）；关闭窗口到托盘或静默启动时，`Native/MacDockPolicy.cs` 通过 `setActivationPolicy:` 切到配件模式（Accessory）隐藏 Dock 图标，从托盘菜单或单实例唤起主窗口时切回常规模式（Regular）并激活应用；若访达显示的图标仍是旧缓存，可重新解压 `KeyTrace.app` 后执行 `killall Finder`（必要时 `lsregister -f KeyTrace.app`）刷新 LaunchServices 图标索引
  - **Linux**：X11 会话使用 XRecord 后端；Wayland 会话使用 SharpHook 的 libinput / uinput 后端，需要当前用户可访问 `/dev/input` 与 `/dev/uinput`（加入 `input` 组并配置 udev 规则），否则启动失败时界面会提示并周期性重试，日志会记录请求与实际加载的后端。Wayland 指针移动通过相对移动事件统计，点击 / 滚轮事件的坐标可能为 (0,0)（不影响计数与移动距离），且系统不提供全局指针绝对坐标，鼠标页「屏幕与指针」板块仅展示显示器布局。托盘基于 StatusNotifierItem，GNOME 需安装 AppIndicator 扩展；无托盘图标时关闭主窗口将退出应用，重新启动会通过单实例机制唤起已有实例的主窗口；发布包为 NativeAOT 原生可执行文件（Ubuntu 24.04 构建，需 Ubuntu 24.04 或更新的发行版）
  - **仍仅 Windows**：排除应用（前台应用进程识别）、锁屏 / 睡眠自动暂停（`SessionMonitor`，AwAUI 暂无跨平台的会话与电源事件服务）、管理员窗口 UIPI 限制说明（非 Windows 平台设置页会自动隐藏相关控件并给出提示）。托盘菜单目前固定弹在主显示器工作区角落，多显示器场景下非主屏上的托盘图标也会在主屏角落弹出菜单
- 无需单独安装数据库：SQLite 由 `Microsoft.Data.Sqlite` 内嵌，首次运行自动建库

### 启动命令

在仓库根目录（包含 `KeyTrace.slnx`）执行：

```powershell
# 还原依赖并启动桌面应用
dotnet run --project src/KeyTrace
```

首次启动会在用户数据目录自动创建 `keytrace.db`（SQLite 数据库）、`preferences.json`（偏好设置）与 `logs/`（运行日志）：Windows 为 `%LocalAppData%\KeyTrace`，macOS 为 `~/Library/Application Support/KeyTrace`，Linux 为 `$XDG_DATA_HOME/KeyTrace`（默认 `~/.local/share/KeyTrace`）。默认关闭主窗口会最小化到系统托盘继续记录，可在「设置 → 启动与托盘」中调整。

可选启动参数：

| 参数 | 说明 |
| --- | --- |
| `--software` | 强制使用软件渲染后端（默认优先 GPU） |
| `--devtools` | 启动时打开 AwAUI DevTools 面板（仅 Debug 构建可用；Release / NativeAOT 默认禁用并裁剪诊断功能） |
| `--autostart` | 开机自启动调用；配合设置中的「静默启动」只驻留托盘 |

不想安装 .NET SDK 时，可解压「发布」一节生成的独立包直接运行（Windows 为带应用图标的 NativeAOT 可执行程序，macOS 为 `KeyTrace.app`，Linux 为 NativeAOT 原生可执行文件，均无需预装 .NET 运行时）。

## 测试

`tests/KeyTrace.Tests` 使用 xUnit 覆盖核心逻辑（范围计算、快捷键解析与格式化 / 失败原因 / macOS 按键过滤、偏好持久化、实时状态 / 按住快照 / 滚轮事件、指针移动距离换算、显示器布局映射与指针定位、SQLite 存储与分页 / 备份恢复 / 清理、导出 CSV / JSON、旧库回溯等，共 168 个用例）：

```powershell
dotnet test tests/KeyTrace.Tests/KeyTrace.Tests.csproj -c Debug
```

> 注意需使用 Debug 配置运行测试（Release 配置启用了 NativeAOT 发布属性）。

## 项目结构

```
KeyTrace/
├─ KeyTrace.slnx
├─ Directory.Build.props          # net11.0 / LangVersion latest / Nullable enable
├─ global.json                    # SDK 11.0.100
├─ .github/workflows/release.yml  # 打 tag 自动测试并以 NativeAOT 发布三平台程序包（macOS 打包为 .app）
├─ scripts/package-macos.sh       # 将 macOS NativeAOT 产物组装为 KeyTrace.app 并 ad-hoc 签名
├─ docs/logo/                     # 品牌 Logo：像素风矢量母版 logo.svg（16×16 源网格）与 PNG 导出
├─ docs/screenshots/              # README 界面截图
├─ src/KeyTrace/
│  ├─ Program.cs / App.cs         # 入口与 AwAUI 应用生命周期
│  ├─ Models/                     # 统计模型、偏好、时间范围
│  ├─ Native/                     # 键位目录、16×16 像素 SVG 图标、应用/托盘图标像素光栅化、原生托盘宿主、macOS 状态栏图标与系统交通灯隐藏、权限检查
│  ├─ Services/                   # 记录服务、SQLite 存储、实时状态、托盘服务与菜单宿主、字体注册、自启动、组合根
│  ├─ Styles/app.css              # 像素风设计系统（4px 网格、硬投影、bevel、浅 / 深主题 token）
│  ├─ Assets/Fonts/               # 内嵌 Fusion Pixel 像素字体及其 OFL / 上游许可证
│  ├─ Assets/Icons/               # 安装包图标：由 AppIconFactory 导出的 keytrace.ico 与 keytrace.icns
│  └─ Views/                      # *.awaui 标记页面 + code-behind 与 Components/ 自绘像素组件
├─ tests/KeyTrace.Tests/          # xUnit 自动化测试
└─ tools/KeyTrace.Preview/        # 无头渲染工具：页面转 PNG、品牌图标与安装包图标导出
```

## 无头预览

`tools/KeyTrace.Preview` 使用 AwAUI.Headless 将页面离线渲染为 PNG，便于视觉回归与生成截图：

```powershell
dotnet run --project tools/KeyTrace.Preview -- --page dashboard --theme light --out preview/dashboard-light.png
```

`--page logo` 不走界面渲染，而是直接调用生产渲染器 `AppIconFactory` 按 16×16 像素网格最近邻放大导出品牌图标（任意尺寸、支持状态与角标）：

```powershell
dotnet run --project tools/KeyTrace.Preview -- --page logo --size 512 --out docs/logo/logo.png
```

安装包图标（Windows `keytrace.ico` 与 macOS `keytrace.icns`）由同一生产渲染器导出：

```powershell
dotnet run --project tools/KeyTrace.Preview -- --page iconpack --out src/KeyTrace/Assets/Icons
```

| 参数 | 默认 | 说明 |
| --- | --- | --- |
| `--page` | `live` | `live` / `dashboard` / `keyboard` / `mouse` / `history` / `settings` / `tray`（自绘托盘菜单，叠放在模拟像素桌面与任务栏上）/ `logo`（导出品牌图标）/ `iconpack`（导出安装包用的 `keytrace.ico` 与 `keytrace.icns`） |
| `--theme` | `light` | `light` / `dark` |
| `--range` | `today` | `today` / `yesterday` / `7d` / `30d` / `month` / `custom` |
| `--width` / `--height` | `1280` / `830` | 窗口尺寸（`tray` 默认 `720` / `560`） |
| `--frames` | `48` | 渲染帧数 |
| `--out` | `{page}-{theme}.png` | 输出路径（`iconpack` 模式为输出目录） |
| `--empty` | - | 使用空数据源展示空状态 |
| `--paused` | - | 以暂停状态渲染 |
| `--no-permission` | - | 以缺少辅助功能权限状态渲染（展示权限提示与设置页权限卡片） |
| `--opaque` | - | 托盘菜单以不透明回退模式渲染（无透明边距） |
| `--switch-theme` | - | 渲染中途切换到相反主题，验证运行时主题切换 |
| `--size` | `512` | `logo` 模式输出尺寸（16–1024） |
| `--state` | `active` | `logo` 模式状态配色：`active` / `paused` / `warning` |
| `--badge` | - | `logo` 模式附加托盘状态角标（记录中 / 已暂停 / 异常） |

## 发布

Release 配置启用 NativeAOT：Windows、macOS、Linux 的 5 个发布包全部为原生可执行文件（目标机器无需安装 .NET 运行时）。Windows 可执行文件内嵌应用 Logo 图标，macOS 产物打包为 `KeyTrace.app`。

**GitHub Actions 自动发布（三平台全 NativeAOT）**

推送任意标签（例如 `v1.0.2` 或 `1.0.2`）会触发 `.github/workflows/release.yml`：先在 `windows-latest` 上以 Debug 配置运行全部测试，通过后按矩阵在对应架构的原生运行器上发布 5 个 NativeAOT 架构包，并自动创建或更新对应标签的 GitHub Release（使用仓库自带的 `GITHUB_TOKEN`，无需额外 Secrets）。标签前缀 `v` 会在包名中自动去掉，Release 同时附带 `SHA256SUMS.txt` 校验文件。带预发布后缀的标签（例如 `v1.0.2-preview.1`）同样触发构建，对应的 GitHub Release 会自动标记为 prerelease，不会占用 Latest：

| 平台 | 运行器 | 发布产物 | 打包方式 |
| --- | --- | --- | --- |
| Windows | `windows-latest` | `KeyTrace-<版本>-win-x64.zip` | NativeAOT，可执行文件内嵌 Logo 图标 |
| Linux | `ubuntu-24.04` / `ubuntu-24.04-arm` | `KeyTrace-<版本>-linux-x64.tar.gz`、`KeyTrace-<版本>-linux-arm64.tar.gz` | NativeAOT 原生可执行文件 |
| macOS | `macos-15-intel` / `macos-15` | `KeyTrace-<版本>-osx-x64.tar.gz`、`KeyTrace-<版本>-osx-arm64.tar.gz` | NativeAOT，打包为 `KeyTrace.app` |

- Linux 构建前会安装 `clang` 与 `zlib1g-dev` 作为 NativeAOT 链接工具链；Linux 包在 Ubuntu 24.04 上构建，建议在 Ubuntu 24.04 或更新的发行版运行。
- macOS 构建后在 macOS 运行器上执行 `scripts/package-macos.sh`：把 NativeAOT 可执行文件与 `e_sqlite3.dylib`、`libuiohook.dylib` 放入 `KeyTrace.app/Contents/MacOS/`，字体许可证放入 `Contents/Resources/LICENSES/`，并写入 `Info.plist`（标识 `com.linlccc.keytrace`、`CFBundleShortVersionString` 取完整标签版本、`CFBundleVersion` 取构建时间戳 `yyyyMMddHHmm`（可用环境变量 `KEYTRACE_BUILD_VERSION` 覆盖，用于刷新访达 / LaunchServices 的图标缓存）、最低系统版本 12.0）与 `Contents/Resources/KeyTrace.icns`，随后对全部 Mach-O 做 ad-hoc 签名（`codesign --sign -`）并校验。
- 构建步骤会检查发布目录中不存在 `KeyTrace.dll`，确保产物来自 NativeAOT 而不是托管发布。

```bash
git tag v1.0.2
git push origin v1.0.2
```

**Windows x64（NativeAOT）**

```powershell
dotnet publish src/KeyTrace -c Release -r win-x64 -o artifacts/KeyTrace-1.0.2-win-x64
```

产物约 21.7 MB：`KeyTrace.exe`（NativeAOT 编译，内嵌 5.1 MB 像素字体与应用图标，约 19.0 MB）、`e_sqlite3.dll`、`uiohook.dll`，以及 `LICENSES/` 内的字体许可证（Fusion Pixel OFL 与上游 ark-pixel / cubic-11 / galmuri 许可文件）；放在同一目录即可运行，资源管理器与任务栏会显示像素键帽 Logo。压缩包为 `artifacts/KeyTrace-1.0.2-win-x64.zip`（约 8.3 MB）。

**Linux x64 / arm64（NativeAOT）**

在对应架构的 Linux 构建机（需安装 `clang` 与 `zlib1g-dev`）上执行：

```bash
dotnet publish src/KeyTrace -c Release -r linux-x64 -o artifacts/KeyTrace-1.0.2-linux-x64
dotnet publish src/KeyTrace -c Release -r linux-arm64 -o artifacts/KeyTrace-1.0.2-linux-arm64
tar -czf artifacts/KeyTrace-1.0.2-linux-x64.tar.gz -C artifacts KeyTrace-1.0.2-linux-x64
tar -czf artifacts/KeyTrace-1.0.2-linux-arm64.tar.gz -C artifacts KeyTrace-1.0.2-linux-arm64
```

每个目录包含 NativeAOT 原生可执行文件 `KeyTrace`、原生库（`libe_sqlite3.so`、`libuiohook*.so`（x11 / xrecord / wayland）；按 RID 引用对应的 `AwAUI.Desktop.*` 后端）与 `LICENSES/` 字体许可证。归档保留可执行权限：

```bash
tar -xzf KeyTrace-1.0.2-linux-x64.tar.gz
chmod +x KeyTrace-1.0.2-linux-x64/KeyTrace        # 若通过不保留权限的方式传输
./KeyTrace-1.0.2-linux-x64/KeyTrace
```

**macOS x64 / arm64（NativeAOT + `KeyTrace.app`）**

在对应架构的 macOS 构建机（需安装 Xcode Command Line Tools 提供 `clang` 与 `codesign`）上执行：

```bash
dotnet publish src/KeyTrace -c Release -r osx-arm64 -o artifacts/KeyTrace-1.0.2-osx-arm64
bash scripts/package-macos.sh 1.0.2 osx-arm64 artifacts/KeyTrace-1.0.2-osx-arm64 artifacts/KeyTrace-1.0.2-osx-arm64.tar.gz
# Intel 架构：将 osx-arm64 换成 osx-x64
```

`scripts/package-macos.sh` 会组装 `KeyTrace.app`：

```text
KeyTrace.app/Contents/
├─ Info.plist                      # CFBundleIdentifier=com.linlccc.keytrace、版本、最低 macOS 12.0
├─ MacOS/KeyTrace                  # NativeAOT 可执行文件
├─ MacOS/e_sqlite3.dylib
├─ MacOS/libuiohook.dylib
└─ Resources/
   ├─ KeyTrace.icns                # 由 AppIconFactory 导出的像素键帽图标
   └─ LICENSES/                    # 字体许可证
```

打包脚本会移除 `.pdb` / `.dbg` / `.dSYM`，用 `plutil -lint` 校验 `Info.plist`，对 `.dylib` 与 `.app` 做 ad-hoc 签名并 `codesign --verify --deep --strict`，最后生成 `artifacts/KeyTrace-1.0.2-<rid>.tar.gz`（归档内顶层为 `KeyTrace.app`）。使用：

```bash
tar -xzf KeyTrace-1.0.2-osx-arm64.tar.gz
xattr -dr com.apple.quarantine KeyTrace.app   # 若首次打开被 Gatekeeper 拦截
open KeyTrace.app
```

首次运行需在“系统设置 → 隐私与安全性 → 辅助功能”中允许 KeyTrace；可将 `KeyTrace.app` 拖入「应用程序」目录后再打开。Linux 使用 Wayland 后端时需按上文配置 `/dev/input` 与 `/dev/uinput` 访问权限。

- 进一步压缩体积：追加 `-p:SizeOptimized=true`（启用 InvariantGlobalization / InvariantTimezone、移除堆栈符号等体积预设）。
- 当前本地 `artifacts/`（已加入 `.gitignore`，不随仓库提交）可包含手动发布生成的产物，例如 Windows 包 `KeyTrace-1.0.2-win-x64.zip`、Linux 目录/归档与 macOS `KeyTrace.app` 归档；GitHub Actions 的自动发布产物直接挂在对应标签的 GitHub Release 上。

## 品牌 Logo

<p align="left">
  <img src="docs/logo/logo.png" width="96" height="96" alt="KeyTrace logo 512" />
  <img src="docs/logo/logo-256.png" width="56" height="56" alt="KeyTrace logo 256" />
</p>

- **设计概念（Key + Trace，16×16 像素键帽）**：外圈 1px 墨线 `#1a1a2e` 勾出一枚像素键帽，砖面为珊瑚 `#e86a5a`，左上 1px 亮边 `#ffb08a`、右下 1px 暗边 `#b23a48`（左上光源）；键帽内嵌墨色 K 形轨迹——2px 竖干加阶梯折线右臂，右下端点的 2×2 纸色方块 `#f4f1e8` 是轨迹节点，寓意每一次按键与点击都被连成一条可回看的轨迹。整套图形只用 5 个色块、16×16 源网格，最近邻整数倍放大后保持硬边。
- **托盘状态配色与角标**：托盘图标在右下叠加 6×6 像素角标（1px 墨框 + 4×4 状态色），键帽同步切换配色——记录中（珊瑚键帽 `#e86a5a` / 亮边 `#ffb08a` / 暗边 `#b23a48` + 叶绿角标 `#94b86a`）、已暂停（海绿键帽 `#6fb7a5` / 亮边 `#bfe3d0` / 暗边 `#3d8078` + 金黄角标 `#f2c14e`）、异常（金黄键帽 `#f2c14e` / 亮边 `#ffe6a3` / 暗边 `#c98a3a` + 珊瑚角标 `#e86a5a`）；带角标时 K 轨迹向左上让位。
- **应用位置**：
  - 应用图标 / 任务栏图标：`AppIconFactory` 按 16×16 像素网格逐像素生成 RGBA 并最近邻放大（任意尺寸硬边无损，不依赖图片资源）；
  - 系统托盘图标：`AppIconFactory` 带状态角标版本，供托盘窗口与原生托盘 HICON 使用；
  - 顶部 HUD、托盘菜单与设置页「关于 KeyTrace」的品牌砖：`AppIcons.LogoMark` 16×16 内联像素 SVG（K 形轨迹 + 2×2 轨迹节点，随品牌砖前景色着色），按 32px 整数倍显示。
- **资源文件**：像素矢量母版 `docs/logo/logo.svg`（`viewBox="0 0 16 16"`，按色合并的整像素路径，`shape-rendering="crispEdges"`，默认按 512 导出）；`docs/logo/logo.png`（512×512）与 `docs/logo/logo-256.png`（256×256）由 `tools/KeyTrace.Preview --page logo` 从生产渲染器直接生成，与程序内图标像素级一致。
- **安装包图标资源**：`src/KeyTrace/Assets/Icons/keytrace.ico`（16 / 32 / 48 / 64 / 128 / 256 px，前五档 32 位 DIB、256 px 为 PNG）由 `KeyTrace.csproj` 的 `<ApplicationIcon>` 嵌入 Windows 可执行文件；`keytrace.icns`（16–1024 px，含 16@2x / 32@2x / 128@2x / 256@2x / 512@2x 等 PNG 分块）由 `scripts/package-macos.sh` 复制为 `KeyTrace.app/Contents/Resources/KeyTrace.icns`（所有像素 alpha 均为 255，整幅不透明，符合 macOS 26 Tahoe 的系统圆角裁切规则，不会被套上灰色 squircle 框）。两者均由 `tools/KeyTrace.Preview --page iconpack` 从 `AppIconFactory` 导出，与运行时图标逐像素一致。

## 第三方库声明

本项目引用的第三方库如下（均为通过 NuGet 引入的开源库，仅作功能依赖，未修改其源码）：

| 名称 | 版本 | 用途 | 许可证 / 来源 |
| --- | --- | --- | --- |
| AwAUI（元包）及同系列 `AwAUI.Markup`、`AwAUI.DevTools`（仅 Debug 构建引用）、`AwAUI.Headless`、`AwAUI.Imaging`、`AwAUI.Tailwind` | 0.3.10 | 跨平台 UI 引擎、`.awaui` 组件编译、自绘渲染（GPU / 软件）、无头渲染、Tailwind v4 样式编译、DevTools | AwAUI 官方包，作者 AwAUI，仓库 <https://github.com/AwAUI/AwAUI>（NuGet 包未声明 license 字段） |
| `AwAUI.Desktop.Windows` / `AwAUI.Desktop.macOS` / `AwAUI.Desktop.Linux` | 0.3.10 | 按目标平台条件引用的 AwAUI 桌面窗口后端与渲染器 | 同上 |
| Fusion Pixel 12px Proportional（zh-Hans，`fusion-pixel-12px-proportional-zh_hans.otf`） | 2026.11.10 | 界面像素字体（正文 / 标题 / 时钟），嵌入程序集资源并随包分发 | SIL OFL 1.1，TakWolf，<https://github.com/TakWolf/fusion-pixel-font>（内嵌 OFL 文本及上游 ark-pixel / cubic-11 / galmuri 许可证） |
| `SharpHook.Reactive` | 8.0.3 | 跨平台全局键盘 / 鼠标钩子（运行时随包分发各平台 libuiohook 原生库：`uiohook.dll`、`libuiohook.dylib`、Linux `libuiohook*.so`） | MIT，Tolik Pylypchuk，<https://sharphook.tolik.io/> |
| `AutoLaunch` | 1.0.1 | 跨平台开机自启动（Windows 注册表 Run 项 / macOS LaunchAgent / Linux XDG autostart） | MIT，Linlccc，<https://github.com/Linlccc/AutoLaunch> |
| `Microsoft.Data.Sqlite` | 11.0.1 | 本地 SQLite 存储（运行时随包分发 `e_sqlite3.dll` / `libe_sqlite3.so` / `libe_sqlite3.dylib`，SQLite 本体为 Public Domain） | MIT，Microsoft |
| `xunit` / `xunit.runner.visualstudio` | 2.9.3 / 4.0.2 | 单元测试框架与运行器（仅测试工程） | Apache-2.0 |
| `Microsoft.NET.Test.Sdk` | 18.13.0 | 测试宿主（仅测试工程） | MIT，Microsoft |

## 素材与字体说明

- **图标与 Logo**：应用图标、托盘图标与品牌 Logo（16×16 像素键帽 + K 形轨迹 + 轨迹节点 + 状态角标）由 `src/KeyTrace/Native/IconFactory.cs` 逐像素生成并按整数倍最近邻放大，任意尺寸硬边无损；界面内的功能图标为 `src/KeyTrace/Native/AppIcons.cs` 中自绘的 16×16 像素内联 SVG 路径（无第三方图标库）；供网页 / 文档使用的像素矢量母版位于 `docs/logo/logo.svg`；安装包图标 `src/KeyTrace/Assets/Icons/keytrace.ico` 与 `keytrace.icns` 也由同一像素网格导出，不包含任何外部图片素材。
- **字体**：界面字体为 **Fusion Pixel 12px Proportional（zh-Hans）**（SIL OFL 1.1，Copyright (c) 2022 TakWolf，版本 2026.11.10，来源 <https://github.com/TakWolf/fusion-pixel-font>），以 5.1 MB OTF 形式嵌入 `KeyTrace` 程序集资源；原始许可证 `OFL.txt` 位于 `src/KeyTrace/Assets/Fonts/`，上游 ark-pixel / cubic-11 / galmuri 许可证位于 `src/KeyTrace/Assets/Fonts/LICENSES/`，构建与发布时复制到输出目录 `LICENSES/`（macOS `.app` 内位于 `Contents/Resources/LICENSES/`）。
- **图形**：像素柱状图 / 折线图 / 环形图 / Sparkline、键盘热力图、鼠标示意图、像素桌面背景与托盘菜单等全部由 AwAUI 绘图表面与自绘像素组件实时绘制；未使用外部音乐、视频或其他第三方素材。

## AI 工具声明

按赛事规则要求注明：本项目使用的 AI 工具为 **Qoder**（QoderCN 桌面端 AI 编程助手）。活动期间的需求拆解、核心 UI 与业务代码编写、自动化测试补充、问题排查与文档整理均由作者与 Qoder 协作完成。
