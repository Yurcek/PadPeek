; Installer di PadPeek (Inno Setup 6). Compilalo con installer\build.ps1.

#ifndef AppVersion
  #define AppVersion "0.1.0"
#endif
#define AppName "PadPeek"
#define AppExe "PadPeek.exe"

[Setup]
AppId={{8F3C2A51-6B1E-4D7A-9C2E-5A4B3D2F1E07}
AppName={#AppName}
AppVersion={#AppVersion}
AppVerName={#AppName} {#AppVersion}
AppPublisher={#AppName}
; Per utente, senza amministratore: coerente con la voce Run in HKCU usata dall'app.
PrivilegesRequired=lowest
DefaultDirName={localappdata}\Programs\{#AppName}
DisableProgramGroupPage=yes
DisableDirPage=auto
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0
; L'istanza in esecuzione viene chiusa dal codice in fondo (PadPeek.exe --exit).
CloseApplications=yes
UninstallDisplayIcon={app}\{#AppExe}
SetupIconFile=..\src\PadPeek\Assets\PadPeek.ico
UninstallDisplayName={#AppName}
OutputDir=..\publish\installer
OutputBaseFilename=PadPeek-Setup-{#AppVersion}
Compression=lzma2/max
SolidCompression=yes
WizardStyle=modern

[Languages]
Name: "it"; MessagesFile: "compiler:Languages\Italian.isl"
Name: "en"; MessagesFile: "compiler:Default.isl"

[CustomMessages]
it.StartupTask=Avvia PadPeek all'avvio di Windows (nell'area di notifica)
en.StartupTask=Start PadPeek with Windows (in the notification area)
it.OptionsGroup=Opzioni:
en.OptionsGroup=Options:
it.CloseFailed=Impossibile chiudere PadPeek. Chiudilo dall'area di notifica e riprova.
en.CloseFailed=Could not close PadPeek. Exit it from the notification area and try again.

[Tasks]
; Senza il flag "unchecked" la casella è selezionata di default.
Name: "startup"; Description: "{cm:StartupTask}"; GroupDescription: "{cm:OptionsGroup}"
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"; Flags: unchecked

[Files]
Source: "..\publish\app\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{autoprograms}\{#AppName}"; Filename: "{app}\{#AppExe}"
Name: "{autodesktop}\{#AppName}"; Filename: "{app}\{#AppExe}"; Tasks: desktopicon

[Registry]
; Stessa voce che scrive l'app (Services\StartupService.cs), così la levetta
; "Avvia con Windows" nelle Impostazioni resta allineata.
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueType: string; ValueName: "PadPeek"; ValueData: """{app}\{#AppExe}"" --tray"; Flags: uninsdeletevalue; Tasks: startup

[Run]
Filename: "{app}\{#AppExe}"; Description: "{cm:LaunchProgram,{#AppName}}"; Flags: nowait postinstall skipifsilent

[Code]
const
  AppMutexName = 'PadPeek.SingleInstance';

// Chiude PadPeek se è aperto: prima in modo pulito (salva statistiche e impostazioni),
// poi, come ultima risorsa, terminando il processo.
function CloseRunningApp(const Dir: String): Boolean;
var
  ResultCode, I: Integer;
begin
  Result := True;
  if not CheckForMutexes(AppMutexName) then Exit;

  if FileExists(Dir + '\{#AppExe}') then
    Exec(Dir + '\{#AppExe}', '--exit', '', SW_HIDE, ewWaitUntilTerminated, ResultCode);
  for I := 1 to 50 do
  begin
    if not CheckForMutexes(AppMutexName) then Exit;
    Sleep(100);
  end;

  Exec(ExpandConstant('{sys}\taskkill.exe'), '/F /IM {#AppExe}', '', SW_HIDE, ewWaitUntilTerminated, ResultCode);
  for I := 1 to 20 do
  begin
    if not CheckForMutexes(AppMutexName) then Exit;
    Sleep(100);
  end;
  Result := False;
end;

function PrepareToInstall(var NeedsRestart: Boolean): String;
begin
  Result := '';
  if not CloseRunningApp(ExpandConstant('{app}')) then
    Result := CustomMessage('CloseFailed');
end;

function InitializeUninstall(): Boolean;
begin
  Result := CloseRunningApp(ExpandConstant('{app}'));
  if not Result then
    MsgBox(CustomMessage('CloseFailed'), mbError, MB_OK);
end;

procedure CurStepChanged(CurStep: TSetupStep);
begin
  // Casella deselezionata (anche in un aggiornamento): togli un eventuale avvio automatico.
  if (CurStep = ssPostInstall) and not WizardIsTaskSelected('startup') then
    RegDeleteValue(HKEY_CURRENT_USER, 'Software\Microsoft\Windows\CurrentVersion\Run', 'PadPeek');
end;
