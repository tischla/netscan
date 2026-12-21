; Inno Setup Script für NetScan
; Bauen:  ISCC.exe /DAppVersion=1.2.3 installer\NetScan.iss   (erwartet die EXE in out\)

#ifndef AppVersion
  #define AppVersion "0.0.0"
#endif

[Setup]
AppId={{6B0E7C1D-3F5A-4C2B-9A8E-2D4F1B7C9E31}
AppName=NetScan
AppVersion={#AppVersion}
AppVerName=NetScan {#AppVersion}
AppPublisher=nebukAD
AppPublisherURL=https://github.com/tischla/netscan
AppSupportURL=https://github.com/tischla/netscan
DefaultDirName={autopf}\NetScan
DefaultGroupName=NetScan
DisableProgramGroupPage=yes
; Installation ohne Adminrechte möglich; im Dialog kann "für alle Benutzer" gewählt werden
PrivilegesRequired=lowest
PrivilegesRequiredOverridesAllowed=dialog
OutputDir=..\dist
OutputBaseFilename=NetScan-Setup-{#AppVersion}
SetupIconFile=..\NetScan.ico
UninstallDisplayIcon={app}\NetScan.exe
UninstallDisplayName=NetScan
VersionInfoVersion={#AppVersion}
VersionInfoCompany=nebukAD
VersionInfoDescription=NetScan Setup
Compression=lzma2
SolidCompression=yes
WizardStyle=modern
CloseApplications=yes

[Languages]
Name: "german"; MessagesFile: "compiler:Languages\German.isl"
Name: "english"; MessagesFile: "compiler:Default.isl"

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"; Flags: unchecked

[Files]
Source: "..\out\NetScan.exe"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\out\NetScan.exe.config"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\README.md"; DestDir: "{app}"; Flags: ignoreversion

[Icons]
Name: "{autoprograms}\NetScan"; Filename: "{app}\NetScan.exe"; Comment: "Netzwerkscan mit nmap"
Name: "{autodesktop}\NetScan"; Filename: "{app}\NetScan.exe"; Tasks: desktopicon

[Run]
Filename: "{app}\NetScan.exe"; Description: "{cm:LaunchProgram,NetScan}"; Flags: nowait postinstall skipifsilent

[Code]
function NmapInstalled: Boolean;
begin
  Result := FileExists(ExpandConstant('{commonpf32}\Nmap\nmap.exe'));
  if (not Result) and IsWin64 then
    Result := FileExists(ExpandConstant('{commonpf64}\Nmap\nmap.exe'));
end;

procedure CurStepChanged(CurStep: TSetupStep);
var
  ErrorCode: Integer;
begin
  if (CurStep = ssPostInstall) and (not WizardSilent) and (not NmapInstalled) then
    if MsgBox('NetScan benötigt nmap (inkl. Npcap), das auf diesem PC nicht gefunden wurde.' + #13#10 + #13#10 +
              'Download-Seite von nmap.org jetzt öffnen?', mbConfirmation, MB_YESNO) = IDYES then
      ShellExec('open', 'https://nmap.org/download.html#windows', '', '', SW_SHOWNORMAL, ewNoWait, ErrorCode);
end;
