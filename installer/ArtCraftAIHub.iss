#ifndef MyAppVersion
  #define MyAppVersion "2.8.0"
#endif

#ifndef PublishDir
  #define PublishDir "..\dist-portable"
#endif

[Setup]
AppId={{7B6F19C3-4E2A-4D88-9F1C-8A91E7F0B280}
AppName=ArtCraft AI Hub
AppVersion={#MyAppVersion}
AppVerName=ArtCraft AI Hub v{#MyAppVersion}
AppPublisher=Gimm17 / ArtCraft Studio
AppPublisherURL=https://github.com/Gimm17/ArtCraft-AI-Hub
AppSupportURL=https://github.com/Gimm17/ArtCraft-AI-Hub/issues
AppUpdatesURL=https://github.com/Gimm17/ArtCraft-AI-Hub/releases
DefaultDirName={localappdata}\ArtCraftAIHub
DefaultGroupName=ArtCraft AI Hub
DisableProgramGroupPage=yes
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
OutputDir=Output
OutputBaseFilename=ArtCraft-AI-Hub-Setup-v{#MyAppVersion}
SetupIconFile=..\icon.ico
UninstallDisplayIcon={app}\ArtCraftAIHub.exe
Compression=lzma2/ultra64
SolidCompression=yes
WizardStyle=modern

[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"

[Files]
Source: "{#PublishDir}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{group}\ArtCraft AI Hub"; Filename: "{app}\ArtCraftAIHub.exe"; IconFilename: "{app}\icon.ico"
Name: "{group}\Start Gemini Web MCP Proxy"; Filename: "{app}\Start_Gemini_Web_MCP.bat"
Name: "{group}\Uninstall ArtCraft AI Hub"; Filename: "{uninstallexe}"
Name: "{autodesktop}\ArtCraft AI Hub"; Filename: "{app}\ArtCraftAIHub.exe"; IconFilename: "{app}\icon.ico"; Tasks: desktopicon

[Run]
Filename: "{app}\ArtCraftAIHub.exe"; Description: "{cm:LaunchProgram,ArtCraft AI Hub}"; Flags: nowait postinstall skipifsilent
