; AddToScnLauncher.iss - optional "Add to ScnLauncher" task for ProjectTemplates installers (scn brand only).
; Added in ScnLauncher 3.10.0.0 (BL-036). Include it AFTER the [Setup] section of an app's setup script:
;
;   #define ScnAddAppExe  "{app}\MyApp.exe"      ; the app's exe installed by this setup
;   #define ScnAddAppName "MyApp"                ; label under the icon (optional; default: exe file name)
;   #include "includes\AddToScnLauncher.iss"
;
; What it does: when ScnLauncher is installed (ScnLauncher.Cli.exe exists), an unchecked task "Add to ScnLauncher" is offered. If it is ticked
; (or /TASKS=addtoscnlauncher in silent mode), after the install it runs
;   ScnLauncher.Cli.exe add-app --path "<exe>" --name "<name>" --if-missing --quiet
; without --config, i.e. on the default %AppData%\ScnLauncher\settings.json. --if-missing makes reinstalls and upgrades safe (no second icon).
; A failure is only written to the setup log; it never blocks the install. Do NOT include this file in ScnLauncher's own setup, nor in
; anonymous (SecretRepo) projects: it names ScnLauncher.
;
; The ten language lines need these names in the app's [Languages] (english french german spanish italian portuguese dutch polish japanese russian,
; as the ProjectTemplates layer declares them); an app with fewer languages defines  #define ScnEnglishOnly  before the include.
;
; If the app's script already has its own CurStepChanged, put  #define ScnOwnCurStepChanged  before the include and call
; ScnAddToScnLauncherPostInstall() from your CurStepChanged(ssPostInstall) branch.

#ifndef ScnAddAppExe
  #error "AddToScnLauncher.iss: define ScnAddAppExe (for example ""{app}\MyApp.exe"") before including this file."
#endif
#ifndef ScnAddAppName
  #define ScnAddAppName ""
#endif

[Tasks]
Name: "addtoscnlauncher"; Description: "{cm:AddToScnLauncher}"; GroupDescription: "{cm:AdditionalIcons}"; Flags: unchecked; Check: ScnLauncherInstalled

[CustomMessages]
; Unprefixed = fallback for any language that is not translated below.
AddToScnLauncher=Add to ScnLauncher
english.AddToScnLauncher=Add to ScnLauncher
#ifndef ScnEnglishOnly
french.AddToScnLauncher=Ajouter à ScnLauncher
german.AddToScnLauncher=Zu ScnLauncher hinzufügen
spanish.AddToScnLauncher=Añadir a ScnLauncher
italian.AddToScnLauncher=Aggiungi a ScnLauncher
portuguese.AddToScnLauncher=Adicionar ao ScnLauncher
dutch.AddToScnLauncher=Toevoegen aan ScnLauncher
polish.AddToScnLauncher=Dodaj do ScnLauncher
japanese.AddToScnLauncher=ScnLauncher に追加
russian.AddToScnLauncher=Добавить в ScnLauncher
#endif

[Code]
const
  ScnLauncherUninstallKey = 'Software\Microsoft\Windows\CurrentVersion\Uninstall\{6B1E4C2A-3F8D-4A7B-9C51-2D7E8F0A4B63}_is1';

// Full path of ScnLauncher.Cli.exe, or '' when ScnLauncher is not installed (the file must exist; a leftover registry key is not enough).
function ScnLauncherCliPath(): String;
var
  Dir: String;
begin
  Result := '';
  Dir := '';
  if not RegQueryStringValue(HKCU, ScnLauncherUninstallKey, 'InstallLocation', Dir) then
    RegQueryStringValue(HKLM, ScnLauncherUninstallKey, 'InstallLocation', Dir);
  if Dir <> '' then
  begin
    if FileExists(AddBackslash(Dir) + 'ScnLauncher.Cli.exe') then
    begin
      Result := AddBackslash(Dir) + 'ScnLauncher.Cli.exe';
      Exit;
    end;
  end;
  Dir := ExpandConstant('{localappdata}\Programs\ScnLauncher\ScnLauncher.Cli.exe');
  if FileExists(Dir) then Result := Dir;
end;

function ScnLauncherInstalled(): Boolean;
begin
  Result := ScnLauncherCliPath() <> '';
end;

function ScnLauncherIsRunning(): Boolean;
var
  Locator, Service, Procs: Variant;
begin
  Result := False;
  try
    Locator := CreateOleObject('WbemScripting.SWbemLocator');
    Service := Locator.ConnectServer('.', 'root\CIMV2');
    Procs := Service.ExecQuery('SELECT ProcessId FROM Win32_Process WHERE Name="ScnLauncher.exe"');
    Result := (Procs.Count > 0);
  except
    Result := False;
  end;
end;

// Runs the CLI once after the files are installed. Every problem is only logged.
procedure ScnAddToScnLauncherPostInstall();
var
  Cli, ExePath, Name, Params: String;
  ResultCode: Integer;
begin
  try
    if not WizardIsTaskSelected('addtoscnlauncher') then Exit;
    Cli := ScnLauncherCliPath();
    if Cli = '' then
    begin
      Log('Add to ScnLauncher: ScnLauncher.Cli.exe not found, skipped.');
      Exit;
    end;
    ExePath := ExpandConstant('{#ScnAddAppExe}');
    Name := '{#ScnAddAppName}';
    if Name = '' then Name := ChangeFileExt(ExtractFileName(ExePath), '');
    if ScnLauncherIsRunning() then
      Log('Add to ScnLauncher: ScnLauncher is running: the new entry may be lost if the window saves later.');
    Params := 'add-app --path "' + ExePath + '" --name "' + Name + '" --if-missing --quiet';
    if Exec(Cli, Params, '', SW_HIDE, ewWaitUntilTerminated, ResultCode) then
    begin
      if ResultCode = 0 then
        Log('Add to ScnLauncher: done (' + ExePath + ').')
      else
        Log('Add to ScnLauncher: ScnLauncher.Cli.exe exit code ' + IntToStr(ResultCode) + ' (' + ExePath + ').');
    end
    else
      Log('Add to ScnLauncher: could not start ' + Cli + ' (' + SysErrorMessage(ResultCode) + ').');
  except
    Log('Add to ScnLauncher: unexpected error: ' + GetExceptionMessage);
  end;
end;

#ifndef ScnOwnCurStepChanged
procedure CurStepChanged(CurStep: TSetupStep);
begin
  if CurStep = ssPostInstall then ScnAddToScnLauncherPostInstall();
end;
#endif