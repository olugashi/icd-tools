# Installs the setup file, uses the installed program without any other Git, and uninstalls it.
# Usage: pwsh build/test-installer.ps1 <setup file>
param([Parameter(Mandatory)][string]$Setup)
$ErrorActionPreference = 'Stop'

function Assert($condition, $message) {
    if (-not $condition) { throw "Failed: $message" }
    Write-Host "OK: $message"
}

$example = Join-Path $PSScriptRoot '..\examples\ground-station'
$app = Join-Path $env:LOCALAPPDATA 'Programs\IcdTools'
$work = Join-Path ([IO.Path]::GetTempPath()) ([Guid]::NewGuid())
$process = Start-Process $Setup -ArgumentList '/VERYSILENT', '/SUPPRESSMSGBOXES', '/NORESTART' -Wait -PassThru
Assert ($process.ExitCode -eq 0) 'the setup finished'
Assert (Test-Path "$app\IcdTools.exe") 'the program is installed for the current user'
Assert (Test-Path "$([Environment]::GetFolderPath('Programs'))\icd-tools\icd-tools.lnk") 'the Start menu has a shortcut'

# Only Windows itself stays on the PATH, as on a computer without Git and .NET.
$env:PATH = "$env:SystemRoot\System32;$env:SystemRoot"
$env:DOTNET_ROOT = ''
$env:ICD_TOOLS_SETTINGS = "$work\settings.json"
Assert (-not (Get-Command git -ErrorAction SilentlyContinue)) 'no other Git is available'

$git = "$app\tools\git\cmd\git.exe"
New-Item -ItemType Directory "$work\projects" | Out-Null
Copy-Item -Recurse $example "$work\projects\ground-station"
$project = "$work\projects\ground-station"
& $git -C $project init --quiet --initial-branch=main
& $git -C $project add --all
& $git -C $project -c user.name=Test -c user.email=test@example.com commit --quiet --message=Example
Assert ($LASTEXITCODE -eq 0) 'the included Git can commit'

$server = Start-Process "$app\IcdTools.exe" -ArgumentList '--port', '8123', '--browser', 'false' -PassThru
try {
    $url = 'http://127.0.0.1:8123'
    $state = $null
    for ($i = 0; $i -lt 60 -and -not $state; $i++) {
        try { $state = Invoke-RestMethod "$url/api/state" } catch { Start-Sleep 1 }
    }
    Assert $state 'the program answers'
    Assert $state.gitFound 'the program finds the included Git'
    Assert ($state.bufVersion -eq '1.76.0') 'the program finds the included buf'
    Assert ((Invoke-WebRequest $url).Content -match '<title>icd-tools</title>') 'the start page opens'

    $json = @{ ContentType = 'application/json' }
    Invoke-RestMethod "$url/api/root" -Method Put -Body (@{ path = "$work\projects" } | ConvertTo-Json) @json | Out-Null
    $projects = @(Invoke-RestMethod "$url/api/projects")
    Assert ($projects.Count -eq 1 -and $projects[0].git.branch -eq 'main') 'the project is listed with its branch'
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

$process = Start-Process "$app\unins000.exe" -ArgumentList '/VERYSILENT', '/SUPPRESSMSGBOXES', '/NORESTART' -Wait -PassThru
for ($i = 0; $i -lt 30 -and (Test-Path "$app\IcdTools.exe"); $i++) { Start-Sleep 1 }
Assert (-not (Test-Path "$app\IcdTools.exe")) 'the program is uninstalled'
Assert (Test-Path "$project\icd.json") 'the project stays'
