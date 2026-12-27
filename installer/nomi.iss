#define AppName "Nomi"
#define AppVersion GetEnv("NOMI_VERSION")
#define AppPublisher "Nyne Technologies"
#define AppExe "Nomi.WinUI.exe"
#define SourceDir "..\artifacts\Nomi-win-x64"

[Setup]
AppId={{7D1B4C8E-3A6F-4E2B-9C1D-5F0A2B8E6C31}
AppMutex=Nyne.Nomi.Instance
AppName={#AppName}
AppVersion={#AppVersion}
AppPublisher={#AppPublisher}
DefaultDirName={autopf}\{#AppName}
DefaultGroupName={#AppName}
UninstallDisplayIcon={app}\{#AppExe}
SetupIconFile=..\Nomi.WinUI\Assets\nomi.ico
AppVerName={#AppName} {#AppVersion}
VersionInfoVersion={#AppVersion}
VersionInfoDescription={#AppName} - Nyne Technologies
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
PrivilegesRequired=lowest
PrivilegesRequiredOverridesAllowed=dialog
OutputDir=..\artifacts
OutputBaseFilename=Nomi-Setup-{#AppVersion}
Compression=lzma2/ultra64
SolidCompression=yes
WizardStyle=modern
DisableProgramGroupPage=yes
MinVersion=10.0.18362

[Languages]
Name: "french"; MessagesFile: "compiler:Languages\French.isl"; LicenseFile: "..\EULA.md"
Name: "english"; MessagesFile: "compiler:Default.isl"; LicenseFile: "..\EULA.en.md"

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"

[Files]
Source: "{#SourceDir}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

; The downloaded models (about 11 GB) are not user data: they leave with the application.
[UninstallDelete]
Type: filesandordirs; Name: "{localappdata}\Nyne\Nomi\models"

[Icons]
Name: "{group}\{#AppName}"; Filename: "{app}\{#AppExe}"; IconFilename: "{app}\Assets\nomi.ico"
Name: "{group}\{cm:UninstallProgram,{#AppName}}"; Filename: "{uninstallexe}"
Name: "{autodesktop}\{#AppName}"; Filename: "{app}\{#AppExe}"; IconFilename: "{app}\Assets\nomi.ico"; Tasks: desktopicon

[Registry]
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueName: "Nomi"; ValueType: none; Flags: uninsdeletevalue dontcreatekey

[Run]
Filename: "{app}\{#AppExe}"; Description: "{cm:LaunchProgram,{#AppName}}"; Flags: nowait postinstall skipifsilent
