; Llama 桌面客户端（含运行时版本）Inno Setup 安装脚本（Inno Setup 6 / 7）
; 内置 llama.cpp b13171 运行时（CUDA 12 + CPU 后端），安装即用
; 用法：ISCC.exe installer.iss
; 输出：dist\installer\LlamaDesktop-Setup-2.2.1-with-runtime.exe

#define MyAppName "Llama 桌面客户端"
#define MyAppNameEn "Llama Desktop"
#define MyAppVersion "2.2.1"
#define MyAppPublisher "Llama Desktop"
#define MyAppExeName "LlamaDesktop.exe"

[Setup]
AppId={{8F3C2A6E-5B74-4C1D-9A63-D3B1E0F4C712}
AppName={#MyAppName}
AppVersion={#MyAppVersion}
AppVerName={#MyAppName} {#MyAppVersion}（含运行时）
AppPublisher={#MyAppPublisher}
DefaultDirName={autopf}\LlamaDesktop
DefaultGroupName={#MyAppName}
DisableProgramGroupPage=yes
; 按用户安装，无需管理员权限；{autopf} 在此模式下指向当前用户程序目录
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0.17763
OutputDir=dist\installer
OutputBaseFilename=LlamaDesktop-Setup-{#MyAppVersion}-with-runtime
SetupIconFile=client\LlamaDesktop\app.ico
UninstallDisplayIcon={app}\{#MyAppExeName}
UninstallDisplayName={#MyAppName}
Compression=lzma2/fast
SolidCompression=no
WizardStyle=modern
CloseApplications=yes

[Languages]
Name: "chinesesimp"; MessagesFile: "compiler:Languages\ChineseSimplified.isl"

[Tasks]
Name: "desktopicon"; Description: "创建桌面快捷方式"; GroupDescription: "快捷方式"

[Dirs]
; 确保日志目录存在（空目录不会随 [Files] 复制）
Name: "{app}\data\logs"

[Files]
; 排除 config.json，避免覆盖安装时抹掉用户设置
Source: "dist\LlamaDesktop\*"; DestDir: "{app}"; Excludes: "data\config.json"; Flags: ignoreversion recursesubdirs createallsubdirs
; 仅首次安装时写入默认配置，升级/覆盖安装保留用户已有配置
Source: "dist\LlamaDesktop\data\config.json"; DestDir: "{app}\data"; Flags: onlyifdoesntexist

[Icons]
Name: "{autoprograms}\{#MyAppName}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"
Name: "{autoprograms}\{#MyAppName}\卸载 {#MyAppName}"; Filename: "{uninstallexe}"
Name: "{autodesktop}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"; Tasks: desktopicon

[Run]
Filename: "{app}\{#MyAppExeName}"; Description: "启动 {#MyAppName}"; Flags: nowait postinstall skipifsilent
