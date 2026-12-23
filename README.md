<p align="center">
  <img src="docs/logo/logo.svg" width="112" height="112" alt="KeyTrace logo" />
</p>

<h1 align="center">KeyTrace · 键鼠使用统计</h1>

<p align="center">基于 <strong>AwAUI + AwA.Arc + .NET 11 + C# 14</strong> 构建的键盘 / 鼠标使用统计桌面工具 · <strong>AwAUI 24 小时 AI 造物赛</strong>参赛作品 <code>#AwAUI24H</code></p>

KeyTrace 在后台通过全局输入钩子静默记录每一次按键、鼠标点击、滚轮与指针移动，数据只保存在本机 SQLite 中；界面全部由 AwAUI + AwA.Arc 实现，采用「记录仪 / 输入账本」式的视觉语言——暖档案纸底、墨色仪器外壳与单一信号蓝，方正硬朗的几何与等宽读数贯穿浅色 / 深色双主题，把分时活跃趋势、104 键键盘热力图、交互式鼠标热力图、输入事件流与数据洞察整合在同一个桌面应用里，帮助你了解自己的输入习惯与工作节奏。

## 界面截图

> 以下截图由项目自带的无头渲染工具 `tools/KeyTrace.Preview` 对真实界面实际渲染生成（用法见「无头预览」）。

| 界面 | 浅色 | 深色 |
| --- | --- | --- |
| 总览 | ![总览 · 浅色](docs/screenshots/dashboard-light.png) | ![总览 · 深色](docs/screenshots/dashboard-dark.png) |
| 键盘热力图 | ![键盘热力图 · 浅色](docs/screenshots/keyboard-light.png) | ![键盘热力图 · 深色](docs/screenshots/keyboard-dark.png) |
| 鼠标分析 | ![鼠标分析 · 浅色](docs/screenshots/mouse-light.png) | ![鼠标分析 · 深色](docs/screenshots/mouse-dark.png) |
| 输入记录 | ![输入记录 · 浅色](docs/screenshots/history-light.png) | ![输入记录 · 深色](docs/screenshots/history-dark.png) |
| 设置 | ![设置 · 浅色](docs/screenshots/settings-light.png) | ![设置 · 深色](docs/screenshots/settings-dark.png) |
| 托盘菜单 | ![托盘菜单 · 浅色](docs/screenshots/tray-light.png) | ![托盘菜单 · 深色](docs/screenshots/tray-dark.png) |

## 界面实现（AwA.Arc）

整个界面直接基于 [AwA.Arc](https://awaui.com/arc) 构建：

- **Arc 主题**：使用 `ArcTheme` + `ArcAccentPreset.Blue` 语义 token（浅色 / 深色自动切换），并在 `.kt-shell` 覆盖纸色 / 墨色底色、文字、边框、方正圆角（控件 4px、面板 6px）与图表系列色；字体使用 Arc 的 Geist 字体栈（`UseArcFonts()`）。
- **Arc 组件**：`Card`、`Button`、`Switch`、`Input`、`SearchField`、`DatePicker`、`ChipGroup`、`Alert`、`EmptyState` 等；索引侧栏、页签顶栏、墨色实时读数条、账本式指标卡（`StatCard`）与状态标签（`KtTags`）为项目自绘；数据可视化使用 Arc Charts 的 `BarChart` / `LineChart` / `DonutChart` 与 `Sparkline`。
- **Tailwind v4 样式管线**：`Styles/app.css` 通过 `@theme inline` 把 `--arc-*` 语义色映射为 Tailwind 工具类（`bg-surface`、`text-muted`、`border-border-subtle`、`rounded-panel`、`rounded-control` 等），并补充键盘热力图 / 键帽等局部样式。项目文件里通过 `AwAUITailwindStylesheet` + `AwAUITailwindSource` + `AdditionalFiles ... AwAUITailwind="Source"` 把 `.awaui` 标记和 C# 代码中的类名一起编译进 `KeyTraceTailwind` 样式表，因此标记里的任意值写法（如 `w-[236px]`、`grid-cols-4`）都能生效。
- **视觉设计**：以「记录仪 / 输入账本（Input Ledger）」为概念——暖档案纸底 + 墨色仪器外壳（侧栏、实时读数条、托盘头部）+ 单一信号蓝；扁平、细边框、几乎去阴影，圆角压缩为方正几何（控件 4px、面板 6px、图标砖 3px、标签 2px），颜色只用于强调操作与表达状态（绿 / 琥珀 / 红），不使用渐变、光晕或毛玻璃装饰。侧栏为墨色索引面板，导航以编号 `01`–`05` 索引当前页面并在激活项左侧亮起蓝色刻度；顶栏用编号页签（`01`–`05`）与等宽 sheet code 标明当前页，时间范围切换为反色方块分段控件；「今日实时」为墨色读数条，含方形状态指示、等宽时钟与四格读数（竖分隔线 + 大号等宽数字；暂停 / 异常时左侧状态色条并切换状态标签）；指标卡为自绘账本式卡片（编号 + 标签 + 方框图标、大号读数、涨跌标签、页脚迷你图 / 对比条）；事件流为账本式行列表（序号、等宽时间、方框图标、标题、详情与悬停「定位」标签）；键盘 / 鼠标页采用扁平键帽与实心蓝键帽预览、方形热力色标；设置页提供浅色 / 深色 / 跟随系统三张同步为墨色侧栏 + 墨色读数条的缩略主题预览卡；托盘菜单与主界面共用同一套墨色头部与方正几何；浅色 / 深色各有一套 token 覆盖，随主题整体切换。
- **图表**：柱状图展示分时 / 每日按键与点击趋势（信号蓝 + 暖石中性色两个系列），折线图展示每日移动距离趋势，环形图以蓝 / 暖石灰阶展示点击构成；指标卡内嵌 `Sparkline` 迷你趋势图（统一使用强调色，带入场绘制与悬浮提示，单日范围下滚轮改为上下方向对比条、移动改为足球场折算），均嵌入 Arc `Card`，长周期（>14 天）自动改用「日」标签避免类目标签被截断。

## 功能特性

- **全局输入记录**：通过 SharpHook 全局钩子后台记录按键、鼠标点击（左 / 右 / 中 / 侧键 1 / 侧键 2）、垂直与横向滚轮、鼠标移动距离，事件持久化到本地 SQLite。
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
- **主题**：跟随系统 / 浅色 / 深色 三档，在设置页以可视化预览卡片选择，实时切换；侧边栏、滚动条与原生标题栏随主题整体切换。
- **设置**：开机自启动、静默启动、关闭窗口最小化到托盘、暂停 / 继续记录、全局快捷键录制（支持重新录制 / 恢复默认 / 禁用，并显示注册状态，区分平台不支持 / 按键不支持 / 配置无效 / 被占用）、分别开关键盘与鼠标记录、空闲判定阈值（1–120 分钟）、数据保留时长（30 / 90 / 180 / 365 天 / 永久，到期自动清理并回收磁盘空间）、排除应用（仅 Windows：命中时自动暂停记录，支持手动添加或捕获前台应用，附提权窗口 UIPI 限制说明）、macOS 辅助功能权限卡片（打开系统设置 / 重新检测权限）、数据目录打开（AwAUI `Launcher`，不可用时回退系统 Shell）、本地数据概况、两步确认清空全部记录。
- **健壮性**：钩子异常退出自动重启；系统锁屏 / 睡眠自动暂停并在恢复后继续（目前仅 Windows）；macOS 非静默启动时弹出“辅助功能”授权提示，未授权时持续检测并在授权后自动开始记录，可在设置页打开系统设置或重新检测；Linux 钩子启动失败时提示检查 `/dev/input` 与 `/dev/uinput` 权限或改用 X11 会话，并记录实际加载的钩子后端，Wayland 下通过相对移动事件统计指针距离；托盘图标随记录状态变色（记录中 / 已暂停 / 异常），单击（左键）直接唤出与主界面同风格的自绘托盘菜单，不再有双击行为——头部面板展示记录状态、时钟与今日按键 / 点击 / 滚轮汇总，操作行提供打开主面板、设置、暂停 / 继续记录（附当前快捷键键帽）、打开数据目录与退出，GPU 渲染下为带圆角投影的透明窗口，软件渲染或透明不可用时自动回退为不透明窗口；弹窗位置由 AwAUI `Screens` 工作区计算（Windows / Linux 贴近主显示器右下角，macOS 贴近主显示器右上角），经 AwAUI `Window.Activate()` 激活到前台，点击其他位置或失焦（`Deactivated`）自动关闭；单实例运行，重复启动唤起已有窗口（无托盘环境也可借此重新呼出主窗口）。
- **其他**：图标全部以代码超采样光栅化生成，无图片资源依赖。

## 运行步骤

### 环境要求

- **.NET SDK 11.0.100**（`global.json` 已固定 `11.0.100` 并设置 `rollForward: latestFeature`，更新的 11.0.x 功能带亦可直接使用）
- **Windows 10 / 11 x64**（本项目在 Windows 11 x64 上开发与验证）、**macOS 12+（x64 / arm64）**、**Linux x64 / arm64**；工程按目标 RID 条件引用 AwAUI `Desktop.Windows` / `Desktop.macOS` / `Desktop.Linux` 桌面后端，SharpHook 与 AwAUI 本身均为跨平台库
  - **跨平台实现**：托盘单击菜单与托盘定位（AwAUI `Screens`）、屏幕与指针板块的显示器枚举（AwAUI `Screens`，Windows / macOS / X11 分别读取显示器布局与缩放）、弹窗激活（`Window.Activate()`）与失焦关闭（`Deactivated`）、原生标题栏深浅色（`Window.Theme`）、系统深浅色偏好监听（`IAppearancePreference`，X11 / Wayland 经平台服务接入，Windows / macOS 在窗口挂载时提前接入，避免非 Windows 首屏浅色闪烁）、数据目录打开（AwAUI `Launcher`，不可用时回退系统 Shell）、全局快捷键（`GlobalHotKeyService`）、开机自启动（AutoLaunch：Windows 注册表 Run 项 / macOS LaunchAgent / Linux XDG autostart）均走 AwAUI / 跨平台库能力，不依赖项目内 P/Invoke
  - **macOS**：输入监听需要授予「辅助功能」权限。非静默启动时通过 SharpHook `UioHookProvider.IsAxApiEnabled(true)` 弹出系统授权提示；未授权时状态为“缺少权限”，看门狗每 2 秒检测并在授权后自动启动钩子，设置页提供“打开系统设置”与“重新检测权限”。快捷键主键范围按 macOS 过滤（不支持 F13–F24 / Insert / PrintScreen / Pause，注册失败时区分按键不支持 / 配置无效 / 被占用），界面与快捷键修饰键显示为 Option / Cmd。发布包为托管自包含，首次运行若被 Gatekeeper 拦截可对解压目录执行 `xattr -dr com.apple.quarantine <目录>`；AutoLaunch 1.0.1 生成 LaunchAgent plist 时未对路径做 XML 转义，请将程序放在不含 `&` / `<` 等字符的路径下
  - **Linux**：X11 会话使用 XRecord 后端；Wayland 会话使用 SharpHook 的 libinput / uinput 后端，需要当前用户可访问 `/dev/input` 与 `/dev/uinput`（加入 `input` 组并配置 udev 规则），否则启动失败时界面会提示并周期性重试，日志会记录请求与实际加载的后端。Wayland 指针移动通过相对移动事件统计，点击 / 滚轮事件的坐标可能为 (0,0)（不影响计数与移动距离），且系统不提供全局指针绝对坐标，鼠标页「屏幕与指针」板块仅展示显示器布局。托盘基于 StatusNotifierItem，GNOME 需安装 AppIndicator 扩展；无托盘图标时关闭主窗口将退出应用，重新启动会通过单实例机制唤起已有实例的主窗口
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

不想安装 .NET SDK 时，可解压「发布」一节生成的 Windows / macOS / Linux 独立包直接运行（Windows 为 NativeAOT 单文件可执行程序，macOS / Linux 为托管自包含包，均无需预装 .NET 运行时）。

## 测试

`tests/KeyTrace.Tests` 使用 xUnit 覆盖核心逻辑（范围计算、快捷键解析与格式化 / 失败原因 / macOS 按键过滤、偏好持久化、实时状态、指针移动距离换算、显示器布局映射与指针定位、SQLite 存储与分页 / 备份恢复 / 清理、导出 CSV / JSON、旧库回溯等，共 165 个用例）：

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
├─ docs/logo/                     # 品牌 Logo：矢量母版 logo.svg 与 PNG 导出
├─ docs/screenshots/              # README 界面截图
├─ src/KeyTrace/
│  ├─ Program.cs / App.cs         # 入口与 AwAUI 应用生命周期
│  ├─ Models/                     # 统计模型、偏好、时间范围
│  ├─ Native/                     # 键位目录、矢量图标、应用/托盘图标光栅化、原生托盘宿主、权限检查
│  ├─ Services/                   # 记录服务、SQLite 存储、实时状态、托盘服务与菜单宿主、自启动、组合根
│  ├─ Styles/app.css              # 全局设计系统（含深色主题）
│  └─ Views/                      # *.awaui 标记页面 + code-behind
├─ tests/KeyTrace.Tests/          # xUnit 自动化测试
└─ tools/KeyTrace.Preview/        # 无头渲染工具：把任意页面渲染为 PNG
```

## 无头预览

`tools/KeyTrace.Preview` 使用 AwAUI.Headless 将页面离线渲染为 PNG，便于视觉回归与生成截图：

```powershell
dotnet run --project tools/KeyTrace.Preview -- --page dashboard --theme light --out preview/dashboard-light.png
```

`--page logo` 不走界面渲染，而是直接调用生产渲染器 `AppIconFactory` 导出品牌图标（任意尺寸、支持状态与角标）：

```powershell
dotnet run --project tools/KeyTrace.Preview -- --page logo --size 512 --out docs/logo/logo.png
```

| 参数 | 默认 | 说明 |
| --- | --- | --- |
| `--page` | `dashboard` | `dashboard` / `keyboard` / `mouse` / `history` / `settings` / `tray`（自绘托盘菜单，叠放在模拟桌面与任务栏上）/ `logo`（导出品牌图标） |
| `--theme` | `light` | `light` / `dark` |
| `--range` | `today` | `today` / `yesterday` / `7d` / `30d` / `month` / `custom` |
| `--width` / `--height` | `1280` / `830` | 窗口尺寸（`tray` 默认 `720` / `560`） |
| `--frames` | `48` | 渲染帧数 |
| `--out` | `{page}-{theme}.png` | 输出路径 |
| `--empty` | - | 使用空数据源展示空状态 |
| `--paused` | - | 以暂停状态渲染 |
| `--no-permission` | - | 以缺少辅助功能权限状态渲染（展示权限提示与设置页权限卡片） |
| `--opaque` | - | 托盘菜单以不透明回退模式渲染（直角贴边、无投影边距） |
| `--switch-theme` | - | 渲染中途切换到相反主题，验证运行时主题切换 |
| `--size` | `512` | `logo` 模式输出尺寸（16–1024） |
| `--state` | `active` | `logo` 模式状态配色：`active` / `paused` / `warning` |
| `--badge` | - | `logo` 模式附加托盘状态角标（记录中 / 已暂停 / 异常） |

## 发布

Release 配置默认启用 NativeAOT。Windows 上可直接发布 NativeAOT 原生可执行文件（目标机器无需安装 .NET 运行时），macOS / Linux 包已在 Windows 上通过托管自包含方式生成（含 .NET 运行时，同样无需预装；如在目标系统上本地发布，也可去掉 `-p:PublishAot=false` 使用目标平台工具链生成 NativeAOT）。

**Windows x64（NativeAOT）**

```powershell
dotnet publish src/KeyTrace -c Release -r win-x64 -o artifacts/KeyTrace-1.0.0-win-x64
```

产物约 20 MB：`KeyTrace.exe`（NativeAOT 编译，约 17 MB）、`e_sqlite3.dll`、`uiohook.dll`，三个文件放在同一目录即可运行；压缩包为 `artifacts/KeyTrace-1.0.0-win-x64.zip`（约 8.4 MB）。

**macOS / Linux（托管自包含，目标机器无需安装 .NET）**

```powershell
dotnet publish src/KeyTrace -c Release -r linux-x64 -p:PublishAot=false --self-contained true -o artifacts/KeyTrace-1.0.0-linux-x64
dotnet publish src/KeyTrace -c Release -r linux-arm64 -p:PublishAot=false --self-contained true -o artifacts/KeyTrace-1.0.0-linux-arm64
dotnet publish src/KeyTrace -c Release -r osx-x64 -p:PublishAot=false --self-contained true -o artifacts/KeyTrace-1.0.0-osx-x64
dotnet publish src/KeyTrace -c Release -r osx-arm64 -p:PublishAot=false --self-contained true -o artifacts/KeyTrace-1.0.0-osx-arm64
```

每个目录约 100 MB / 245（macOS 239）个文件，包含对应平台的 .NET 运行时、`KeyTrace` 启动器与原生库（Linux：`libe_sqlite3.so`、`libuiohook*.so`（x11 / xrecord / wayland）；macOS：`libe_sqlite3.dylib`、`libuiohook.dylib`；按 RID 引用对应的 `AwAUI.Desktop.*` 后端）。归档为 `artifacts/KeyTrace-1.0.0-<rid>.tar.gz`（约 40 MB），已保留可执行权限：

```bash
tar -xzf KeyTrace-1.0.0-linux-x64.tar.gz
chmod +x KeyTrace-1.0.0-linux-x64/KeyTrace        # 若通过不保留权限的方式传输
./KeyTrace-1.0.0-linux-x64/KeyTrace
```

macOS 首次打开若被 Gatekeeper 拦截，执行 `xattr -dr com.apple.quarantine KeyTrace-1.0.0-osx-arm64` 后再运行 `KeyTrace-1.0.0-osx-arm64/KeyTrace`，并在“系统设置 → 隐私与安全性 → 辅助功能”中允许 KeyTrace；Linux 使用 Wayland 后端时需按上文配置 `/dev/input` 与 `/dev/uinput` 访问权限。

- 进一步压缩体积：追加 `-p:SizeOptimized=true`（启用 InvariantGlobalization / InvariantTimezone、移除堆栈符号等体积预设）。
- 发布托管版本（任意平台）：追加 `-p:PublishAot=false --self-contained true`。
- 当前 `artifacts/`（已加入 `.gitignore`，不随仓库提交）包含：`KeyTrace-1.0.0-win-x64.zip`、`KeyTrace-1.0.0-linux-x64.tar.gz`、`KeyTrace-1.0.0-linux-arm64.tar.gz`、`KeyTrace-1.0.0-osx-x64.tar.gz`、`KeyTrace-1.0.0-osx-arm64.tar.gz`。

## 品牌 Logo

<p align="left">
  <img src="docs/logo/logo.png" width="96" height="96" alt="KeyTrace logo 512" />
  <img src="docs/logo/logo-256.png" width="56" height="56" alt="KeyTrace logo 256" />
</p>

- **设计概念（Key + Trace）**：圆角「键帽」蓝色底板承载一枚白色 K 形轨迹徽标。底板为扁平纯色 `#0562EF`，底边压一条 `#0452CC` 暗部呼应键帽底沿；徽标由竖干与一条连续折线右臂构成 K（圆头描边），右下端点是一枚「白环蓝芯」的轨迹节点——寓意每一次按键与点击都被连成一条可回看的轨迹。
- **应用位置**：
  - 应用图标 / 任务栏图标：`AppIconFactory` 以解析式 SDF 直接光栅化（任意尺寸无损导出，不依赖图片资源）；
  - 系统托盘图标：徽标略缩小并向左上让位，右下角叠加状态角标；记录中（蓝色 + 绿点）、已暂停（冷灰 + 琥珀）、异常（深琥珀 + 红点）三套配色，轨迹节点芯色随状态呼应；
  - 侧边栏、托盘菜单与设置页「关于 KeyTrace」的品牌砖：`AppIcons.LogoMark` 矢量内联图标（K 形轨迹 + 实心轨迹节点，随品牌砖前景色着色），随主题与尺寸缩放保持锐利。
- **资源文件**：矢量母版 `docs/logo/logo.svg`（64×64 设计坐标，默认按 512 导出）；`docs/logo/logo.png`（512×512）与 `docs/logo/logo-256.png`（256×256）由 `tools/KeyTrace.Preview --page logo` 从生产渲染器直接生成，与程序内图标像素级一致。

## 第三方库声明

本项目引用的第三方库如下（均为通过 NuGet 引入的开源库，仅作功能依赖，未修改其源码）：

| 名称 | 版本 | 用途 | 许可证 / 来源 |
| --- | --- | --- | --- |
| AwAUI（元包）及同系列 `AwAUI.Markup`、`AwAUI.DevTools`（仅 Debug 构建引用）、`AwAUI.Headless`、`AwAUI.Imaging`、`AwAUI.Tailwind` | 0.3.10 | 跨平台 UI 引擎、`.awaui` 组件编译、自绘渲染（GPU / 软件）、无头渲染、Tailwind v4 样式编译、DevTools | AwAUI 官方包，作者 AwAUI，仓库 <https://github.com/AwAUI/AwAUI>（NuGet 包未声明 license 字段） |
| `AwAUI.Desktop.Windows` / `AwAUI.Desktop.macOS` / `AwAUI.Desktop.Linux` | 0.3.10 | 按目标平台条件引用的 AwAUI 桌面窗口后端与渲染器 | 同上 |
| AwA.Arc（`AwAUI.Arc`） | 0.3.4 | Arc 设计系统组件、主题 token、Arc Charts 图表 | MIT，<https://github.com/AwAUI/AwA.Arc> |
| `AwAUI.Arc.Fonts` | 0.3.4 | 内置 Geist / Geist Mono 字体及字体注册（字体本体为 SIL OFL 1.1，Vercel） | MIT，<https://github.com/AwAUI/AwA.Arc> |
| `SharpHook.Reactive` | 8.0.3 | 跨平台全局键盘 / 鼠标钩子（运行时随包分发各平台 libuiohook 原生库：`uiohook.dll`、`libuiohook.dylib`、Linux `libuiohook*.so`） | MIT，Tolik Pylypchuk，<https://sharphook.tolik.io/> |
| `AutoLaunch` | 1.0.1 | 跨平台开机自启动（Windows 注册表 Run 项 / macOS LaunchAgent / Linux XDG autostart） | MIT，Linlccc，<https://github.com/Linlccc/AutoLaunch> |
| `Microsoft.Data.Sqlite` | 11.0.1 | 本地 SQLite 存储（运行时随包分发 `e_sqlite3.dll` / `libe_sqlite3.so` / `libe_sqlite3.dylib`，SQLite 本体为 Public Domain） | MIT，Microsoft |
| `xunit` / `xunit.runner.visualstudio` | 2.9.3 / 4.0.2 | 单元测试框架与运行器（仅测试工程） | Apache-2.0 |
| `Microsoft.NET.Test.Sdk` | 18.13.0 | 测试宿主（仅测试工程） | MIT，Microsoft |
| Lucide 图标路径（内联于 `AppIcons.cs`） | - | 界面内的线性功能图标（键盘、鼠标、设置、日历等，24×24 描边路径） | ISC License，<https://lucide.dev> |

## 素材与字体说明

- **图标与 Logo**：应用图标、托盘图标与品牌 Logo（键帽蓝色扁平底板 + K 形轨迹徽标）由 `src/KeyTrace/Native/IconFactory.cs` 解析式 SDF 直接光栅化生成，任意尺寸实时渲染；界面内的功能图标为内联 SVG 路径（`src/KeyTrace/Native/AppIcons.cs`，Lucide 风格）；仓库不包含任何外部位图素材作为运行依赖。
- **字体**：界面字体为 AwA.Arc 自带的 Geist / Geist Mono（SIL OFL 1.1，Vercel），通过 `AwAUI.Arc.Fonts` 包引入。
- **图形**：图表、键盘热力图、鼠标示意图、托盘菜单背景等全部由 AwAUI / AwA.Arc 实时绘制；未使用外部音乐、视频或其他第三方素材。

## AI 工具声明

按赛事规则要求注明：本项目使用的 AI 工具为 **Qoder**（QoderCN 桌面端 AI 编程助手）。活动期间的需求拆解、核心 UI 与业务代码编写、自动化测试补充、问题排查与文档整理均由作者与 Qoder 协作完成。
