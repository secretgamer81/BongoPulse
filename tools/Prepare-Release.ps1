[CmdletBinding()]
param([string] $Tag = '')
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$project = [xml](Get-Content -LiteralPath "$root/BongoPulse.csproj" -Raw)
$version = if ($env:BongoPulseVersion) { $env:BongoPulseVersion } else { $project.Project.PropertyGroup.Version[0].InnerText }
if ($version -notmatch '^\d+\.\d+\.\d+$') { throw 'Expected a three-part project version.' }
if ($Tag -and $Tag -cne "v$version") { throw "Tag $Tag must match v$version" }
$source = Get-Content -LiteralPath "$root/src/Pulse.cs" -Raw
$generated = Get-Content -LiteralPath "$root/obj/Release/net472/PluginVersion.g.cs" -Raw
if (!$source.Contains('[BepInPlugin("local.bongo.lovense", "BongoPulse", PluginVersion.Value)]') -or
    !$generated.Contains('const string Value = "' + $version + '";')) {
    throw "BepInPlugin version must match $version"
}
$dll = (Resolve-Path -LiteralPath "$root/bin/Release/net472/BongoPulse.dll").Path
$identity = [Reflection.AssemblyName]::GetAssemblyName($dll)
if ($identity.Name -ne 'BongoPulse' -or $identity.Version.ToString() -ne "$version.0") {
    throw "Build BongoPulse $version in Release configuration first."
}
$dir = [IO.Directory]::CreateDirectory("$root/artifacts").FullName
Copy-Item -LiteralPath $dll -Destination "$dir/BongoPulse.dll" -Force
$hash = (Get-FileHash -LiteralPath "$dir/BongoPulse.dll" -Algorithm SHA256).Hash.ToLowerInvariant()
[IO.File]::WriteAllText("$dir/BongoPulse.dll.sha256", "$hash  BongoPulse.dll`n", [Text.Encoding]::ASCII)
Write-Output "Prepared BongoPulse $version ($hash)"
