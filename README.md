<p align="center">
  <img src="docs/logo/logo.svg" width="112" height="112" alt="KeyTrace logo" />
</p>

<h1 align="center">KeyTrace</h1>

<p align="center">像素 RPG 风的键盘 / 鼠标使用统计工具，支持 Windows、macOS 与 Linux</p>

<p align="center">
  <img src="docs/screenshots/live-light.png" width="49%" alt="战斗页，浅色主题" />
  <img src="docs/screenshots/hero-dark.png" width="49%" alt="角色页，深色主题" />
</p>

KeyTrace 在后台统计按键、点击、滚轮与指针移动，并把每次输入变成对怪物的攻击，积累经验、完成任务、解锁成就。

数据只保存在本机，不联网、不上传。只记录按下了哪个键，不记录输入的文本、窗口标题或屏幕内容。

## 功能

- **战斗**：每次输入都是一次攻击，同屏实时显示键盘、鼠标与最近输入
- **角色**：等级、属性、每日任务与 24 个成就
- **统计**：趋势、热力图、排行与活跃时长，可按日期范围查看
- **日志**：逐条浏览输入记录，支持筛选、搜索与按时间定位
- **数据**：导出 CSV / JSON，备份与恢复数据库，自定义保留时长
- **后台运行**：托盘菜单、开机自启动、全局快捷键暂停
- **外观**：浅色与深色主题、界面缩放、动效开关

<details>
<summary>更多截图</summary>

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

</details>

## 安装

从 [Releases](https://github.com/Linlccc/KeyTrace/releases) 下载对应系统的安装包，数据保存在单独的目录，升级不受影响。

| 系统 | 安装包 | 说明 |
| --- | --- | --- |
| Windows 10 1809+ / 11（x64 / arm64） | `.exe` | 以普通权限运行时，无法记录管理员窗口中的输入 |
| macOS 12+（Apple 芯片 / Intel） | `.dmg` | 拖入“应用程序”，再到「系统设置 → 隐私与安全性 → 辅助功能」中允许 KeyTrace |
| Ubuntu 22.04+ / Debian 12+（x64 / arm64） | `.deb` | 用 `sudo apt install ./文件名.deb` 安装；Wayland 会话需要授权，见下文 |

安装包没有开发者证书签名，首次打开可能被拦截：macOS 到「系统设置 → 隐私与安全性」点“仍要打开”，Windows 在 SmartScreen 提示中点“更多信息 → 仍要运行”。

锁屏 / 睡眠自动暂停与排除指定应用目前仅支持 Windows。

<details>
<summary>Linux 授权说明</summary>

X11 会话可直接记录。Ubuntu 默认使用 Wayland，普通应用无权读取键盘和鼠标：在设置页点“授权”并输入密码，立即生效，无需重新登录。Wayland 下点击可能没有准确坐标。

Linux 无法只对单个应用开放这项权限，授权后**当前登录用户运行的其他程序也能读取（以及模拟）键盘和鼠标输入**。卸载时会自动撤销，也可以手动撤销：

```bash
sudo /usr/lib/keytrace/input-access revoke
```

</details>

## 快捷键

在窗口内使用，按 `H` 可随时查看。

| 按键 | 作用 |
| --- | --- |
| `1` – `7` | 打开对应页面 |
| `Q` / `E` | 上一页 / 下一页 |
| `[` / `]` | 切换统计时间范围 |
| `P` | 暂停 / 继续记录 |
| `Ctrl`（macOS 为 `Cmd`）+ `+` / `-` / `0` | 放大、缩小界面，恢复 100% |

## 数据说明

<details>
<summary>统计口径</summary>

- **活跃时长**：按分钟累计，连续无输入超过阈值（默认 5 分钟）视为空闲
- **移动距离**：按指针轨迹累计，以 96 DPI 换算为米
- **滚轮**：按“格”计数，一次连续滚动合并为一条记录；触控板与高精度滚轮按累计滚动量折算
- **经验**：按键 1、点击 2、滚轮每格 1、移动每米 1，完成每日任务另有奖励
- **数据清理**：超过保留时长的明细会被删除，仅保留每日合计与用过的按键，用于等级与成就；清空数据会一并重置

</details>

<details>
<summary>数据目录</summary>

- Windows：`%LocalAppData%\KeyTrace`
- macOS：`~/Library/Application Support/KeyTrace`
- Linux：`$XDG_DATA_HOME/KeyTrace`（默认 `~/.local/share/KeyTrace`）

</details>

## 开发

需要 .NET SDK 11.0.100 或更新的 11.0.x：

```bash
dotnet run --project src/KeyTrace
```

测试、目录结构、发布步骤与第三方依赖见[开发说明](docs/DEVELOPMENT.md)。

## 许可

以 [MIT 许可证](LICENSE) 发布。
