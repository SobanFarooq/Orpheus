#ifndef AppVersion
  #error Define AppVersion using release.ps1
#endif
#ifndef Payload
  #error Define Payload using release.ps1
#endif

[Setup]
AppId={{19F13080-083E-4537-B089-E81CA4D0EC36}
AppName=Orpheus
AppVersion={#AppVersion}
AppPublisher=Soban Farooq
AppPublisherURL=https://github.com/SobanFarooq/Orpheus
AppSupportURL=https://github.com/SobanFarooq/Orpheus/issues
AppUpdatesURL=https://github.com/SobanFarooq/Orpheus/releases
VersionInfoVersion={#AppVersion}.0
VersionInfoDescription=Orpheus for Windows
DefaultDirName={localappdata}\Programs\Orpheus
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0.17763
WizardStyle=modern
DisableProgramGroupPage=yes
DisableDirPage=no
SetupIconFile=..\assets\Orpheus.ico
UninstallDisplayIcon={app}\Orpheus.exe
OutputDir=..\artifacts\release
OutputBaseFilename=Orpheus-Setup-{#AppVersion}-x64
Compression=lzma2/max
SolidCompression=yes
CloseApplications=yes
RestartApplications=no
ChangesAssociations=yes

[Tasks]
Name: "desktopicon"; Description: "Create a desktop shortcut"; Flags: unchecked
Name: "openwith"; Description: "Show Orpheus in the Windows Open with menu"; Flags: unchecked

[Files]
Source: "{#Payload}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{userprograms}\Orpheus"; Filename: "{app}\Orpheus.exe"; WorkingDir: "{app}"
Name: "{userdesktop}\Orpheus"; Filename: "{app}\Orpheus.exe"; WorkingDir: "{app}"; Tasks: desktopicon

[Registry]
Root: HKCU; Subkey: "Software\Classes\Applications\Orpheus.exe"; ValueType: string; ValueName: "FriendlyAppName"; ValueData: "Orpheus"; Flags: uninsdeletekey; Tasks: openwith
Root: HKCU; Subkey: "Software\Classes\Applications\Orpheus.exe\shell\open\command"; ValueType: string; ValueData: """{app}\Orpheus.exe"" ""%1"""; Tasks: openwith

[Run]
Filename: "{app}\Orpheus.exe"; Description: "Launch Orpheus"; Flags: nowait postinstall skipifsilent
