# Installs the setup file, uses the installed program and uninstalls it.
# With the setup file of a version that was called icd-tools, it first tests the update of that version.
# Usage: pwsh build/test-installer.ps1 <setup file> [<setup file of icd-tools>]
param([Parameter(Mandatory)][string]$Setup, [string]$Old)
$ErrorActionPreference = 'Stop'

function Assert($condition, $message) {
    if (-not $condition) { throw "Failed: $message" }
    Write-Host "OK: $message"
}

$example = Join-Path $PSScriptRoot '..\examples\town-bakery'
$app = Join-Path $env:LOCALAPPDATA 'Programs\ProtoIcd'
$work = Join-Path ([IO.Path]::GetTempPath()) ([Guid]::NewGuid())
$silent = '/VERYSILENT', '/SUPPRESSMSGBOXES', '/NORESTART'
$programs = [Environment]::GetFolderPath('Programs')
$desktop = [Environment]::GetFolderPath('Desktop')

if ($Old) {
    $oldApp = Join-Path $env:LOCALAPPDATA 'Programs\IcdTools'
    Start-Process $Old -ArgumentList ($silent + '/TASKS=desktop') -Wait
    Assert ((Test-Path "$oldApp\IcdTools.exe") -and (Test-Path "$desktop\icd-tools.lnk")) 'icd-tools is installed'
    $process = Start-Process $Setup -ArgumentList $silent -Wait -PassThru
    Assert ($process.ExitCode -eq 0) 'the update finished'
    Assert ((Test-Path "$oldApp\ProtoIcd.exe") -and -not (Test-Path "$oldApp\IcdTools.exe")) 'the update replaces the program'
    Assert ((Test-Path "$desktop\proto-icd.lnk") -and -not (Test-Path "$desktop\icd-tools.lnk")) 'the update replaces the desktop shortcut'
    Assert ((Test-Path "$programs\proto-icd\proto-icd.lnk") -and -not (Test-Path "$programs\icd-tools")) 'the update replaces the Start menu'
    Start-Process "$oldApp\unins000.exe" -ArgumentList $silent -Wait
    for ($i = 0; $i -lt 30 -and (Test-Path "$oldApp\ProtoIcd.exe"); $i++) { Start-Sleep 1 }
    Assert (-not (Test-Path "$oldApp\ProtoIcd.exe")) 'the updated program is uninstalled'
}

$process = Start-Process $Setup -ArgumentList $silent -Wait -PassThru
Assert ($process.ExitCode -eq 0) 'the setup finished'
Assert (Test-Path "$app\ProtoIcd.exe") 'the program is installed for the current user'
Assert (Test-Path "$programs\proto-icd\proto-icd.lnk") 'the Start menu has a shortcut'

# Only Windows itself stays on the PATH, as on a computer without .NET.
$env:PATH = "$env:SystemRoot\System32;$env:SystemRoot"
$env:DOTNET_ROOT = ''
$env:PROTO_ICD_SETTINGS = "$work\settings.json"

New-Item -ItemType Directory "$work\projects" | Out-Null
Copy-Item -Recurse $example "$work\projects\town-bakery"
$project = "$work\projects\town-bakery"

$server = Start-Process "$app\ProtoIcd.exe" -ArgumentList '--port', '8123', '--browser', 'false' -PassThru
try {
    $url = 'http://127.0.0.1:8123'
    $state = $null
    for ($i = 0; $i -lt 60 -and -not $state; $i++) {
        try { $state = Invoke-RestMethod "$url/api/state" } catch { Start-Sleep 1 }
    }
    Assert $state 'the program answers'
    Assert ($state.bufVersion -eq '1.76.0') 'the program finds the included buf'
    Assert ((Invoke-WebRequest $url -UseBasicParsing).Content -match '<title>proto-icd</title>') 'the start page opens'

    # Without the charset, Windows PowerShell does not send UTF-8, and the units contain a degree sign.
    $json = @{ ContentType = 'application/json; charset=utf-8' }
    Invoke-RestMethod "$url/api/root" -Method Put -Body (@{ path = "$work\projects" } | ConvertTo-Json) @json | Out-Null
    $projects = @(Invoke-RestMethod "$url/api/projects")
    Assert ($projects.Count -eq 1 -and $projects[0].name -eq 'Town Bakery') 'the project is listed'
    $open = Invoke-RestMethod "$url/api/project/open" -Method Post -Body (@{ directory = $projects[0].directory } | ConvertTo-Json) @json
    $open.check.draft.modules[0].messages[0].comment = 'Changed by the installer test.'
    $save = @{ draft = $open.check.draft; revision = $open.revision } | ConvertTo-Json -Depth 50
    Invoke-RestMethod "$url/api/project" -Method Put -Body $save @json | Out-Null
    $changed = Get-Content -Raw "$project\$($open.check.draft.modules[0].path)"
    Assert ($changed -match 'Changed by the installer test') 'a change is compiled and saved'
}
finally {
    Stop-Process $server
    $server.WaitForExit()
}

$process = Start-Process "$app\unins000.exe" -ArgumentList $silent -Wait -PassThru
for ($i = 0; $i -lt 30 -and (Test-Path "$app\ProtoIcd.exe"); $i++) { Start-Sleep 1 }
Assert (-not (Test-Path "$app\ProtoIcd.exe")) 'the program is uninstalled'
Assert (Test-Path "$project\icd.json") 'the project stays'
