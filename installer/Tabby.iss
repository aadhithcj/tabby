#define MyAppName "Tabby"
#define MyAppVersion "0.1.9"
#define MyAppPublisher "Tabby"
#define MyAppExeName "Tabby.Dock.exe"
#define MyAppAumid "Tabby.Dock"

[Setup]
AppId={{8E9F4A2B-6C11-4E53-9B3C-2C8B7D5A4011}
AppName={#MyAppName}
AppVersion={#MyAppVersion}
AppVerName={#MyAppName} {#MyAppVersion}
AppPublisher={#MyAppPublisher}
DefaultDirName={autopf}\{#MyAppName}
DefaultGroupName={#MyAppName}
DisableProgramGroupPage=yes
PrivilegesRequired=admin
PrivilegesRequiredOverridesAllowed=dialog
OutputDir=..\dist
OutputBaseFilename=TabbySetup
SetupIconFile=..\src\app.ico
UninstallDisplayIcon={app}\{#MyAppExeName}
UninstallDisplayName={#MyAppName}
Compression=lzma2
SolidCompression=yes
WizardStyle=modern
CloseApplications=yes
RestartApplications=no
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible

[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"

[Tasks]
Name: "startwithwindows"; Description: "Start Tabby automatically when you sign in to Windows"; GroupDescription: "Startup:"
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"; Flags: unchecked

[Files]
Source: "..\dist\app\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{autoprograms}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"; AppUserModelID: "{#MyAppAumid}"
Name: "{autodesktop}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"; Tasks: desktopicon; AppUserModelID: "{#MyAppAumid}"

[Registry]
Root: HKCU; Subkey: "Software\Tabby\Dock"; ValueType: string; ValueName: "Exe"; ValueData: "{app}\{#MyAppExeName}"; Flags: uninsdeletekey
Root: HKCU; Subkey: "Software\Tabby\Dock"; ValueType: string; ValueName: "InstallDir"; ValueData: "{app}"
Root: HKCU; Subkey: "Software\Tabby\Dock"; ValueType: dword; ValueName: "AutoStart"; ValueData: "1"; Tasks: startwithwindows; Flags: uninsdeletekey
Root: HKCU; Subkey: "Software\Tabby\Dock"; ValueType: dword; ValueName: "AutoStart"; ValueData: "0"; Tasks: not startwithwindows; Flags: uninsdeletekey

[Run]
Filename: "{app}\{#MyAppExeName}"; Description: "{cm:LaunchProgram,{#StringChange(MyAppName, '&', '&&')}}"; Flags: nowait postinstall skipifsilent

[Code]
procedure StopRunningDock;
var
  ExePath: string;
  ResultCode: Integer;
begin
  ExePath := ExpandConstant('{app}\{#MyAppExeName}');
  if FileExists(ExePath) then
  begin
    Exec(ExePath, '--quit', '', SW_HIDE, ewWaitUntilTerminated, ResultCode);
    Sleep(400);
  end;
  Exec('taskkill.exe', '/F /IM {#MyAppExeName}', '', SW_HIDE, ewWaitUntilTerminated, ResultCode);
  Sleep(250);
end;

procedure RemoveStartupEntry;
var
  ResultCode: Integer;
begin
  RegDeleteValue(HKCU, 'Software\Microsoft\Windows\CurrentVersion\Run', 'Tabby Dock');
  Exec('schtasks.exe', '/Delete /TN "Tabby Dock" /F', '', SW_HIDE, ewWaitUntilTerminated, ResultCode);
end;

function XmlEscape(const S: string): string;
begin
  Result := S;
  StringChangeEx(Result, '&', '&amp;', True);
  StringChangeEx(Result, '<', '&lt;', True);
  StringChangeEx(Result, '>', '&gt;', True);
  StringChangeEx(Result, '"', '&quot;', True);
  StringChangeEx(Result, '''', '&apos;', True);
end;

procedure InstallStartupEntry;
var
  ExePath, ExeDir, XmlPath, UserId, RunLevel, Xml, TaskArgs: string;
  ResultCode: Integer;
begin
  ExePath := ExpandConstant('{app}\{#MyAppExeName}');
  ExeDir := ExpandConstant('{app}');
  UserId := GetEnv('USERDOMAIN');
  if UserId <> '' then
    UserId := UserId + '\' + GetUserNameString
  else
    UserId := GetUserNameString;

  if IsAdmin then
    RunLevel := 'HighestAvailable'
  else
    RunLevel := 'LeastPrivilege';

  Xml :=
    '<?xml version="1.0"?>'#13#10 +
    '<Task version="1.2" xmlns="http://schemas.microsoft.com/windows/2004/02/mit/task">'#13#10 +
    '  <RegistrationInfo><Description>Starts Tabby Taskbar as soon as you sign in.</Description></RegistrationInfo>'#13#10 +
    '  <Triggers><LogonTrigger><Enabled>true</Enabled><UserId>' + XmlEscape(UserId) + '</UserId></LogonTrigger></Triggers>'#13#10 +
    '  <Principals><Principal id="Author"><UserId>' + XmlEscape(UserId) + '</UserId><LogonType>InteractiveToken</LogonType><RunLevel>' + RunLevel + '</RunLevel></Principal></Principals>'#13#10 +
    '  <Settings>'#13#10 +
    '    <MultipleInstancesPolicy>IgnoreNew</MultipleInstancesPolicy>'#13#10 +
    '    <DisallowStartIfOnBatteries>false</DisallowStartIfOnBatteries>'#13#10 +
    '    <StopIfGoingOnBatteries>false</StopIfGoingOnBatteries>'#13#10 +
    '    <AllowHardTerminate>false</AllowHardTerminate>'#13#10 +
    '    <StartWhenAvailable>false</StartWhenAvailable>'#13#10 +
    '    <IdleSettings><StopOnIdleEnd>false</StopOnIdleEnd><RestartOnIdle>false</RestartOnIdle></IdleSettings>'#13#10 +
    '    <AllowStartOnDemand>true</AllowStartOnDemand>'#13#10 +
    '    <Enabled>true</Enabled>'#13#10 +
    '    <ExecutionTimeLimit>PT0S</ExecutionTimeLimit>'#13#10 +
    '    <Priority>2</Priority>'#13#10 +
    '  </Settings>'#13#10 +
    '  <Actions Context="Author"><Exec><Command>"' + XmlEscape(ExePath) + '"</Command><WorkingDirectory>' + XmlEscape(ExeDir) + '</WorkingDirectory></Exec></Actions>'#13#10 +
    '</Task>';

  XmlPath := ExpandConstant('{tmp}\tabby-dock-task.xml');
  if SaveStringToFile(XmlPath, Xml, False) then
  begin
    TaskArgs := '/Create /TN "Tabby Dock" /XML "' + XmlPath + '" /F';
    if Exec('schtasks.exe', TaskArgs, '', SW_HIDE, ewWaitUntilTerminated, ResultCode) and (ResultCode = 0) then
    begin
      DeleteFile(XmlPath);
      RegDeleteValue(HKCU, 'Software\Microsoft\Windows\CurrentVersion\Run', 'Tabby Dock');
      Exit;
    end;
    DeleteFile(XmlPath);
  end;

  TaskArgs := '/Create /TN "Tabby Dock" /SC ONLOGON /RL LIMITED /TR "\"' + ExePath + '\"" /F';
  if Exec('schtasks.exe', TaskArgs, '', SW_HIDE, ewWaitUntilTerminated, ResultCode) and (ResultCode = 0) then
  begin
    RegDeleteValue(HKCU, 'Software\Microsoft\Windows\CurrentVersion\Run', 'Tabby Dock');
  end
  else
  begin
    RegWriteStringValue(HKCU, 'Software\Microsoft\Windows\CurrentVersion\Run', 'Tabby Dock', '"' + ExePath + '"');
  end;
end;

function PrepareToInstall(var NeedsRestart: Boolean): String;
begin
  StopRunningDock;
  Result := '';
end;

procedure CurStepChanged(CurStep: TSetupStep);
begin
  if CurStep = ssPostInstall then
  begin
    if WizardIsTaskSelected('startwithwindows') then
      InstallStartupEntry
    else
      RemoveStartupEntry;
  end;
end;

procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
begin
  if CurUninstallStep = usUninstall then
  begin
    StopRunningDock;
    RemoveStartupEntry;
  end;
end;
