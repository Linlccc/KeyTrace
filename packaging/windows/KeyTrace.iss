; 由 build.ps1 调用，传入 Version、Arch、Publish
[Setup]
; 升级和卸载靠它识别，不能改
AppId={{8ACFB7DA-B4AF-487A-8216-9A663C4A984A}
AppName=KeyTrace
AppVersion={#Version}
AppVerName=KeyTrace {#Version}
AppPublisher=KeyTrace
AppPublisherURL=https://github.com/Linlccc/KeyTrace
VersionInfoVersion={#Version}
; 只装给当前用户，不需要管理员权限
PrivilegesRequired=lowest
DefaultDirName={autopf}\KeyTrace
DisableProgramGroupPage=yes
DisableDirPage=auto
#if Arch == "arm64"
ArchitecturesAllowed=arm64
ArchitecturesInstallIn64BitMode=arm64
#else
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
#endif
MinVersion=10.0.17763
WizardStyle=modern
SetupIconFile=..\..\src\KeyTrace\Assets\Icons\keytrace.ico
UninstallDisplayIcon={app}\KeyTrace.exe
LicenseFile=..\..\LICENSE
OutputDir=..\..\artifacts
OutputBaseFilename=KeyTrace-{#Version}-windows-{#Arch}
SolidCompression=yes
; 程序平时驻留托盘，升级时直接关闭，否则文件被占用
CloseApplications=force

[Languages]
Name: "zh"; MessagesFile: "ChineseSimplified.isl"
Name: "en"; MessagesFile: "compiler:Default.isl"

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; Flags: unchecked

[Files]
Source: "{#Publish}\KeyTrace.exe"; DestDir: "{app}"; Flags: ignoreversion
Source: "{#Publish}\*.dll"; DestDir: "{app}"; Flags: ignoreversion
Source: "{#Publish}\LICENSES\*"; DestDir: "{app}\LICENSES"; Flags: ignoreversion

[Icons]
Name: "{autoprograms}\KeyTrace"; Filename: "{app}\KeyTrace.exe"
Name: "{autodesktop}\KeyTrace"; Filename: "{app}\KeyTrace.exe"; Tasks: desktopicon

[Run]
Filename: "{app}\KeyTrace.exe"; Description: "{cm:LaunchProgram,KeyTrace}"; Flags: nowait postinstall skipifsilent

[Registry]
; 卸载时清掉应用内开启的开机自启动
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueType: none; ValueName: "KeyTrace"; Flags: uninsdeletevalue
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run"; ValueType: none; ValueName: "KeyTrace"; Flags: uninsdeletevalue

[UninstallRun]
; 驻留托盘时文件被占用，删不掉
Filename: "{sys}\taskkill.exe"; Parameters: "/F /IM KeyTrace.exe"; Flags: runhidden; RunOnceId: "StopKeyTrace"
