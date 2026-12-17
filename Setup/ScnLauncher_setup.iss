; ScnLauncher - Inno Setup script
; Requires Inno Setup 6 (built-in preprocessor). Compile after a Release build of ScnLauncher.sln.

#define MyAppName "ScnLauncher"
#define MyAppExeName "ScnLauncher.exe"
#define MyAppPublisher "Stéphane CROCHON"
#define MyAppDescription "Organize your desktop icons in categories"
; Paths relative to this script (Setup folder at solution root)
#define MyAppSourceDir SourcePath + "..\ScnLauncher\bin\Release\net48"
; 3.4: console exe (ScnLauncher.Cli.exe, its .exe.config, ScnLauncher.Core.dll, System.CommandLine.dll and its System.* dependencies)
#define MyCliSourceDir SourcePath + "..\ScnLauncher.Cli\bin\Release\net48"
; Output folder relative to this script (Setup\output, ignored by git). Override it with ISCC /O"<folder>".
#define MyAppOutputDir SourcePath + "output"
; Version read from the compiled exe (AssemblyVersion/FileVersion in the .csproj)
#define MyAppVersion GetVersionNumbersString(MyAppSourceDir + "\" + MyAppExeName)
; Expected version (keep in sync with the .csproj): compilation stops if the Release exe has another version
#define MyAppExpectedVersion "3.13.0.0"
; 3.13 beta (feature/edit-sister): pre-release suffix of the setup file name and of the displayed version; empty for a release.
#define MyAppVersionSuffix "-beta1"
#if MyAppVersion != MyAppExpectedVersion
  #error ScnLauncher.exe version does not match MyAppExpectedVersion - rebuild Release first
#endif
; 3.6: the bundled icons (Icons\*.ico) are copied with the Release output; stop if they are missing
#if !FileExists(MyAppSourceDir + "\Icons\Cactus_Standard.ico")
  #error Icons folder missing from the Release output - rebuild Release first
#endif

[Setup]
; Unique id for ScnLauncher - do not reuse in other installers
AppId={{6B1E4C2A-3F8D-4A7B-9C51-2D7E8F0A4B63}
AppName={#MyAppName}
AppVersion={#MyAppVersion}
AppVerName={#MyAppName} {#MyAppVersion}{#MyAppVersionSuffix}
AppPublisher={#MyAppPublisher}
AppCopyright=Copyright (c) 2026 {#MyAppPublisher}
VersionInfoCompany={#MyAppPublisher}
VersionInfoCopyright=Copyright (c) 2026 {#MyAppPublisher}
VersionInfoProductName={#MyAppName}
VersionInfoProductVersion={#MyAppVersion}
VersionInfoVersion={#MyAppVersion}
VersionInfoDescription={#MyAppDescription}
; Per-user install, no admin rights needed (settings are per-user too)
PrivilegesRequired=lowest
DefaultDirName={localappdata}\Programs\{#MyAppName}
DefaultGroupName={#MyAppName}
DisableProgramGroupPage=yes
InfoBeforeFile=history.txt
LicenseFile=..\LICENSE
UninstallDisplayIcon={app}\{#MyAppExeName}
SetupIconFile=..\ScnLauncher\ScnLauncher.ico
OutputDir={#MyAppOutputDir}
OutputBaseFilename={#MyAppName}_setup_{#MyAppVersion}{#MyAppVersionSuffix}
WizardStyle=modern
Compression=lzma2
SolidCompression=yes
CloseApplications=yes
ArchitecturesInstallIn64BitMode=x64compatible

[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"
Name: "french"; MessagesFile: "compiler:Languages\French.isl"
Name: "german"; MessagesFile: "compiler:Languages\German.isl"
Name: "spanish"; MessagesFile: "compiler:Languages\Spanish.isl"
Name: "italian"; MessagesFile: "compiler:Languages\Italian.isl"
Name: "portuguese"; MessagesFile: "compiler:Languages\Portuguese.isl"
Name: "dutch"; MessagesFile: "compiler:Languages\Dutch.isl"
Name: "polish"; MessagesFile: "compiler:Languages\Polish.isl"
Name: "japanese"; MessagesFile: "compiler:Languages\Japanese.isl"
Name: "russian"; MessagesFile: "compiler:Languages\Russian.isl"

[CustomMessages]
english.StartWithWindows=Start {#MyAppName} with Windows
french.StartWithWindows=Lancer {#MyAppName} au démarrage de Windows
russian.StartWithWindows=Запускать {#MyAppName} вместе с Windows
english.NetFxMissing=.NET Framework 4.8 was not found. {#MyAppName} needs it (it is built into Windows 10 1903+ and Windows 11).%n%nOpen the download page now?
french.NetFxMissing=.NET Framework 4.8 est introuvable. {#MyAppName} en a besoin (il est inclus dans Windows 10 1903+ et Windows 11).%n%nOuvrir la page de téléchargement maintenant ?
russian.NetFxMissing=.NET Framework 4.8 не найден. Он нужен для {#MyAppName} (входит в Windows 10 1903+ и Windows 11).%n%nОткрыть страницу загрузки?
english.AppRunning=%1 is currently running.%n%nPlease close it, then click Retry.
french.AppRunning=%1 est en cours d'exécution.%n%nFermez-le, puis cliquez sur Réessayer.
russian.AppRunning=%1 сейчас запущен.%n%nЗакройте его и нажмите «Повторить».

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"; Flags: unchecked
Name: "startup"; Description: "{cm:StartWithWindows}"; GroupDescription: "{cm:AdditionalIcons}"; Flags: unchecked

[Files]
Source: "{#MyAppSourceDir}\*"; Excludes: "*.pdb,*.xml"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs
Source: "{#MyCliSourceDir}\*"; Excludes: "*.pdb,*.xml"; DestDir: "{app}"; Flags: ignoreversion

[Icons]
; 3.6: same AppUserModelID as the running default instance, so a pinned shortcut and the window share one taskbar button
Name: "{autoprograms}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"; AppUserModelID: "StephaneCROCHON.ScnLauncher"
Name: "{autodesktop}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"; AppUserModelID: "StephaneCROCHON.ScnLauncher"; Tasks: desktopicon
Name: "{userstartup}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"; AppUserModelID: "StephaneCROCHON.ScnLauncher"; Tasks: startup

[Run]
Filename: "{app}\{#MyAppExeName}"; Description: "{cm:LaunchProgram,{#MyAppName}}"; Flags: nowait postinstall skipifsilent

; User settings in %AppData%\ScnLauncher are kept on uninstall on purpose.

[Code]
// .NET Framework 4.8 is built into Windows 10 1903+ and Windows 11; only very old Windows 10 lacks it.
function IsNetFx48Installed(): Boolean;
var
  Release: Cardinal;
begin
  Result := RegQueryDWordValue(HKLM, 'SOFTWARE\Microsoft\NET Framework Setup\NDP\v4\Full', 'Release', Release) and (Release >= 528040);
end;

function IsAppRunning(const ExeName: String): Boolean;
var
  Locator, Service, Procs: Variant;
begin
  Result := False;
  try
    Locator := CreateOleObject('WbemScripting.SWbemLocator');
    Service := Locator.ConnectServer('.', 'root\CIMV2');
    Procs := Service.ExecQuery('SELECT ProcessId FROM Win32_Process WHERE Name="' + ExeName + '"');
    Result := (Procs.Count > 0);
  except
    Result := False;
  end;
end;

// Asks the user to close ExeName until it is closed (Retry) or setup is cancelled (Cancel).
function WaitAppClosed(const ExeName, DisplayName: String): Boolean;
begin
  Result := True;
  while IsAppRunning(ExeName) do
  begin
    if MsgBox(FmtMessage(CustomMessage('AppRunning'), [DisplayName]), mbError, MB_RETRYCANCEL) = IDCANCEL then
    begin
      Result := False;
      Exit;
    end;
  end;
end;
function InitializeSetup(): Boolean;
var
  ErrCode: Integer;
begin
  Result := WaitAppClosed('{#MyAppExeName}', '{#MyAppName}');
  if not Result then Exit;
  if not IsNetFx48Installed() then
  begin
    if MsgBox(CustomMessage('NetFxMissing'), mbConfirmation, MB_YESNO) = IDYES then
      ShellExec('open', 'https://dotnet.microsoft.com/download/dotnet-framework/net48', '', '', SW_SHOWNORMAL, ewNoWait, ErrCode);
  end;
end;

function InitializeUninstall(): Boolean;
begin
  Result := WaitAppClosed('{#MyAppExeName}', '{#MyAppName}');
end;
