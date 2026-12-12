; Dami café manager — one setup file for Windows 7 (64-bit SP1).
; Installs what Windows 7 is missing (Visual C++, KB3063858, WebView2 109) only if needed, then Dami with shortcuts.
; Build: iscc /DAppVersion=1.2.2 DamiSetup-win7.iss   (expects ..\out\setup\DamiCafe-win7.exe and prereqs\*)
#ifndef AppVersion
  #define AppVersion "0.0.0"
#endif

[Setup]
AppId={{6C2F7B1E-4B7A-4E0C-9D0E-DA41CAFE0007}
AppName=Dami Cafe Manager
AppVerName=Dami Cafe Manager {#AppVersion} (Windows 7)
AppVersion={#AppVersion}
AppPublisher=Dami
; a folder the app can write to: cafe.db, backups and self-updates live next to DamiCafe.exe
DefaultDirName=C:\Dami
DisableProgramGroupPage=yes
PrivilegesRequired=admin
ArchitecturesAllowed=x64
ArchitecturesInstallIn64BitMode=x64
MinVersion=6.1sp1
OutputDir=..\out\setup
OutputBaseFilename=DamiSetup-win7
SetupIconFile=..\dami.ico
UninstallDisplayIcon={app}\DamiCafe.exe
WizardStyle=modern
Compression=lzma2/max
SolidCompression=yes
CloseApplications=yes

[Languages]
Name: "en"; MessagesFile: "compiler:Default.isl"

[Tasks]
Name: "desktopicon"; Description: "Create a desktop shortcut"; GroupDescription: "Shortcuts:"

[Dirs]
Name: "{app}"; Permissions: users-modify

[Files]
Source: "..\out\setup\DamiCafe-win7.exe"; DestDir: "{app}"; DestName: "DamiCafe.exe"; Flags: ignoreversion
Source: "prereqs\vc_redist.x64.exe"; DestDir: "{tmp}"; Flags: deleteafterinstall
Source: "prereqs\Windows6.1-KB3063858-x64.msu"; DestDir: "{tmp}"; Flags: deleteafterinstall
Source: "prereqs\WebView2Runtime-109-x64.exe"; DestDir: "{tmp}"; Flags: deleteafterinstall

[Icons]
Name: "{autoprograms}\Dami Cafe Manager"; Filename: "{app}\DamiCafe.exe"; WorkingDir: "{app}"
Name: "{autodesktop}\Dami Cafe Manager"; Filename: "{app}\DamiCafe.exe"; WorkingDir: "{app}"; Tasks: desktopicon

[Run]
Filename: "{app}\DamiCafe.exe"; WorkingDir: "{app}"; Description: "Open Dami now"; Flags: nowait postinstall skipifsilent; Check: not NeedRestart

[Code]
var Restart: Boolean;

function NeedRestart(): Boolean; begin Result := Restart; end;

function HasVcRuntime(): Boolean;
var v: Cardinal;
begin
  Result := RegQueryDWordValue(HKLM64, 'SOFTWARE\Microsoft\VisualStudio\14.0\VC\Runtimes\x64', 'Installed', v) and (v = 1)
            and FileExists(ExpandConstant('{sys}\ucrtbase.dll'));
end;

function HasWebView2(): Boolean;
var pv: String;
begin
  Result := (RegQueryStringValue(HKLM32, 'SOFTWARE\Microsoft\EdgeUpdate\Clients\{F3017226-FE2A-4295-8BDF-00C3A9A7E4C5}', 'pv', pv) and (pv <> '') and (pv <> '0.0.0.0'))
         or (RegQueryStringValue(HKCU, 'Software\Microsoft\EdgeUpdate\Clients\{F3017226-FE2A-4295-8BDF-00C3A9A7E4C5}', 'pv', pv) and (pv <> '') and (pv <> '0.0.0.0'));
end;

procedure RunStep(const what, exe, params: String);
var code: Integer;
begin
  WizardForm.StatusLabel.Caption := 'Installing ' + what + '...';
  if Exec(exe, params, '', SW_HIDE, ewWaitUntilTerminated, code) then
  begin
    Log(what + ' exit code ' + IntToStr(code));
    if (code = 3010) or (code = 1641) then Restart := True;
  end
  else Log(what + ' could not start: ' + SysErrorMessage(code));
end;

procedure CurStepChanged(CurStep: TSetupStep);
begin
  if CurStep = ssPostInstall then
  begin
    if not HasVcRuntime() then
      RunStep('Visual C++ runtime', ExpandConstant('{tmp}\vc_redist.x64.exe'), '/install /quiet /norestart');
    if (GetWindowsVersion shr 16) = $0601 then   { Windows 7 only; already installed returns a harmless code }
      RunStep('Windows update KB3063858', ExpandConstant('{sys}\wusa.exe'), '"' + ExpandConstant('{tmp}\Windows6.1-KB3063858-x64.msu') + '" /quiet /norestart');
    if not HasWebView2() then
      RunStep('Microsoft Edge WebView2', ExpandConstant('{tmp}\WebView2Runtime-109-x64.exe'), '/silent /install');
  end;
end;
