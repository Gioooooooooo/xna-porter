<#
.SYNOPSIS
  Regenerates docs/API-COVERAGE.md: the XNA/BCL API use of every corpus game against xna/Xna
  and bcl/corlib (tools/cilsurface, "cilsurface coverage").

.DESCRIPTION
  Builds cilsurface (with cil2c's type system), the corlib and the XNA layer into <Out>, then
  runs the coverage analysis over tests/games/corpus.json. Games whose assemblies are not
  present on this machine are listed as "not built". Build the open-source games first with
  tests/games/build_corpus.ps1.

.EXAMPLE
  .\tests\games\coverage.ps1
  .\tests\games\coverage.ps1 -Md $null -Only platformer     # console summary only
#>
param(
    [string]$Work = (Join-Path (Split-Path -Parent (Split-Path -Parent $PSScriptRoot)) '..\cm360-work'),
    [string]$Out,
    [string]$Md = (Join-Path (Split-Path -Parent (Split-Path -Parent $PSScriptRoot)) 'docs\API-COVERAGE.md'),
    [string[]]$Only = @(),
    [switch]$NoBodies,
    [switch]$NoBuild
)
$ErrorActionPreference = 'Stop'
$repo = Split-Path -Parent (Split-Path -Parent $PSScriptRoot)
$Work = [IO.Path]::GetFullPath($Work)
if (-not $Out) { $Out = Join-Path $Work 'xp-coverage\coverage' }
$art = Join-Path $Out 'artifacts'
if (-not $NoBuild) {
    foreach ($p in 'tools\cilsurface\CilSurface.csproj', 'xna\Xna\Cil2C.Xna.csproj') {
        dotnet build (Join-Path $repo $p) -c Release --artifacts-path $art -nologo -v q | Out-Host
        if ($LASTEXITCODE) { throw "dotnet build $p failed" }
    }
}
$cilsurface = Join-Path $art 'bin\CilSurface\release\cilsurface.dll'
$xna = Join-Path $art 'bin\Cil2C.Xna\release\Cil2C.Xna.dll'
$corlib = Join-Path $art 'bin\Cil2C.Xna\release\Cil2C.Corlib.dll'
$a = @('coverage', '--corpus', (Join-Path $PSScriptRoot 'corpus.json'), '--lib', $xna, '--lib', $corlib,
       '--var', "work=$Work", '--var', "games=$(Join-Path $Work 'xp-coverage\games')", '--json', (Join-Path $Out 'coverage.json'))
if ($Md) { $a += @('--md', $Md) }
if ($Only.Count) { $a += @('--only', ($Only -join ',')) }
if ($NoBodies) { $a += '--no-bodies' }
dotnet $cilsurface @a
if ($LASTEXITCODE) { throw "cilsurface coverage failed" }
