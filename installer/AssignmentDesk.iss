#ifndef ReleaseVersion
  #error ReleaseVersion must be set by Build-Installer.ps1.
#endif
#ifndef AppBinary
  #error AppBinary must be set by Build-Installer.ps1.
#endif

[Setup]
AppId={{48DB6435-57E3-45F1-A7F8-59329DB011BF}
AppName=Assignment Desk
AppVersion={#ReleaseVersion}
AppPublisher=Assignment Desk
DefaultDirName={localappdata}\Programs\Assignment Desk
DefaultGroupName=Assignment Desk
DisableProgramGroupPage=yes
PrivilegesRequired=lowest
MinVersion=10.0
UninstallDisplayIcon={app}\AssignmentDesk.exe
SetupIconFile=..\AssignmentDesk.ico
VersionInfoVersion={#ReleaseVersion}
VersionInfoDescription=Assignment Desk Setup
OutputBaseFilename=AssignmentDesk-Setup-v{#ReleaseVersion}
Compression=lzma2
SolidCompression=yes
WizardStyle=modern
CloseApplications=yes
RestartApplications=no

[Files]
Source: "{#AppBinary}"; DestDir: "{app}"; DestName: "AssignmentDesk.exe"; Flags: ignoreversion

[Tasks]
Name: "desktopicon"; Description: "Create a desktop shortcut"; Flags: unchecked

[Icons]
Name: "{autoprograms}\Assignment Desk"; Filename: "{app}\AssignmentDesk.exe"; WorkingDir: "{app}"
Name: "{autodesktop}\Assignment Desk"; Filename: "{app}\AssignmentDesk.exe"; WorkingDir: "{app}"; Tasks: desktopicon

[Run]
Filename: "{app}\AssignmentDesk.exe"; Description: "Open Assignment Desk"; Flags: nowait postinstall skipifsilent

[Code]
function InitializeSetup(): Boolean;
begin
  Result := IsDotNetInstalled(net48, 0);
  if not Result then
    SuppressibleMsgBox('Assignment Desk requires .NET Framework 4.8 or later. Enable or install it, then run Setup again.', mbError, MB_OK, IDOK);
end;
