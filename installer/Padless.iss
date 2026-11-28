; Padless kurulum betiği (Inno Setup 6)
; Derleme: ISCC.exe /DAppVersion=1.2.3 installer\Padless.iss
; Girdi: ..\publish (dotnet publish çıktısı) ve ..\redist\ViGEmBus_Setup.exe

#ifndef AppVersion
  #define AppVersion "0.0.0"
#endif
#define AppName "Padless"
#define AppExe "Padless.exe"
#define RepoUrl "https://github.com/kuzeybabaa/padless"

[Setup]
AppId={{8C1F6E2A-4B7D-4E59-9A3C-2D6F1B0E7A41}
AppName={#AppName}
AppVersion={#AppVersion}
AppVerName={#AppName} {#AppVersion}
AppPublisher=kuzeybabaa
AppPublisherURL={#RepoUrl}
AppSupportURL={#RepoUrl}/issues
AppUpdatesURL={#RepoUrl}/releases
VersionInfoVersion={#AppVersion}
DefaultDirName={autopf}\{#AppName}
DisableProgramGroupPage=yes
DisableDirPage=auto
OutputDir=..\dist
OutputBaseFilename=Padless-Setup-{#AppVersion}
SetupIconFile=..\assets\padless.ico
UninstallDisplayIcon={app}\{#AppExe}
UninstallDisplayName={#AppName}
Compression=lzma2/ultra64
SolidCompression=yes
WizardStyle=modern
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
PrivilegesRequired=admin
CloseApplications=force
RestartApplications=no
MinVersion=10.0.17763

[Languages]
Name: "turkish"; MessagesFile: "compiler:Languages\Turkish.isl"
Name: "english"; MessagesFile: "compiler:Default.isl"

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"

[InstallDelete]
; eski sürümden kalan dosyalar karışmasın (ayarlar %APPDATA%\Padless içinde, silinmez)
Type: filesandordirs; Name: "{app}\*.dll"
Type: filesandordirs; Name: "{app}\runtimes"

[Files]
Source: "..\publish\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs
Source: "..\redist\ViGEmBus_Setup.exe"; DestDir: "{app}\redist"; Flags: ignoreversion
Source: "..\LICENSE"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\THIRD_PARTY_NOTICES.md"; DestDir: "{app}"; Flags: ignoreversion

[Icons]
Name: "{autoprograms}\{#AppName}"; Filename: "{app}\{#AppExe}"
Name: "{autodesktop}\{#AppName}"; Filename: "{app}\{#AppExe}"; Tasks: desktopicon

[Run]
Filename: "{app}\redist\ViGEmBus_Setup.exe"; StatusMsg: "Sanal kontrolcü sürücüsü (ViGEmBus) kuruluyor..."; Check: not IsViGEmInstalled; Flags: waituntilterminated
Filename: "{app}\{#AppExe}"; Description: "{cm:LaunchProgram,{#AppName}}"; Flags: nowait postinstall runasoriginaluser

[Code]
function IsViGEmInstalled: Boolean;
begin
  Result := RegKeyExists(HKLM, 'SYSTEM\CurrentControlSet\Services\ViGEmBus');
end;
