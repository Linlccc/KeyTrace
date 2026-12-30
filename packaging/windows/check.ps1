# 静默安装后启动，看到窗口才算通过，最后卸载。只在 CI 上运行。
param([string]$Installer)
$ErrorActionPreference = 'Stop'
Set-Location "$PSScriptRoot/../.."
function Run($file, $arguments) {
    $process = Start-Process $file $arguments -Wait -PassThru
    if ($process.ExitCode -ne 0) { throw "$file 返回 $($process.ExitCode)" }
}
Run $Installer '/VERYSILENT /SUPPRESSMSGBOXES /NORESTART'
$folder = "$env:LOCALAPPDATA\Programs\KeyTrace"
if (-not (Test-Path "$folder\KeyTrace.exe")) { throw '没有装到预期的位置' }
if (-not (Test-Path "$env:APPDATA\Microsoft\Windows\Start Menu\Programs\KeyTrace.lnk")) { throw '开始菜单里没有' }

$app = Start-Process "$folder\KeyTrace.exe" -PassThru
foreach ($i in 1..30) {
    Start-Sleep 1
    $app.Refresh()
    if ($app.HasExited) { throw "程序退出了：$($app.ExitCode)" }
    if ($app.MainWindowTitle -like 'KeyTrace *') { break }
}
Start-Sleep 2
Add-Type -AssemblyName System.Windows.Forms, System.Drawing
$screen = [Windows.Forms.Screen]::PrimaryScreen.Bounds
$image = [Drawing.Bitmap]::new($screen.Width, $screen.Height)
[Drawing.Graphics]::FromImage($image).CopyFromScreen($screen.Location, [Drawing.Point]::Empty, $screen.Size)
$image.Save("$PWD\artifacts\windows.png")
$app.Refresh()
if ($app.MainWindowTitle -notlike 'KeyTrace *') { throw '没有出现窗口' }

# 程序仍在运行，卸载程序要能先关掉它。卸载程序会把自己复制出去再运行，等文件真正消失
Run "$folder\unins000.exe" '/VERYSILENT /SUPPRESSMSGBOXES /NORESTART'
foreach ($i in 1..20) { if (-not (Test-Path "$folder\KeyTrace.exe")) { break }; Start-Sleep 1 }
if (Test-Path "$folder\KeyTrace.exe") { throw '没有卸载干净' }
'窗口正常出现，卸载干净'
