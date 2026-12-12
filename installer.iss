; TuckDock Inno Setup 6 script (c10).
; Build with:  ISCC.exe installer.iss
; Requires Inno Setup 6 to be installed on the build machine (not the user's).
; The portable package (publish.ps1) does not need Inno Setup.

#define AppName "TuckDock"
#define AppVersion "0.1.0"
#define AppPublisher "theGu218"
#define AppUrl "https://github.com/theGu218/TuckDock"
#define AppExe "TuckDock.exe"

[Setup]
AppId={{9F3C2A41-6B7E-4D51-9A2E-6C0E1D7B4A10}
AppName={#AppName}
AppVersion={#AppVersion}
VersionInfoVersion={#AppVersion}
VersionInfoProductName={#AppName}
VersionInfoProductVersion={#AppVersion}
AppPublisher={#AppPublisher}
AppPublisherURL={#AppUrl}
DefaultDirName={autopf}\{#AppName}
DefaultGroupName={#AppName}
DisableProgramGroupPage=yes
OutputDir=dist
OutputBaseFilename=TuckDock-{#AppVersion}-setup
Compression=lzma
SolidCompression=yes
WizardStyle=modern
PrivilegesRequired=lowest
UninstallDisplayIcon={app}\{#AppExe}

[Languages]
Name: "chinesesimp"; MessagesFile: "compiler:Languages\ChineseSimplified.isl"
Name: "english"; MessagesFile: "compiler:Default.isl"

[Tasks]
Name: "desktopicon"; Description: "创建桌面快捷方式 / Create desktop shortcut"; GroupDescription: "可选 / Optional"; Flags: checkedonce
Name: "autostart"; Description: "开机自启 / Start with Windows"; GroupDescription: "可选 / Optional"; Flags: unchecked

[Files]
Source: "bin\{#AppExe}"; DestDir: "{app}"; Flags: ignoreversion
Source: "README.md"; DestDir: "{app}"; Flags: ignoreversion
Source: "LICENSE"; DestDir: "{app}"; Flags: ignoreversion

[Icons]
Name: "{group}\{#AppName}"; Filename: "{app}\{#AppExe}"
Name: "{group}\卸载 {#AppName}"; Filename: "{uninstallexe}"
Name: "{autodesktop}\{#AppName}"; Filename: "{app}\{#AppExe}"; Tasks: desktopicon

[Registry]
; Startup entry is created only when the user ticks the optional task.
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueType: string; \
  ValueName: "TuckDock"; ValueData: """{app}\{#AppExe}"""; Tasks: autostart

[UninstallRun]
Filename: "taskkill.exe"; Parameters: "/IM {#AppExe} /F"; Flags: runhidden; RunOnceId: "killTuckDock"

[UninstallDelete]
Type: filesandordirs; Name: "{app}"

[Code]
// 卸载时清掉启动项（无论安装时是否勾选，避免残留）。
procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
begin
  if CurUninstallStep = usPostUninstall then
    RegDeleteValue(HKEY_CURRENT_USER,
      'Software\Microsoft\Windows\CurrentVersion\Run', 'TuckDock');
end;
