; Installer di PadPeek (Inno Setup 6). Compilalo con installer\build.ps1.

#ifndef AppVersion
  #define AppVersion "1.0.0"
#endif
#ifndef AppArch
  #define AppArch "x64"
#endif
#define AppName "PadPeek"
#define AppExe "PadPeek.exe"

[Setup]
AppId={{8F3C2A51-6B1E-4D7A-9C2E-5A4B3D2F1E07}
AppName={#AppName}
AppVersion={#AppVersion}
AppVerName={#AppName} {#AppVersion}
AppPublisher={#AppName}
; Product name and version in the file properties (SignPath checks them when signing).
VersionInfoProductName={#AppName}
VersionInfoVersion={#AppVersion}
VersionInfoProductVersion={#AppVersion}
; Per utente, senza amministratore: coerente con la voce Run in HKCU usata dall'app.
PrivilegesRequired=lowest
DefaultDirName={localappdata}\Programs\{#AppName}
DisableProgramGroupPage=yes
DisableDirPage=auto
; One installer per architecture (build.ps1 -Arch). x64 also runs on ARM64 Windows 11 under emulation;
; x86 runs everywhere.
#if AppArch == "arm64"
ArchitecturesAllowed=arm64
ArchitecturesInstallIn64BitMode=arm64
#elif AppArch == "x64"
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
#elif AppArch != "x86"
  #error AppArch must be x64, x86 or arm64
#endif
MinVersion=10.0
; L'istanza in esecuzione viene chiusa dal codice in fondo (PadPeek.exe --exit).
CloseApplications=yes
UninstallDisplayIcon={app}\{#AppExe}
SetupIconFile=..\src\PadPeek\Assets\PadPeek.ico
UninstallDisplayName={#AppName}
OutputDir=..\publish\installer
OutputBaseFilename=PadPeek-Setup-{#AppVersion}-{#AppArch}
Compression=lzma2/max
SolidCompression=yes
WizardStyle=modern
ShowLanguageDialog=auto

[Languages]
; Setup picks the one matching Windows (ShowLanguageDialog=auto); the app itself follows Windows too.
Name: "en"; MessagesFile: "compiler:Default.isl"
Name: "it"; MessagesFile: "compiler:Languages\Italian.isl"
Name: "fr"; MessagesFile: "compiler:Languages\French.isl"
Name: "es"; MessagesFile: "compiler:Languages\Spanish.isl"
Name: "de"; MessagesFile: "compiler:Languages\German.isl"
; No official Simplified Chinese file in Inno Setup: ours is layered on English for anything it lacks.
Name: "zh"; MessagesFile: "compiler:Default.isl,Languages\ChineseSimplified.isl"
Name: "ja"; MessagesFile: "compiler:Languages\Japanese.isl"
Name: "ru"; MessagesFile: "compiler:Languages\Russian.isl"

[CustomMessages]
en.StartupTask=Start PadPeek with Windows (in the notification area)
it.StartupTask=Avvia PadPeek all'avvio di Windows (nell'area di notifica)
fr.StartupTask=Lancer PadPeek avec Windows (dans la zone de notification)
es.StartupTask=Iniciar PadPeek con Windows (en el área de notificación)
de.StartupTask=PadPeek mit Windows starten (im Infobereich)
zh.StartupTask=开机时启动 PadPeek（在通知区域中）
ja.StartupTask=Windows の起動時に PadPeek を開始する（通知領域）
ru.StartupTask=Запускать PadPeek вместе с Windows (в области уведомлений)
en.OptionsGroup=Options:
it.OptionsGroup=Opzioni:
fr.OptionsGroup=Options :
es.OptionsGroup=Opciones:
de.OptionsGroup=Optionen:
zh.OptionsGroup=选项：
ja.OptionsGroup=オプション：
ru.OptionsGroup=Параметры:
en.CloseFailed=Could not close PadPeek. Exit it from the notification area and try again.
it.CloseFailed=Impossibile chiudere PadPeek. Chiudilo dall'area di notifica e riprova.
fr.CloseFailed=Impossible de fermer PadPeek. Quittez-le depuis la zone de notification et réessayez.
es.CloseFailed=No se ha podido cerrar PadPeek. Ciérralo desde el área de notificación e inténtalo de nuevo.
de.CloseFailed=PadPeek konnte nicht beendet werden. Beenden Sie es über den Infobereich und versuchen Sie es erneut.
zh.CloseFailed=无法关闭 PadPeek。请从通知区域退出它，然后重试。
ja.CloseFailed=PadPeek を終了できませんでした。通知領域から終了してから、もう一度お試しください。
ru.CloseFailed=Не удалось закрыть PadPeek. Закройте его из области уведомлений и повторите попытку.

[Tasks]
; Senza il flag "unchecked" la casella è selezionata di default.
Name: "startup"; Description: "{cm:StartupTask}"; GroupDescription: "{cm:OptionsGroup}"
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"; Flags: unchecked

[Files]
Source: "..\publish\app-{#AppArch}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{autoprograms}\{#AppName}"; Filename: "{app}\{#AppExe}"
Name: "{autodesktop}\{#AppName}"; Filename: "{app}\{#AppExe}"; Tasks: desktopicon

[Registry]
; Stessa voce che scrive l'app (Services\StartupService.cs), così la levetta
; "Avvia con Windows" nelle Impostazioni resta allineata.
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueType: string; ValueName: "PadPeek"; ValueData: """{app}\{#AppExe}"" --tray"; Flags: uninsdeletevalue; Tasks: startup

[Run]
Filename: "{app}\{#AppExe}"; Description: "{cm:LaunchProgram,{#AppName}}"; Flags: nowait postinstall skipifsilent
; In-app update (PadPeek runs the setup with /VERYSILENT /UPDATE=1): start the new version again.
Filename: "{app}\{#AppExe}"; Flags: nowait; Check: IsUpdate

[Code]
const
  AppMutexName = 'PadPeek.SingleInstance';

function IsUpdate: Boolean;
begin
  Result := ExpandConstant('{param:UPDATE|0}') = '1';
end;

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
