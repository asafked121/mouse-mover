; Windows Mouse Mover — Per-User Inno Setup Installer
; Requires zero administrator privileges (no UAC prompt) and zero prerequisites.

#ifndef AppVersion
  #define AppVersion "1.0.0"
#endif

#ifndef PublishDir
  #define PublishDir "..\publish\win-x64"
#endif

#define AppName "Mouse Mover"
#define AppPublisher "Mouse Mover"
#define AppExeName "MouseMover.exe"
#define StartupRunKey "Software\Microsoft\Windows\CurrentVersion\Run"
#define StartupValueName "MouseMover"

[Setup]
AppId={{8F3B9C1A-4D2E-4A7B-9C51-6E2F0A8D3C4E}
AppName={#AppName}
AppVersion={#AppVersion}
AppVerName={#AppName} {#AppVersion}
AppPublisher={#AppPublisher}
DefaultDirName={localappdata}\Programs\MouseMover
DefaultGroupName={#AppName}
DisableProgramGroupPage=yes
DisableWelcomePage=no
; Strictly per-user install: zero admin prompt / UAC.
PrivilegesRequired=lowest
PrivilegesRequiredOverridesAllowed=
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
OutputDir=output
OutputBaseFilename=MouseMover-Setup
Compression=lzma2/max
SolidCompression=yes
WizardStyle=modern
UninstallDisplayIcon={app}\{#AppExeName}
UninstallDisplayName={#AppName}
SetupIconFile=..\src\MouseMover.App\Assets\MouseMover.ico
AppMutex=Local\MouseMover_SingleInstance
CloseApplications=yes
RestartApplications=no

[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"

[Tasks]
Name: "desktopicon"; Description: "Create a desktop shortcut"; GroupDescription: "Additional shortcuts:"; Flags: unchecked

[Files]
Source: "{#PublishDir}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
; Always create a Start Menu shortcut. Never force-pin to the taskbar.
Name: "{autoprograms}\{#AppName}"; Filename: "{app}\{#AppExeName}"
Name: "{autodesktop}\{#AppName}"; Filename: "{app}\{#AppExeName}"; Tasks: desktopicon

[Run]
Filename: "{app}\{#AppExeName}"; Description: "Launch {#AppName}"; Flags: nowait postinstall skipifsilent

[Code]
procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
var
  DataDir: string;
begin
  if CurUninstallStep = usPostUninstall then
  begin
    // Always remove any opt-in per-user startup entry cleanly.
    RegDeleteValue(HKCU, '{#StartupRunKey}', '{#StartupValueName}');

    DataDir := ExpandConstant('{localappdata}\MouseMover');
    if DirExists(DataDir) and (not UninstallSilent) then
    begin
      if MsgBox(
           'Do you also want to remove your saved Mouse Mover settings and logs?',
           mbConfirmation,
           MB_YESNO or MB_DEFBUTTON2) = IDYES then
      begin
        DelTree(DataDir, True, True, True);
      end;
    end;
  end;
end;
