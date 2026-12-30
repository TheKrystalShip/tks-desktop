; The setup program of the app, compiled by scripts/installer.sh with Inno Setup:
;   ISCC /DVersion=<version> /DFrom=<the folder bundle.sh filled> /DWebView=<Microsoft's MicrosoftEdgeWebview2Setup.exe> [/DUninstaller=<folder>] setup.iss
; or by .github/workflows/release.yml. With Uninstaller the first run leaves the uninstaller in that folder to be signed, and the next one takes it from there.
; It installs for the person who runs it, so Windows asks for no administrator. The models, llama.cpp and what hears and speaks are not in it: the app gets them on its first start.

#define Name "TKS Desktop"
; What the folder, the entry that starts it with Windows and the app's mutex are called on every computer that has it (src/Desktop/Windows/App).
#define Kept "TKS Assistant"
#define Program "tks-desktop.exe"
; The class of the app's own window (src/Desktop/Windows/App/AppWindow.cs).
#define Window "TksDesktopApp"
#define Id "{8E0B5C0B-3C1C-4F0F-9E43-6D3B0B7C5A17}"

#ifndef Icon
  #define Icon "..\..\src\Desktop\app.ico"
#endif

[Setup]
AppId={{#Id}
AppName={#Name}
AppVersion={#Version}
AppVerName={#Name} {#Version}
AppPublisher=TheKrystalShip
VersionInfoVersion={#Version}
VersionInfoProductTextVersion={#Version}
PrivilegesRequired=lowest
DefaultDirName={autopf}\{#Kept}
DisableProgramGroupPage=yes
DisableReadyPage=yes
MinVersion=10.0.19041
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
WizardStyle=modern
SetupIconFile={#Icon}
UninstallDisplayIcon={app}\{#Program}
UninstallDisplayName={#Name}
OutputBaseFilename=TKS-Desktop-Setup-{#Version}
Compression=lzma2/max
SolidCompression=yes
CloseApplications=force
RestartApplications=no
#ifdef Uninstaller
SignedUninstaller=yes
SignedUninstallerDir={#Uninstaller}
#endif

[Tasks]
Name: desktop; Description: "Create a desktop shortcut"
Name: startup; Description: "Start with Windows"; Flags: unchecked

[InstallDelete]
; It says that all of the app is there, so it goes first and comes last (CurStepChanged). Without it the app has a setup program that was cut off do its work again (src/Desktop/App/Updates.cs).
Type: files; Name: "{app}\installed"
; Files a setup that was cut off had not named yet.
Type: files; Name: "{app}\is-*.tmp"
; What an older version had and this one has not would stay among the new files.
Type: filesandordirs; Name: "{app}\harness"
Type: filesandordirs; Name: "{app}\front"
Type: filesandordirs; Name: "{app}\voice"
Type: filesandordirs; Name: "{app}\voice-page"

[Files]
Source: "{#From}\*"; DestDir: "{app}"; Flags: recursesubdirs ignoreversion
Source: "{#WebView}"; DestDir: "{tmp}"; DestName: "webview.exe"; Flags: deleteafterinstall; Check: NoWebView

[Icons]
Name: "{autoprograms}\{#Name}"; Filename: "{app}\{#Program}"; Comment: "Talk to this computer"
Name: "{autodesktop}\{#Name}"; Filename: "{app}\{#Program}"; Comment: "Talk to this computer"; Tasks: desktop; Check: IsNew

[Registry]
; The app's settings have the same switch, and write the same value.
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueType: string; ValueName: "{#Kept}"; ValueData: """{app}\{#Program}"""; Tasks: startup; Check: IsNew

[UninstallDelete]
Type: files; Name: "{app}\installed"
Type: files; Name: "{app}\is-*.tmp"
; One that was renamed is not in the list of what was installed.
Type: files; Name: "{autodesktop}\{#Name}.lnk"

[Run]
Filename: "{tmp}\webview.exe"; Parameters: "/silent /install"; StatusMsg: "Installing Microsoft Edge WebView2..."; Check: NoWebView
Filename: "{app}\{#Program}"; Description: "Start {#Name}"; Flags: nowait postinstall skipifsilent
; The app that updates itself is started again.
Filename: "{app}\{#Program}"; Flags: nowait; Check: StartsApp

[Code]
var
  New: Boolean;

function InitializeSetup: Boolean;
begin
  New := not RegKeyExists(HKCU, 'Software\Microsoft\Windows\CurrentVersion\Uninstall\{#Id}_is1');
  Result := True;
end;

{ Shortcuts and starting with Windows are chosen once. A newer version leaves both as the person has them by then. }
function IsNew: Boolean;
begin
  Result := New;
end;

{ What the app starts a newer setup with (src/Desktop/Windows/App/WindowsApp.cs). }
function StartsApp: Boolean;
begin
  Result := ExpandConstant('{param:startapp|0}') = '1';
end;

{ The last page before anything is done says so. }
procedure CurPageChanged(Page: Integer);
begin
  if (Page = wpSelectTasks) or ((Page = wpSelectDir) and not New) then
    WizardForm.NextButton.Caption := SetupMessage(msgButtonInstall);
end;

function ShouldSkipPage(Page: Integer): Boolean;
begin
  Result := (Page = wpSelectTasks) and not New;
end;

{ The app is closed as its own menu closes it, which ends all it runs. }
function Closed: Boolean;
var
  Tries: Integer;
begin
  if CheckForMutexes('{#Kept}') then
    PostMessage(FindWindowByClassName('{#Window}'), $10, 0, 0);
  for Tries := 1 to 75 do
    if CheckForMutexes('{#Kept}') then
      Sleep(200);
  Result := not CheckForMutexes('{#Kept}');
end;

function PrepareToInstall(var NeedsRestart: Boolean): String;
begin
  if not Closed then
    Result := '{#Name} is still open. Close it, then try again.';
end;

{ A shortcut of the first name is this app's too, wherever the person kept it. }
procedure Renamed(Folder: String);
begin
  if FileExists(Folder + '\{#Kept}.lnk') then
    if FileExists(Folder + '\{#Name}.lnk') then
      DeleteFile(Folder + '\{#Kept}.lnk')
    else
      RenameFile(Folder + '\{#Kept}.lnk', Folder + '\{#Name}.lnk');
end;

procedure CurStepChanged(Step: TSetupStep);
begin
  if Step <> ssPostInstall then
    Exit;
  Renamed(ExpandConstant('{autoprograms}'));
  Renamed(ExpandConstant('{autodesktop}'));
  SaveStringToFile(ExpandConstant('{app}\installed'), '{#Version}', False);
end;

{ Where Microsoft says that the runtime's version stands. }
function NoWebView: Boolean;
var
  Version, Key: String;
begin
  Key := 'Microsoft\EdgeUpdate\Clients\{F3017226-FE2A-4295-8BDF-00C3A9A7E4C5}';
  Result := not ((RegQueryStringValue(HKLM, 'SOFTWARE\WOW6432Node\' + Key, 'pv', Version) and (Version <> '') and (Version <> '0.0.0.0'))
    or (RegQueryStringValue(HKCU, 'Software\' + Key, 'pv', Version) and (Version <> '') and (Version <> '0.0.0.0')));
end;

function InitializeUninstall: Boolean;
begin
  Result := Closed;
  if not Result then
    SuppressibleMsgBox('{#Name} is still open. Close it, then try again.', mbError, MB_OK, IDOK);
end;

procedure CurUninstallStepChanged(Step: TUninstallStep);
var
  Code: Integer;
begin
  if Step <> usUninstall then
    Exit;
  RegDeleteValue(HKCU, 'Software\Microsoft\Windows\CurrentVersion\Run', '{#Kept}');
  if SuppressibleMsgBox('Delete the downloaded models, the settings and what the assistant remembers as well?', mbConfirmation, MB_YESNO or MB_DEFBUTTON2, IDNO) = IDYES then
  begin
    Exec(ExpandConstant('{app}\{#Program}'), 'remove-models', '', SW_HIDE, ewWaitUntilTerminated, Code);
    DelTree(ExpandConstant('{localappdata}\tks-assistant'), True, True, True);
    DelTree(ExpandConstant('{userappdata}\tks-desktop'), True, True, True);
  end;
end;
