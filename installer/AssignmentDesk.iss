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
SetupIconFile=..\src\AssignmentDesk.ico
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
Source: "Update-AssignmentDesk.ps1"; DestDir: "{app}"; Flags: ignoreversion
#ifdef UpdateRepositoryFile
Source: "{#UpdateRepositoryFile}"; DestDir: "{app}"; DestName: "UpdateRepository.txt"; Flags: ignoreversion
#endif

[Tasks]
Name: "desktopicon"; Description: "Create a desktop shortcut"; Flags: unchecked
Name: "autoupdates"; Description: "Automatically install Assignment Desk updates"

[Icons]
Name: "{autoprograms}\Assignment Desk"; Filename: "{app}\AssignmentDesk.exe"; WorkingDir: "{app}"
Name: "{autodesktop}\Assignment Desk"; Filename: "{app}\AssignmentDesk.exe"; WorkingDir: "{app}"; Tasks: desktopicon

[Run]
Filename: "{sys}\WindowsPowerShell\v1.0\powershell.exe"; Parameters: "-NoProfile -NonInteractive -WindowStyle Hidden -ExecutionPolicy RemoteSigned -File ""{app}\Update-AssignmentDesk.ps1"" -Register"; Tasks: autoupdates; Flags: runhidden
Filename: "{sys}\WindowsPowerShell\v1.0\powershell.exe"; Parameters: "-NoProfile -NonInteractive -WindowStyle Hidden -ExecutionPolicy RemoteSigned -File ""{app}\Update-AssignmentDesk.ps1"" -Unregister"; Tasks: not autoupdates; Flags: runhidden
Filename: "{app}\AssignmentDesk.exe"; Description: "Open Assignment Desk"; Flags: nowait postinstall skipifsilent

[UninstallRun]
Filename: "{sys}\WindowsPowerShell\v1.0\powershell.exe"; Parameters: "-NoProfile -NonInteractive -WindowStyle Hidden -ExecutionPolicy RemoteSigned -File ""{app}\Update-AssignmentDesk.ps1"" -Unregister"; RunOnceId: "RemoveAssignmentDeskUpdateTask"; Flags: runhidden

[Code]
function InitializeSetup(): Boolean;
begin
  Result := IsDotNetInstalled(net48, 0);
  if not Result then
    SuppressibleMsgBox('Assignment Desk requires .NET Framework 4.8 or later. Enable or install it, then run Setup again.', mbError, MB_OK, IDOK);
end;
