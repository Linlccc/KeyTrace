# KeyTraceNext

基于 **AwAUI + AwA.Arc + .NET 11 + C# 14** 的键盘 / 鼠标使用统计桌面工具，参考 KeyTrace 的功能定位，但在统计维度、交互细节与界面设计上做了全面升级。

## 界面实现（AwA.Arc）

整个界面直接基于 [AwA.Arc](https://awaui.com/arc) 构建：

- **Arc 主题**：使用 `ArcTheme` + `ArcAccentPreset.Violet` 语义 token（浅色 / 深色自动切换），字体使用 Arc 的 Geist 字体栈（`UseArcFonts()`）。
- **Arc 组件**：导航按钮、`Card`、`MetricCard`、`Badge`、`Button`、`Switch`、`Input`、`SearchField`、`DatePicker`、`SegmentedControl`、`ChipGroup`、`Alert`、`EmptyState` 等；数据可视化使用 Arc Charts 的 `BarChart` / `LineChart` / `DonutChart`。
- **Tailwind v4 样式管线**：`Styles/app.css` 通过 `@theme inline` 把 `--arc-*` 语义色映射为 Tailwind 工具类（`bg-surface`、`text-muted`、`border-border-subtle`、`rounded-panel`、`shadow-resting` 等），并补充键盘热力图 / 键帽等局部样式。项目文件里通过 `AwAUITailwindStylesheet` + `AwAUITailwindSource` + `AdditionalFiles ... AwAUITailwind="Source"` 把 `.awaui` 标记和 C# 代码中的类名一起编译进 `KeyTraceTailwind` 样式表，因此标记里的任意值写法（如 `w-[236px]`、`grid-cols-4`）都能生效。
- **视觉设计（Aurora Glass）**：整窗采用极光光晕背景与玻璃质感层次——侧边栏、顶栏、页面标题强调条、紫粉渐变 Hero 实时面板（含玻璃统计块、点阵纹理、光球装饰、暂停 / 异常态降级）、带彩色光晕与悬停抬升的指标卡、彩色图标瓷砖、渐变进度条与银 / 金 / 铜排名徽章；键盘页提供键帽光泽与立体底座，组合键以键帽胶囊呈现；设置页提供浅色 / 深色 / 跟随系统三张可视化主题预览卡；托盘菜单同样采用极光 Hero 与玻璃质感；浅色 / 深色各有一套 token 覆盖，随主题整体切换。
- **图表**：柱状图展示分时 / 每日按键与点击趋势，折线图展示每日移动距离趋势，环形图展示点击构成；指标卡内嵌 `Sparkline` 迷你趋势图（按键 / 点击 / 滚轮 / 移动各配独立色调，带入场绘制与悬浮提示，单日范围下滚轮改为上下方向对比条、移动改为足球场折算），均嵌入 Arc `Card`，长周期（>14 天）自动改用「日」标签避免类目标签被截断。

## 功能特性

- **全局输入记录**：通过 SharpHook 全局钩子后台记录按键、鼠标点击（左 / 右 / 中 / 侧键 1 / 侧键 2）、垂直与横向滚轮、鼠标移动距离，事件持久化到本地 SQLite。
- **总览**：实时计数条（今日按键 / 点击 / 滚轮 / 移动距离，秒级刷新）、核心指标卡（含与上一周期的环比变化）、分时活跃柱状图、数据洞察（活跃时长、连续活跃天数、最近一次输入、高峰时段、最常用按键、最活跃日期）、常用按键排行、多日范围下的每日趋势图、鼠标点击构成。
- **活跃时长口径**：基于分钟级活跃记录，连续 N 分钟无输入视为空闲（阈值可在设置中调整），两端会话合并计算。
- **键盘热力图**：完整 104 键布局（功能键区 + 主键区 + 编辑区 + 数字小键盘），按按下次数相对最高频按键分级着色；实时监听按键状态，物理按下时对应键帽同步点亮；点击任意键帽查看单键详情（次数、占比、每活跃分钟频率、使用排名）；多日范围展示组合键排行（Ctrl / Alt / Shift / Win 组合）。
- **鼠标分析**：交互式鼠标热力图（左键 / 右键 / 中键 / 侧键 1 / 侧键 2 按点击次数相对最高频按键分级着色，实时点击时对应区域同步点亮，点击任意按键区域查看点击次数、占比、每活跃分钟频率与使用排名等详情）；按键点击分布（堆叠条 + 明细列表）、左右键占比、滚轮上下方向对比（配色与每日趋势图一致）与净滚动结论、横向滚轮统计、每日滚轮与移动趋势图、按小时的点击时段分布与峰值提示，并标注移动距离的统计口径。
- **输入记录**：服务端分页的事件流（可翻页 / 跳页），支持按 键盘 / 鼠标 / 滚轮 筛选、按关键词或按键码搜索、点击「定位」跳转到指定时间点，鼠标与滚轮事件显示坐标。
- **数据导出与备份**：
  - 导出统计报表（汇总 CSV，带 UTF-8 BOM 便于 Excel 打开；完整 JSON，含区间、汇总、环比、按键 / 鼠标 / 组合键分布与逐时逐日趋势）；
  - 导出原始事件明细 CSV（遵循当前筛选与时间锚点）；
  - 一键备份 / 恢复 SQLite 数据库（备份为单文件，恢复旧版备份时自动重建汇总表）。
- **时间范围**：今天、昨天、近 7 天、近 30 天、本月、自定义起止日期；跨页面共享，自定义范围显示日期选择器。
- **主题**：跟随系统 / 浅色 / 深色 三档，在设置页以可视化预览卡片选择，实时切换；侧边栏、滚动条与原生标题栏随主题整体切换。
- **设置**：开机自启动、静默启动、关闭窗口最小化到托盘、暂停 / 继续记录、全局快捷键录制（支持重新录制 / 恢复默认 / 禁用，并显示注册状态）、分别开关键盘与鼠标记录、空闲判定阈值（1–120 分钟）、数据保留时长（30 / 90 / 180 / 365 天 / 永久，到期自动清理并回收磁盘空间）、排除应用（命中时自动暂停记录，支持手动添加或捕获前台应用，附提权窗口 UIPI 限制说明）、数据目录打开、本地数据概况、两步确认清空全部记录。
- **健壮性**：钩子异常退出自动重启；系统锁屏 / 睡眠自动暂停并在恢复后继续；托盘图标随记录状态变色（记录中 / 已暂停 / 异常），左键单击在系统双击判定间隔后唤出与主界面同风格的自绘托盘菜单（不干扰双击），双击打开主面板——极光 Hero 展示记录状态、时钟与今日按键 / 点击 / 滚轮汇总，操作行提供打开主面板、设置、暂停 / 继续记录（附当前快捷键键帽）、打开数据目录与退出，GPU 渲染下为带圆角投影的透明窗口，软件渲染或透明不可用时自动回退为不透明窗口；弹窗会主动激活到前台，点击其他位置或失焦自动关闭（前台激活被系统拒绝时轮询菜单外部鼠标点击兜底关闭）；单实例运行，重复启动唤起已有窗口。
- **其他**：图标全部以代码超采样光栅化生成，无图片资源依赖。

## 测试

`tests/KeyTraceNext.Tests` 使用 xUnit 覆盖核心逻辑（范围计算、快捷键解析与格式化、偏好持久化、实时状态、SQLite 存储与分页 / 备份恢复 / 清理、导出 CSV / JSON、旧库回溯等）：

```powershell
dotnet test tests/KeyTraceNext.Tests/KeyTraceNext.Tests.csproj -c Debug
```

> 注意需使用 Debug 配置运行测试（Release 配置启用了 NativeAOT 发布属性）。

## 项目结构

```
KeyTraceNext/
├─ KeyTraceNext.slnx
├─ Directory.Build.props          # net11.0 / LangVersion latest / Nullable enable
├─ global.json                    # SDK 11.0.100
├─ src/KeyTraceNext/
│  ├─ Program.cs / App.cs         # 入口与 AwAUI 应用生命周期
│  ├─ Models/                     # 统计模型、偏好、时间范围
│  ├─ Native/                     # 键位目录、矢量图标、应用/托盘图标光栅化、原生托盘宿主、权限检查
│  ├─ Services/                   # 记录服务、SQLite 存储、实时状态、托盘服务与菜单宿主、自启动、组合根
│  ├─ Styles/app.css              # 全局设计系统（含深色主题）
│  └─ Views/                      # *.awaui 标记页面 + code-behind
├─ tests/KeyTraceNext.Tests/      # xUnit 自动化测试
└─ tools/KeyTraceNext.Preview/    # 无头渲染工具：把任意页面渲染为 PNG
```

## 运行

```powershell
dotnet run --project src/KeyTraceNext
```

可选启动参数：

| 参数 | 说明 |
| --- | --- |
| `--software` | 强制使用软件渲染后端（默认优先 GPU） |
| `--devtools` | 启动时打开 AwAUI DevTools 面板 |
| `--autostart` | 开机自启动调用；配合设置中的「静默启动」只驻留托盘 |

数据存储位置：`%LocalAppData%\KeyTraceNext`（SQLite 数据库、日志、偏好设置）。

## 无头预览

`tools/KeyTraceNext.Preview` 使用 AwAUI.Headless 将页面离线渲染为 PNG，便于视觉回归与截图：

```powershell
dotnet run --project tools/KeyTraceNext.Preview -- --page dashboard --theme light --out preview/dashboard-light.png
```

| 参数 | 默认 | 说明 |
| --- | --- | --- |
| `--page` | `dashboard` | `dashboard` / `keyboard` / `mouse` / `history` / `settings` / `tray`（自绘托盘菜单，叠放在模拟桌面与任务栏上） |
| `--theme` | `light` | `light` / `dark` |
| `--range` | `today` | `today` / `yesterday` / `7d` / `30d` / `month` / `custom` |
| `--width` / `--height` | `1280` / `830` | 窗口尺寸（`tray` 默认 `720` / `560`） |
| `--frames` | `48` | 渲染帧数 |
| `--out` | `{page}-{theme}.png` | 输出路径 |
| `--empty` | - | 使用空数据源展示空状态 |
| `--paused` | - | 以暂停状态渲染 |
| `--opaque` | - | 托盘菜单以不透明回退模式渲染（直角贴边、无投影边距） |
| `--switch-theme` | - | 渲染中途切换到相反主题，验证运行时主题切换 |

## 发布

Release 配置默认启用 NativeAOT，发布产物为原生可执行文件（目标机器无需安装 .NET 运行时）：

```powershell
dotnet publish src/KeyTraceNext -c Release -r win-x64 -o artifacts/KeyTraceNext-1.0.0-win-x64
```

产物约 22 MB：`KeyTraceNext.exe`（NativeAOT 编译，约 18.5 MB）、`e_sqlite3.dll`、`uiohook.dll`，三个文件放在同一目录即可运行。

- 进一步压缩体积：追加 `-p:SizeOptimized=true`（启用 InvariantGlobalization 并裁剪 DevTools / 诊断功能）。
- 发布托管版本：追加 `-p:PublishAot=false`。
