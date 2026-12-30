; Creates one setup file from the folder that build/package.mjs makes.
; Usage: ISCC.exe /DAppVersion=0.1.0 build\installer.iss

#ifndef AppVersion
  #error Define AppVersion
#endif

[Setup]
AppId={{6E0B9C1D-6C0B-4B6E-9A53-0E4C6D1F7A21}
AppName=icd-tools
AppVersion={#AppVersion}
AppPublisher=icd-tools contributors
AppPublisherURL=https://github.com/olugashi/icd-tools
DefaultDirName={autopf}\IcdTools
DisableProgramGroupPage=yes
; Installs for the current user, so it needs no administrator rights.
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
LicenseFile=..\LICENSE
SourceDir=.
OutputDir=..\artifacts
OutputBaseFilename=IcdTools-Setup-{#AppVersion}
Compression=lzma2/max
SolidCompression=yes
WizardStyle=modern
UninstallDisplayIcon={app}\IcdTools.exe

[Tasks]
Name: desktop; Description: "Create a desktop shortcut"

[InstallDelete]
; Files of an older version that no longer exist must not stay.
Type: filesandordirs; Name: "{app}\wwwroot"
Type: filesandordirs; Name: "{app}\tools"
Type: filesandordirs; Name: "{app}\licenses"
; Versions before 0.3.0 included Git.
Type: files; Name: "{app}\git-command-line.cmd"
Type: files; Name: "{autoprograms}\icd-tools\Git command line.lnk"

[Files]
Source: "..\artifacts\IcdTools\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{autoprograms}\icd-tools\icd-tools"; Filename: "{app}\IcdTools.exe"
Name: "{autodesktop}\icd-tools"; Filename: "{app}\IcdTools.exe"; Tasks: desktop

[Run]
Filename: "{app}\IcdTools.exe"; Description: "Start icd-tools"; Flags: nowait postinstall skipifsilent
