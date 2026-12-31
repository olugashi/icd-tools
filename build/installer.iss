; Creates one setup file from the folder that build/package.mjs makes.
; Usage: ISCC.exe /DAppVersion=0.1.0 build\installer.iss

#ifndef AppVersion
  #error Define AppVersion
#endif

[Setup]
; Never change the ID: Windows uses it to recognize an update.
AppId={{6E0B9C1D-6C0B-4B6E-9A53-0E4C6D1F7A21}
AppName=proto-icd
AppVersion={#AppVersion}
AppPublisher=proto-icd contributors
AppPublisherURL=https://github.com/olugashi/proto-icd
DefaultDirName={autopf}\ProtoIcd
DisableProgramGroupPage=yes
; Installs for the current user, so it needs no administrator rights.
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
LicenseFile=..\LICENSE
SourceDir=.
OutputDir=..\artifacts
OutputBaseFilename=ProtoIcd-Setup-{#AppVersion}
Compression=lzma2/max
SolidCompression=yes
WizardStyle=modern
UninstallDisplayIcon={app}\ProtoIcd.exe

[Tasks]
Name: desktop; Description: "Create a desktop shortcut"

[InstallDelete]
; Files of an older version that no longer exist must not stay.
Type: filesandordirs; Name: "{app}\wwwroot"
Type: filesandordirs; Name: "{app}\tools"
Type: filesandordirs; Name: "{app}\licenses"
; Versions before 0.3.0 included Git.
Type: files; Name: "{app}\git-command-line.cmd"
; Versions before 0.5.0 were called icd-tools. An update stays in the folder of the old version.
Type: files; Name: "{app}\IcdTools.exe"
Type: filesandordirs; Name: "{autoprograms}\icd-tools"
Type: files; Name: "{autodesktop}\icd-tools.lnk"

[Files]
Source: "..\artifacts\ProtoIcd\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{autoprograms}\proto-icd\proto-icd"; Filename: "{app}\ProtoIcd.exe"
Name: "{autodesktop}\proto-icd"; Filename: "{app}\ProtoIcd.exe"; Tasks: desktop

[Run]
Filename: "{app}\ProtoIcd.exe"; Description: "Start proto-icd"; Flags: nowait postinstall skipifsilent
