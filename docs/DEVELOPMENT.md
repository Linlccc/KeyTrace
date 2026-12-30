# 开发说明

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

## 目录

```
src/KeyTrace/            应用本体
  Models/                统计模型、偏好、时间范围、事件类型
  Native/                键位目录、图标、权限检查等平台相关代码
  Services/              输入监听、SQLite 存储、导出、托盘与应用组合
  Views/                 .awaui 页面与 Components/ 组件
  Styles/app.css         像素风样式与深浅主题
tests/KeyTrace.Tests/    单元测试
tools/KeyTrace.Preview/  无头渲染工具
packaging/               各系统的打包与检查脚本
```

## 无头预览

不启动应用即可用演示数据把页面渲染成 PNG，README 的截图由此生成：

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
| `--mac` | - | `logo` 模式导出 macOS 应用图标（圆角底板） |
| `--template` | - | `logo` 模式导出 macOS 菜单栏单色图标（固定 32px，可配合 `--state`） |

修改 `Native/IconFactory.cs` 或 `MacAppIcon.cs` 后，用 `iconpack` 重新导出安装包图标：

```bash
dotnet run --project tools/KeyTrace.Preview -- --page iconpack --out src/KeyTrace/Assets/Icons
```

## 打包与发布

版本号在 `Directory.Build.props` 的 `<Version>`。打包需在目标系统与架构上执行，结果输出到 `artifacts/`：

| 系统 | 命令 | 需要 |
| --- | --- | --- |
| Windows | `packaging/windows/build.ps1 x64` | Inno Setup 6、Visual Studio C++ 生成工具 |
| macOS | `packaging/macos/build.sh arm64` | Xcode Command Line Tools |
| Linux | `packaging/linux/build.sh x64` | `clang`、`zlib1g-dev`；在 Ubuntu 22.04 上打包才能兼容旧系统 |

各目录下的 `check` 脚本会安装、启动并卸载，只在 CI 上使用。

发布时改好版本号并推送对应标签（如 `v2.0.0`），`.github/workflows/package.yml` 会核对版本号、运行测试、打包并检查六个安装包，全部通过后创建带校验文件的 GitHub Release。改动打包文件的 PR 也会打包和检查，但不发布。下载说明在 `packaging/release-notes.md`。

### Linux 输入权限

Wayland 会话由 libinput 直接读取 `/dev/input/event*`。应用内的“授权”通过 `pkexec` 运行 `/usr/lib/keytrace/input-access grant`，写入 udev 规则，由 systemd 给当前登录的用户加上访问权限。不用安装包调试时可以直接执行：

```bash
sudo packaging/linux/input-access grant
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
