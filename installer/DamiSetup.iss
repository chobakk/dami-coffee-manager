; Dami café manager — setup for Windows 10/11 (64-bit). Installs Dami with shortcuts (WebView2 is built into Windows 10/11).
; Build: iscc /DAppVersion=1.2.2 DamiSetup.iss   (expects ..\out\setup\DamiCafe.exe)
#ifndef AppVersion
  #define AppVersion "0.0.0"
#endif

[Setup]
AppId={{6C2F7B1E-4B7A-4E0C-9D0E-DA41CAFE0010}
AppName=Dami Cafe Manager
AppVerName=Dami Cafe Manager {#AppVersion}
AppVersion={#AppVersion}
AppPublisher=Dami
; a folder the app can write to: cafe.db, backups and self-updates live next to DamiCafe.exe
DefaultDirName=C:\Dami
DisableProgramGroupPage=yes
PrivilegesRequired=admin
ArchitecturesAllowed=x64
ArchitecturesInstallIn64BitMode=x64
MinVersion=10.0
OutputDir=..\out\setup
OutputBaseFilename=DamiSetup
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
Source: "..\out\setup\DamiCafe.exe"; DestDir: "{app}"; DestName: "DamiCafe.exe"; Flags: ignoreversion

[Icons]
Name: "{autoprograms}\Dami Cafe Manager"; Filename: "{app}\DamiCafe.exe"; WorkingDir: "{app}"
Name: "{autodesktop}\Dami Cafe Manager"; Filename: "{app}\DamiCafe.exe"; WorkingDir: "{app}"; Tasks: desktopicon

[Run]
Filename: "{app}\DamiCafe.exe"; WorkingDir: "{app}"; Description: "Open Dami now"; Flags: nowait postinstall skipifsilent; Check: not NeedRestart

[Code]
function NeedRestart(): Boolean; begin Result := False; end;
