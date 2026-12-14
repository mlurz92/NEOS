[Setup]
AppId=NEOS.Preview
AppName=NEOS Preview
AppVersion=1.1.0-preview.10
DefaultDirName={localappdata}\Programs\NEOS-Preview
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
DisableProgramGroupPage=yes
SetupIconFile=Assets\icon.ico
UninstallDisplayIcon={app}\NEOS.exe
OutputDir=.
OutputBaseFilename=NEOS_Setup_1.1.0-preview.10_win-x64
Compression=lzma2/fast
SolidCompression=yes
WizardStyle=modern
[Languages]
Name: "de"; MessagesFile: "compiler:Languages\German.isl"
[Files]
Source: "out\NEOS.json"; DestDir: "{app}"; Flags: onlyifdoesntexist uninsneveruninstall
Source: "out\*"; Excludes: "NEOS.json"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs
[Icons]
Name: "{userdesktop}\NEOS Preview"; Filename: "{app}\NEOS.exe"; WorkingDir: "{app}"; IconFilename: "{app}\NEOS.exe"
Name: "{userprograms}\NEOS Preview"; Filename: "{app}\NEOS.exe"; WorkingDir: "{app}"; IconFilename: "{app}\NEOS.exe"
