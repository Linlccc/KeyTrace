<p align="center">
  <img src="docs/logo/logo.svg" width="112" height="112" alt="KeyTrace logo" />
</p>

<h1 align="center">KeyTrace · 键鼠使用统计</h1>

<p align="center">基于 <strong>AwAUI + .NET 11 + C# 15</strong> 的像素 RPG 风键盘 / 鼠标使用统计桌面工具，支持 Windows、macOS 与 Linux</p>

KeyTrace 在后台记录按键、点击、滚轮与指针移动，生成趋势、热力图与排行；每次输入都会攻击怪物、积累经验，并推进等级、每日任务与成就。数据只保存在本机 SQLite 数据库中，不联网、不上传；只记录按下了哪个键，不记录输入的文本、窗口标题或屏幕内容。

## 界面截图

| 界面 | 浅色 | 深色 |
| --- | --- | --- |
| 战斗 | ![战斗 · 浅色](docs/screenshots/live-light.png) | ![战斗 · 深色](docs/screenshots/live-dark.png) |
| 角色 | ![角色 · 浅色](docs/screenshots/hero-light.png) | ![角色 · 深色](docs/screenshots/hero-dark.png) |
| 战报 | ![战报 · 浅色](docs/screenshots/dashboard-light.png) | ![战报 · 深色](docs/screenshots/dashboard-dark.png) |
| 键盘 | ![键盘 · 浅色](docs/screenshots/keyboard-light.png) | ![键盘 · 深色](docs/screenshots/keyboard-dark.png) |
| 鼠标 | ![鼠标 · 浅色](docs/screenshots/mouse-light.png) | ![鼠标 · 深色](docs/screenshots/mouse-dark.png) |
| 日志 | ![日志 · 浅色](docs/screenshots/history-light.png) | ![日志 · 深色](docs/screenshots/history-dark.png) |
| 设置 | ![设置 · 浅色](docs/screenshots/settings-light.png) | ![设置 · 深色](docs/screenshots/settings-dark.png) |
| 托盘菜单 | ![托盘菜单 · 浅色](docs/screenshots/tray-light.png) | ![托盘菜单 · 深色](docs/screenshots/tray-dark.png) |

## 功能

- **战斗**：真实输入即攻击，带连击、伤害数字与首领；同屏实时点亮 104 键键盘与鼠标，并显示最近输入和多显示器指针位置。
- **角色**：等级、称号、五项属性、每天更换的三个任务与 24 个成就，全部由输入统计推算。
- **战报**：按键 / 点击 / 滚轮 / 移动距离及环比、分时与每日趋势、活跃时长、连续活跃天数、常用按键；卡片、排行与每日柱子都可点击，跳到对应详情。
- **键盘**：按使用频率着色，点击键帽查看单键详情，附按键与组合键排行。
- **鼠标**：各按键点击分布、滚轮方向、移动距离与点击时段。
- **日志**：分页浏览原始事件，可按类型筛选、搜索按键、定位到指定时间。
- **时间范围**：今天、昨天、近 7 天、近 30 天、本月或自定义日期。
- **导出与备份**：汇总 CSV、完整 JSON、原始事件 CSV，以及数据库备份 / 恢复。
- **后台运行**：托盘菜单（战况、今日数据、任务与页面入口）、开机自启动、静默启动、全局快捷键暂停 / 继续、数据保留时长、排除指定应用（仅 Windows）。
- **主题与动效**：浅色（白天）、深色（夜晚）、跟随系统；动效可在设置中关闭，并遵循系统的“减弱动态效果”。
- **界面缩放**：75% – 200%，超出当前屏幕的档位不提供，托盘菜单同步缩放。

窗口内快捷键（按 `H` 可随时查看）：

| 按键 | 作用 |
| --- | --- |
| `1` – `7` | 直接打开对应页面 |
| `Q` / `E` | 上一页 / 下一页 |
| `[` / `]` | 切换统计时间范围 |
| `P` | 暂停 / 继续记录 |
| `Ctrl`（macOS 为 `Cmd`）+ `+` / `-` / `0` | 放大、缩小界面，恢复 100% |
| `H` / `Esc` | 打开、关闭操作说明 |

经验口径：按键 1、点击 2、滚轮每格 1、指针每移动 1 米 1，完成每日任务另有奖励。超过保留时长的明细被清理后，仍保留每日合计与用过的按键，用于等级与成就；在设置中清空数据会一并重置。

统计口径：活跃时长按分钟累计，连续无输入超过阈值（默认 5 分钟）视为空闲；移动距离按指针轨迹累计，以 96 DPI 换算为米；滚轮按“格”计数，触控板与高精度滚轮按累计滚动量折算，一次连续滚动合并为一条记录。

## 平台说明

| 平台 | 说明 |
| --- | --- |
| Windows 10 / 11 x64 | 全部功能可用。普通权限运行时，无法记录以管理员身份运行的窗口中的输入。 |
| macOS 12+（x64 / arm64） | 需在「系统设置 → 隐私与安全性 → 辅助功能」中允许 KeyTrace，授权后自动开始记录。 |
| Linux x64 / arm64 | X11 会话可直接使用。Wayland 会话需要当前用户能访问 `/dev/input` 与 `/dev/uinput`（加入 `input` 组并配置 udev 规则），且点击事件可能没有准确坐标。 |

锁屏 / 睡眠自动暂停与排除应用目前仅支持 Windows。

数据目录（数据库 `keytrace.db`、偏好 `preferences.json`、日志 `logs/`）：

- Windows：`%LocalAppData%\KeyTrace`
- macOS：`~/Library/Application Support/KeyTrace`
- Linux：`$XDG_DATA_HOME/KeyTrace`（默认 `~/.local/share/KeyTrace`）

## 开发

需要 .NET SDK 11.0.100 或更新的 11.0.x。

```bash
dotnet run --project src/KeyTrace
```

| 启动参数 | 说明 |
| --- | --- |
| `--software` | 强制使用软件渲染 |
| `--devtools` | 打开 AwAUI DevTools（仅 Debug 构建） |
| `--autostart` | 由开机自启动传入，配合「静默启动」只驻留托盘 |

运行测试（使用 Debug 配置，Release 启用了 NativeAOT 发布属性）：

```bash
dotnet test tests/KeyTrace.Tests/KeyTrace.Tests.csproj
```

向 `master` 提交 PR 时，`.github/workflows/test.yml` 会在 Windows、Linux 与 macOS 上自动构建并运行测试。

### 目录

```
src/KeyTrace/            应用本体
  Models/                统计模型、偏好、时间范围、事件类型
  Native/                键位目录、图标、权限检查等平台相关代码
  Services/              输入监听、SQLite 存储、导出、托盘与应用组合
  Views/                 .awaui 页面与 Components/ 组件
  Styles/app.css         像素风样式与深浅主题
tests/KeyTrace.Tests/    单元测试
tools/KeyTrace.Preview/  无头渲染工具
scripts/                 macOS 打包脚本
```

### 无头预览

不启动应用即可用演示数据把页面渲染成 PNG，README 截图由此生成：

```bash
dotnet run --project tools/KeyTrace.Preview -- --page dashboard --theme light --out preview/dashboard-light.png
```

| 参数 | 默认 | 说明 |
| --- | --- | --- |
| `--page` | `live` | `live` / `hero` / `dashboard` / `keyboard` / `mouse` / `history` / `settings` / `tray`（自绘托盘菜单，叠放在模拟像素桌面与任务栏上）/ `logo`（导出品牌图标）/ `iconpack`（导出安装包用的 `keytrace.ico` 与 `keytrace.icns`） |
| `--theme` | `light` | `light` / `dark` |
| `--range` | `today` | `today` / `yesterday` / `7d` / `30d` / `month` / `custom` |
| `--width` / `--height` | `1280` / `830` | 窗口尺寸（`tray` 默认 `720` / `600`） |
| `--scale` | `100` | 界面缩放百分比 |
| `--tab` | - | 打开设置页的指定栏目，如 `外观`、`关于` |
| `--scroll` | `0` | 页面向下滚动的像素 |
| `--frames` | `48` | 渲染帧数 |
| `--out` | `{page}-{theme}.png` | 输出路径（`iconpack` 模式为输出目录） |
| `--empty` | - | 使用空数据源展示空状态 |
| `--paused` | - | 以暂停状态渲染 |
| `--no-permission` | - | 以缺少辅助功能权限状态渲染（展示权限提示与设置页权限卡片） |
| `--overlay` | - | `help` 打开操作说明，`toast` 触发升级、任务与成就通知 |
| `--opaque` | - | 托盘菜单以不透明回退模式渲染（无透明边距） |
| `--switch-theme` | - | 渲染中途切换到相反主题，验证运行时主题切换 |
| `--size` | `512` | `logo` 模式输出尺寸（16–1024） |
| `--state` | `active` | `logo` 模式状态配色：`active` / `paused` / `warning` |
| `--badge` | - | `logo` 模式附加托盘状态角标（记录中 / 已暂停 / 异常） |

修改 `Native/IconFactory.cs` 后，用 `iconpack` 重新导出安装包图标：

```bash
dotnet run --project tools/KeyTrace.Preview -- --page iconpack --out src/KeyTrace/Assets/Icons
```

## 发布

推送标签（如 `v1.0.2`）会触发 `.github/workflows/release.yml`：运行测试，构建 win-x64、linux-x64、linux-arm64、osx-x64、osx-arm64 五个 NativeAOT 包，并创建带校验文件的 GitHub Release。

本地发布需在目标系统与架构上执行（Linux 需要 `clang` 与 `zlib1g-dev`，macOS 需要 Xcode Command Line Tools）：

```bash
dotnet publish src/KeyTrace -c Release -r osx-arm64 -o artifacts/osx-arm64
```

macOS 再打包为 `KeyTrace.app`：

```bash
bash scripts/package-macos.sh 1.0.2 osx-arm64 artifacts/osx-arm64 artifacts/KeyTrace-osx-arm64.tar.gz
```

macOS 包只做了临时签名，若首次打开被系统拦截，执行：

```bash
xattr -dr com.apple.quarantine KeyTrace.app
```

## 第三方依赖

| 名称 | 版本 | 用途 | 许可证 / 来源 |
| --- | --- | --- | --- |
| AwAUI（元包）及同系列 `AwAUI.Markup`、`AwAUI.DevTools`（仅 Debug 构建引用）、`AwAUI.Headless`、`AwAUI.Imaging`、`AwAUI.Tailwind` | 0.3.32 | 跨平台 UI 引擎、`.awaui` 组件编译、自绘渲染（GPU / 软件）、无头渲染、Tailwind v4 样式编译、DevTools | AwAUI 官方包，作者 AwAUI，仓库 <https://github.com/AwAUI/AwAUI>（NuGet 包未声明 license 字段） |
| `AwAUI.Desktop.Windows` / `AwAUI.Desktop.macOS` / `AwAUI.Desktop.Linux` | 0.3.32 | 按目标平台条件引用的 AwAUI 桌面窗口后端与渲染器 | 同上 |
| Fusion Pixel 12px Proportional（zh-Hans，`fusion-pixel-12px-proportional-zh_hans.otf`） | 2026.11.10 | 界面像素字体（正文 / 标题 / 时钟），嵌入程序集资源并随包分发 | SIL OFL 1.1，TakWolf，<https://github.com/TakWolf/fusion-pixel-font>（内嵌 OFL 文本及上游 ark-pixel / cubic-11 / galmuri 许可证） |
| `SharpHook.Reactive` | 8.0.3 | 跨平台全局键盘 / 鼠标钩子（运行时随包分发各平台 libuiohook 原生库：`uiohook.dll`、`libuiohook.dylib`、Linux `libuiohook*.so`） | MIT，Tolik Pylypchuk，<https://sharphook.tolik.io/> |
| `AutoLaunch` | 1.0.1 | 跨平台开机自启动（Windows 注册表 Run 项 / macOS LaunchAgent / Linux XDG autostart） | MIT，Linlccc，<https://github.com/Linlccc/AutoLaunch> |
| `Microsoft.Data.Sqlite` | 11.0.1 | 本地 SQLite 存储（运行时随包分发 `e_sqlite3.dll` / `libe_sqlite3.so` / `libe_sqlite3.dylib`，SQLite 本体为 Public Domain） | MIT，Microsoft |
| `xunit` / `xunit.runner.visualstudio` | 2.9.3 / 4.0.2 | 单元测试框架与运行器（仅测试工程） | Apache-2.0 |
| `Microsoft.NET.Test.Sdk` | 18.13.0 | 测试宿主（仅测试工程） | MIT，Microsoft |

字体许可证位于 `src/KeyTrace/Assets/Fonts/`，发布时会一并复制到 `LICENSES/`。图标与 Logo 均为项目自绘。

## 声明

本项目为 AwAUI 24 小时 AI 造物赛（`#AwAUI24H`）参赛作品，参赛期间使用 AI 编程助手 Qoder 协作完成。以 [MIT 许可证](LICENSE) 发布。
