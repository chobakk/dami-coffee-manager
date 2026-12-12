; Dami café manager — one setup file for Windows 7 (64-bit SP1).
; Installs what Windows 7 is missing (Visual C++, KB3063858) only if needed, then Dami with its own WebView2 109 and shortcuts.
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
SetupLogging=yes

[Languages]
Name: "en"; MessagesFile: "compiler:Default.isl"

[Tasks]
Name: "desktopicon"; Description: "Create a desktop shortcut"; GroupDescription: "Shortcuts:"

[Dirs]
Name: "{app}"; Permissions: users-modify

[Files]
Source: "..\out\setup\DamiCafe-win7.exe"; DestDir: "{app}"; DestName: "DamiCafe.exe"; Flags: ignoreversion
; the Windows C runtime next to the program, so Dami starts even if Windows 7 never got it (api-ms-win-crt-*.dll)
Source: "prereqs\ucrt\*.dll"; DestDir: "{app}"; Flags: ignoreversion
; Windows 7 fixes stay in {app}\redist so Dami can apply them itself later if needed
Source: "prereqs\Windows6.1-KB2999226-x64.msu"; DestDir: "{app}\redist"; Flags: ignoreversion
Source: "fix-win7.cmd"; DestDir: "{app}\redist"; Flags: ignoreversion
Source: "prereqs\vc_redist.x64.exe"; DestDir: "{tmp}"; Flags: deleteafterinstall
Source: "prereqs\Windows6.1-KB3063858-x64.msu"; DestDir: "{app}\redist"; Flags: ignoreversion
; the browser engine for the window: Microsoft WebView2 109 (last for Windows 7) as a private copy, no Edge install
Source: "prereqs\WebView2\*"; DestDir: "{app}\WebView2"; Flags: ignoreversion recursesubdirs createallsubdirs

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

function GetModuleHandle(name: String): THandle; external 'GetModuleHandleW@kernel32.dll stdcall';
function GetProcAddress(module: THandle; name: AnsiString): THandle; external 'GetProcAddress@kernel32.dll stdcall';

{ KB2533623/KB3063858 add AddDllDirectory to Windows 7; .NET cannot start without it }
function HasDllDirectoryFix(): Boolean;
begin
  Result := GetProcAddress(GetModuleHandle('kernel32.dll'), 'AddDllDirectory') <> 0;
end;

procedure CurStepChanged(CurStep: TSetupStep);
var hadFix: Boolean;
begin
  if CurStep = ssPostInstall then
  begin
    if (GetWindowsVersion shr 16) = $0601 then
    begin
      hadFix := HasDllDirectoryFix();
      Log('AddDllDirectory before: ' + IntToStr(Ord(hadFix)));
      RunStep('Windows 7 updates (KB2999226, KB3063858)', ExpandConstant('{cmd}'), '/c "' + ExpandConstant('{app}\redist\fix-win7.cmd') + '"');
      if not hadFix then Restart := True;   { the fix only takes effect after a restart }
    end;
    if not HasVcRuntime() then
      RunStep('Visual C++ runtime', ExpandConstant('{tmp}\vc_redist.x64.exe'), '/install /quiet /norestart');
  end;
end;
