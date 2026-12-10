; PulseJiggler Inno Setup 6 Installer Script
; Produces a self-contained Windows x64 installer with zero external runtime dependencies.

#ifndef MyAppVersion
  #define MyAppVersion "1.0.0"
#endif

#ifndef PublishDir
  #define PublishDir "..\artifacts\publish-win-x64"
#endif

#ifndef OutputDir
  #define OutputDir "..\artifacts"
#endif

#define MyAppName "PulseJiggler"
#define MyAppPublisher "Devang Kachhadiya"
#define MyAppURL "https://github.com/<your-github-username>/pulse-jiggler"
#define MyAppExeName "PulseJiggler.App.exe"
#define MyAppMutexName "Local\PulseJiggler.Instance"

[Setup]
AppId={{8B4E3C2A-6F9D-4A1B-9E73-4C8F2A10D5B9}
AppName={#MyAppName}
AppVersion={#MyAppVersion}
AppVerName={#MyAppName} {#MyAppVersion}
AppPublisher={#MyAppPublisher}
AppPublisherURL={#MyAppURL}
AppSupportURL={#MyAppURL}/issues
AppUpdatesURL={#MyAppURL}/releases
DefaultDirName={autopf}\{#MyAppName}
DefaultGroupName={#MyAppName}
DisableProgramGroupPage=auto
PrivilegesRequired=lowest
PrivilegesRequiredOverridesAllowed=dialog
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0.19041
LicenseFile=..\LICENSE
OutputDir={#OutputDir}
OutputBaseFilename=PulseJiggler-Setup-{#MyAppVersion}
SetupIconFile=..\src\PulseJiggler.App\Assets\mouse_jiggler.ico
UninstallDisplayIcon={app}\{#MyAppExeName}
Compression=lzma2/max
SolidCompression=yes
WizardStyle=modern
AppMutex={#MyAppMutexName}
CloseApplications=yes
CloseApplicationsFilter={#MyAppExeName}
RestartApplications=no
ChangesEnvironment=no

[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"
Name: "startupicon"; Description: "Launch PulseJiggler automatically when signing in to Windows (starts stopped)"; GroupDescription: "Windows Startup:"; Flags: unchecked

[Files]
Source: "{#PublishDir}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs
Source: "..\README.md"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\LICENSE"; DestDir: "{app}"; Flags: ignoreversion

[Icons]
Name: "{group}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"; IconFilename: "{app}\Assets\mouse_jiggler.ico"; Comment: "System power manager and subtle pointer rhythm utility"
Name: "{group}\{cm:UninstallProgram,{#MyAppName}}"; Filename: "{uninstallexe}"
Name: "{autodesktop}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"; IconFilename: "{app}\Assets\mouse_jiggler.ico"; Tasks: desktopicon; Comment: "Launch PulseJiggler"

[Registry]
; Optional per-user startup entry (unchecked by default during installation; launches with --minimized)
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueType: string; ValueName: "PulseJiggler"; ValueData: """{app}\{#MyAppExeName}"" --minimized"; Flags: uninsdeletevalue; Tasks: startupicon

[Run]
Filename: "{app}\{#MyAppExeName}"; Description: "{cm:LaunchProgram,{#StringChange(MyAppName, '&', '&&')}}"; Flags: nowait postinstall skipifsilent

[Code]
function IsVcRedistX64Installed(): Boolean;
var
  Installed: Cardinal;
begin
  Result :=
    (RegQueryDWordValue(HKLM, 'SOFTWARE\Microsoft\VisualStudio\14.0\VC\Runtimes\x64', 'Installed', Installed) and (Installed = 1)) or
    (RegQueryDWordValue(HKLM, 'SOFTWARE\WOW6432Node\Microsoft\VisualStudio\14.0\VC\Runtimes\x64', 'Installed', Installed) and (Installed = 1));
end;

function InitializeSetup(): Boolean;
begin
  Result := True;
  if (not IsVcRedistX64Installed()) and (not WizardSilent()) then
  begin
    MsgBox(
      'Microsoft Visual C++ 2015-2022 Redistributable (x64) was not detected on this system.'#13#10#13#10 +
      'Most Windows 10/11 PCs already include it. If PulseJiggler fails to launch after installation, install the official x64 VC++ Redistributable from Microsoft:' + #13#10 +
      'https://aka.ms/vs/17/release/vc_redist.x64.exe',
      mbInformation, MB_OK);
  end;
end;

procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
var
  UserDataDir: string;
begin
  if CurUninstallStep = usPostUninstall then
  begin
    // Remove HKCU Run entry even if the user enabled launch-at-startup later from inside Settings
    RegDeleteValue(HKCU, 'Software\Microsoft\Windows\CurrentVersion\Run', 'PulseJiggler');

    UserDataDir := ExpandConstant('{localappdata}\PulseJiggler');
    if DirExists(UserDataDir) and (not UninstallSilent()) then
    begin
      if MsgBox(
        'Do you want to delete your saved PulseJiggler settings, profiles, and schedules?'#13#10#13#10 +
        UserDataDir,
        mbConfirmation, MB_YESNO or MB_DEFBUTTON2) = IDYES then
      begin
        DelTree(UserDataDir, True, True, True);
      end;
    end;
  end;
end;
