# Reproduce the local Windows desktop fallback for this exact BepInEx build.
# No installed file is changed. Use the unmodified DLL from the release archive.
[CmdletBinding()]
param(
    [Parameter(Mandatory)] [string] $OriginalDll,
    [string] $CecilDll = (Join-Path (Split-Path $OriginalDll -Parent) "Mono.Cecil.dll"),
    [string] $OutputDir = (Join-Path $PSScriptRoot "../build/loader")
)
$ErrorActionPreference = "Stop"
$expected = "C65B42034BC8FFB9F0B336E416DC3884E3F99FC5A5A89EB1F2FF7868412322CD"
if ((Get-FileHash -LiteralPath $OriginalDll -Algorithm SHA256).Hash -ne $expected) {
    throw "Expected the original BepInEx 5.4.23.2 Windows x64 core DLL."
}
$out = Join-Path ([IO.Directory]::CreateDirectory($OutputDir).FullName) "BepInEx.dll"
if (Test-Path -LiteralPath $out) { throw "Choose an empty output directory. File exists at $out" }
[void][Reflection.Assembly]::LoadFrom((Resolve-Path -LiteralPath $CecilDll).Path)
$assembly = [Mono.Cecil.AssemblyDefinition]::ReadAssembly((Resolve-Path -LiteralPath $OriginalDll).Path)
try {
    $chain = $assembly.MainModule.GetType("BepInEx.Bootstrap.Chainloader")
    $method = $chain.Methods | Where-Object Name -eq "get_IsHeadless"
    $calls = @($method.Body.Instructions | Where-Object {
        $_.OpCode.Name -eq "call" -and $_.Operand.FullName -eq "System.Int32 UnityEngine.SystemInfo::get_graphicsDeviceID()"
    })
    if ($calls.Count -ne 1) { throw "Unexpected headless detection code." }
    # Keep the batch-mode check. The fallback compares the device ID with zero.
    $calls[0].OpCode = [Mono.Cecil.Cil.OpCodes]::Ldc_I4_1
    $calls[0].Operand = $null
    $assembly.Write($out)
    Write-Output "Built $out"
} finally { $assembly.Dispose() }
