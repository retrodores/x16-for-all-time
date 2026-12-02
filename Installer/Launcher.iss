#define AppName "X16 For All Time (Bundled Programs Draft)"
#define AppVersion "1.0.9"
#define BinDir "..\Launcher\bin\Release"

[Setup]
AppId=CommanderX16BundledProgramsDraft
AppName={#AppName}
AppVersion={#AppVersion}
AppPublisher=Retrodores
AppPublisherURL=https://github.com/retrodores/x16-for-all-time
DefaultDirName={localappdata}\Programs\X16ForAllTime-BundledProgramsDraft
UsePreviousAppDir=no
DefaultGroupName={#AppName}
UsePreviousGroup=no
DisableProgramGroupPage=yes
PrivilegesRequired=lowest
MinVersion=10.0
CloseApplications=yes
OutputDir=..\dist
OutputBaseFilename=X16ForAllTime-{#AppVersion}-BundledPrograms-Draft-Setup
Compression=lzma2
SolidCompression=yes
WizardStyle=modern
SetupIconFile=..\Assets\retrodores.ico
WizardImageFile=..\Assets\retrodores-wizard.bmp
WizardSmallImageFile=..\Assets\retrodores-wizard-small.bmp
UninstallDisplayIcon={app}\X16ForAllTime.exe

[Files]
Source: "{#BinDir}\X16ForAllTime.exe"; DestDir: "{app}"; Flags: ignoreversion
Source: "{#BinDir}\X16ForAllTime.exe.config"; DestDir: "{app}"; Flags: ignoreversion
Source: "{#BinDir}\X16.ps1"; DestDir: "{app}"; Flags: ignoreversion
Source: "{#BinDir}\DiagnosticKits\*"; DestDir: "{app}\DiagnosticKits"; Flags: ignoreversion recursesubdirs

[Icons]
Name: "{group}\{#AppName}"; Filename: "{app}\X16ForAllTime.exe"

[Run]
Filename: "{app}\X16ForAllTime.exe"; Description: "Open {#AppName}"; Flags: nowait postinstall skipifsilent

[Code]
function InitializeSetup(): Boolean;
var
  Release: Cardinal;
begin
  Result := RegQueryDWordValue(HKLM32, 'SOFTWARE\Microsoft\NET Framework Setup\NDP\v4\Full', 'Release', Release) and (Release >= 528040);
  if not Result then
    MsgBox('Install Microsoft .NET Framework 4.8 or later, then run this setup again.', mbError, MB_OK);
end;
