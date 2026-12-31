# Runs test-installer.ps1 in Windows Sandbox: a new, empty Windows without a network.
# Usage: powershell -ExecutionPolicy Bypass -File build\test-offline.ps1 <setup file>
param([Parameter(Mandatory)][string]$Setup)
$ErrorActionPreference = 'Stop'

$sandbox = "$env:SystemRoot\System32\WindowsSandbox.exe"
if (-not (Test-Path $sandbox)) { throw 'Turn on "Windows Sandbox" in "Turn Windows features on or off" first.' }

# The sandbox sees only copies, so it gets no other file of this computer.
$work = Join-Path ([IO.Path]::GetTempPath()) "proto-icd-offline-$([Guid]::NewGuid())"
New-Item -ItemType Directory "$work\build", "$work\examples" | Out-Null
Copy-Item $Setup "$work\ProtoIcd-Setup.exe"
Copy-Item "$PSScriptRoot\test-installer.ps1" "$work\build"
Copy-Item -Recurse "$PSScriptRoot\..\examples\town-bakery" "$work\examples"

$folder = [Security.SecurityElement]::Escape($work)
Set-Content "$work\offline.wsb" -Encoding UTF8 @"
<Configuration>
  <Networking>Disable</Networking>
  <MappedFolders>
    <MappedFolder>
      <HostFolder>$folder</HostFolder>
      <SandboxFolder>C:\setup</SandboxFolder>
      <ReadOnly>true</ReadOnly>
    </MappedFolder>
  </MappedFolders>
  <LogonCommand>
    <Command>cmd /c start powershell -NoExit -ExecutionPolicy Bypass -File C:\setup\build\test-installer.ps1 C:\setup\ProtoIcd-Setup.exe</Command>
  </LogonCommand>
</Configuration>
"@
Start-Process $sandbox "`"$work\offline.wsb`""
Write-Host "The result appears in the sandbox. Close it, then delete $work."
