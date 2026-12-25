#define FoxtranVersion "0.4.14"

[Setup]
AppId={{fe9ae05c-0759-4b73-8623-d174f300c860}}
AppName=Foxtran
AppVersion={#FoxtranVersion}
AppPublisher=adfoxtheme
VersionInfoVersion={#FoxtranVersion}
VersionInfoCompany=adfoxtheme
VersionInfoProductName=Foxtran
VersionInfoProductVersion={#FoxtranVersion}
DefaultDirName={autopf}\Foxtran
DefaultGroupName=Foxtran
DisableProgramGroupPage=yes
OutputDir=..\dist
OutputBaseFilename=Foxtran-Setup
SetupIconFile=..\windows\fox.ico
UninstallDisplayIcon={app}\Foxtran.exe
ArchitecturesAllowed=x64
ArchitecturesInstallIn64BitMode=x64
PrivilegesRequired=admin
WizardStyle=modern
Compression=lzma2/ultra64
SolidCompression=yes

[Tasks]
Name: "desktopicon"; Description: "Create a desktop shortcut"; GroupDescription: "Additional icons:"; Flags: unchecked

[Files]
Source: "..\dist\Foxtran.exe"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\dist\foxtran_core.dll"; DestDir: "{app}"; Flags: ignoreversion skipifsourcedoesntexist

[Icons]
Name: "{autoprograms}\Foxtran"; Filename: "{app}\Foxtran.exe"; WorkingDir: "{app}"
Name: "{autodesktop}\Foxtran"; Filename: "{app}\Foxtran.exe"; WorkingDir: "{app}"; Tasks: desktopicon

[Run]
Filename: "{app}\Foxtran.exe"; Description: "Launch Foxtran"; Flags: nowait postinstall skipifsilent
