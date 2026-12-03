[Setup]
AppId=X16ForAllTimeAvaloniaPreview
AppName=X16 For All Time Avalonia Preview
AppVersion=1.1.0-preview.1
AppPublisher=Retrodores
DefaultDirName={localappdata}\Programs\X16ForAllTimeAvaloniaPreview
DefaultGroupName=X16 For All Time Avalonia Preview
DisableProgramGroupPage=yes
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
MinVersion=10.0.19045
OutputDir=..\dist
OutputBaseFilename=X16ForAllTime-1.1.0-preview.1-Setup
SetupIconFile=..\Assets\retrodores.ico
Compression=lzma2
SolidCompression=yes
WizardStyle=modern

[Files]
Source: "..\AvaloniaPreview\publish\win-x64\*"; DestDir: "{app}"; Flags: recursesubdirs ignoreversion

[Icons]
Name: "{group}\Run once"; Filename: "{app}\X16ForAllTime-AvaloniaPreview.exe"

[Run]
Filename: "{app}\X16ForAllTime-AvaloniaPreview.exe"; Description: "Open the Avalonia preview"; Flags: nowait postinstall skipifsilent
