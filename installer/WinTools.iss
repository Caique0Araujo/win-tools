; Inno Setup 6 script. Build with installer\build.ps1 (publishes the app first).

#define AppName "WinTools"
#define AppExe "WinTools.exe"
#define PublishDir AddBackslash(SourcePath) + "..\publish\app"
; "1.0.0.0" from the exe → "1.0.0" (RemoveFileExt drops the last ".0")
#define AppVersion RemoveFileExt(GetVersionNumbersString(PublishDir + "\" + AppExe))

[Setup]
; never change AppId: it is how Windows recognizes upgrades of the same app
AppId={{865029AD-699D-44DB-A2A5-656AB9EDB190}
AppName={#AppName}
AppVersion={#AppVersion}
AppVerName={#AppName} {#AppVersion}
AppPublisher={#AppName}
DefaultDirName={autopf}\{#AppName}
DefaultGroupName={#AppName}
DisableProgramGroupPage=yes
; per-user install by default (no admin prompt); the user may choose "all users" in a dialog
PrivilegesRequired=lowest
PrivilegesRequiredOverridesAllowed=dialog
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
; .NET 10 minimum
MinVersion=10.0.17763
; a running tray app is closed by [Code] below (it saves settings immediately, nothing to lose)
CloseApplications=no
SetupIconFile=..\WinTools\Assets\wintools.ico
UninstallDisplayIcon={app}\{#AppExe}
UninstallDisplayName={#AppName}
WizardStyle=modern
Compression=lzma2/max
SolidCompression=yes
OutputDir=Output
OutputBaseFilename=WinTools-Setup-{#AppVersion}

[Languages]
Name: "ptbr"; MessagesFile: "compiler:Languages\BrazilianPortuguese.isl"
Name: "en"; MessagesFile: "compiler:Default.isl"

[CustomMessages]
ptbr.StartWithWindows=Iniciar o WinTools junto com o Windows (fica na bandeja)
en.StartWithWindows=Start WinTools with Windows (stays in the tray)
ptbr.OpenNow=Abrir o WinTools agora
en.OpenNow=Open WinTools now

[Tasks]
Name: "startup"; Description: "{cm:StartWithWindows}"
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"; Flags: unchecked

[Files]
Source: "{#PublishDir}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{group}\{#AppName}"; Filename: "{app}\{#AppExe}"; Parameters: "--show"
Name: "{autodesktop}\{#AppName}"; Filename: "{app}\{#AppExe}"; Parameters: "--show"; Tasks: desktopicon

[Registry]
; same per-user Run value the app's own "Iniciar com o Windows" switch reads and writes
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueType: string; ValueName: "{#AppName}"; ValueData: """{app}\{#AppExe}"""; Tasks: startup
; always remove it on uninstall, even if it was turned on later inside the app (ValueType none creates nothing)
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueType: none; ValueName: "{#AppName}"; Flags: uninsdeletevalue

[Run]
Filename: "{app}\{#AppExe}"; Parameters: "--show"; Description: "{cm:OpenNow}"; Flags: nowait postinstall skipifsilent

[Code]
procedure CloseRunningApp;
var
  ResultCode: Integer;
begin
  Exec(ExpandConstant('{sys}\taskkill.exe'), '/f /im {#AppExe}', '', SW_HIDE, ewWaitUntilTerminated, ResultCode);
end;

// after the user clicked Install, before files are copied
function PrepareToInstall(var NeedsRestart: Boolean): String;
begin
  CloseRunningApp;
  Result := '';
end;

// after the user confirmed the uninstall, before files are removed
procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
begin
  if CurUninstallStep = usUninstall then CloseRunningApp;
end;
