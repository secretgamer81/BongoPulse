[CmdletBinding()]
param([switch] $Probe)
$ErrorActionPreference = 'Stop'
$project = if ($Probe) { 'tests/Probe.csproj' } else { 'BongoPulse.csproj' }
Push-Location $PSScriptRoot
try {
    dotnet restore $project --locked-mode
    if ($LASTEXITCODE) { throw "Restore failed for $project" }
    dotnet build $project -c Release --no-restore
    if ($LASTEXITCODE) { throw "Build failed for $project" }
} finally { Pop-Location }
