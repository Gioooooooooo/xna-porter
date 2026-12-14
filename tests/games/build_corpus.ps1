<#
.SYNOPSIS
  Fetches and compiles the open-source part of the test corpus (tests/games/corpus.json).

.DESCRIPTION
  For every corpus game with a "build" entry: sparse-clones its source repository at the pinned
  commit into <Work>\src\<repo>, then compiles each listed .csproj with the .NET Framework 4
  C# compiler (csc.exe v4.0.30319, the compiler generation XNA 4.0 games were built with)
  against the real XNA Framework 4.0 reference assemblies (installed in the GAC by the XNA
  Framework 4.0 Redistributable), so the CIL references Microsoft.Xna.Framework.* and mscorlib
  4.0 exactly like a shipped XNA game. The project's Release configuration for its platform
  (Xbox 360 projects get XBOX;XBOX360) gives the defines.

  Nothing is written into the repository: sources and binaries go to <Work> (default
  ..\cm360-work\xp-coverage\games). Content is not built here.

.EXAMPLE
  .\tests\games\build_corpus.ps1
  .\tests\games\build_corpus.ps1 -Only platformer,gsm
#>
param(
    [string]$Work = (Join-Path (Split-Path -Parent (Split-Path -Parent $PSScriptRoot)) '..\cm360-work\xp-coverage\games'),
    [string[]]$Only = @(),
    [switch]$NoFetch
)
$ErrorActionPreference = 'Stop'
$Work = [IO.Path]::GetFullPath($Work)
$corpus = Get-Content (Join-Path $PSScriptRoot 'corpus.json') -Raw | ConvertFrom-Json
$fx = Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319'
$csc = Join-Path $fx 'csc.exe'
if (-not (Test-Path $csc)) { throw ".NET Framework 4 csc.exe not found at $csc" }
# ResGen (.resx -> .resources) from the Windows SDK's .NET Framework tools, when installed
$resgen = Get-ChildItem (Join-Path ${env:ProgramFiles(x86)} 'Microsoft SDKs\Windows') -Recurse -Filter ResGen.exe -ErrorAction SilentlyContinue |
    Where-Object { $_.FullName -notmatch '\\x64\\' } | Sort-Object FullName -Descending | Select-Object -First 1 -ExpandProperty FullName
$refAsm = 'C:\Program Files (x86)\Reference Assemblies\Microsoft\Framework\.NETFramework\v4.0'

# XNA Framework 4.0 assemblies from the GAC (XNA Framework Redistributable 4.0)
$xna = @{}
foreach ($g in 'GAC_32', 'GAC_MSIL') {
    Get-ChildItem (Join-Path $env:WINDIR "Microsoft.NET\assembly\$g") -Directory -Filter 'Microsoft.Xna.Framework*' -ErrorAction SilentlyContinue |
        ForEach-Object { Get-ChildItem $_.FullName -Recurse -Filter '*.dll' | Where-Object { $_.Directory.Name -like 'v4.0_4.0.0.0__*' } } |
        ForEach-Object { $xna[$_.BaseName] = $_.FullName }
}
if (-not $xna.ContainsKey('Microsoft.Xna.Framework')) {
    throw 'XNA Framework 4.0 not found in the GAC: install the Microsoft XNA Framework Redistributable 4.0 (xnafx40_redist.msi).'
}

function Resolve-FrameworkRef([string]$name) {
    if ($xna.ContainsKey($name)) { return $xna[$name] }
    foreach ($d in $refAsm, $fx) { $p = Join-Path $d "$name.dll"; if (Test-Path $p) { return $p } }
    throw "reference assembly $name not found"
}

function Strip-Platform([string]$n) { return ($n -replace '\s*(\(Windows\)|\(Xbox360\)|\(Xbox\)|Windows|Xbox360|Xbox|XBox)$', '') }

# ---- sources
$games = @($corpus.games | Where-Object { $_.build -and ($Only.Count -eq 0 -or $Only -contains $_.id) })
$repos = @{}
foreach ($g in $games) {
    $r = $g.build.repo
    if (-not $repos.ContainsKey($r)) { $repos[$r] = New-Object System.Collections.Generic.List[string] }
    foreach ($p in $g.build.paths) { $repos[$r].Add("/$p/") }
}
foreach ($r in $repos.Keys) {
    if ($NoFetch) { continue }
    $src = $corpus.sources.$r
    $dir = Join-Path $Work "src\$r"
    if (-not (Test-Path (Join-Path $dir '.git'))) {
        git clone --filter=blob:none --no-checkout --depth 1 --branch $src.branch $src.url $dir
        if ($LASTEXITCODE) { throw "git clone $($src.url) failed" }
    }
    # keep what is already checked out, add this run's paths
    $paths = @('/LICENSE', '/README.md') + @(git -C $dir sparse-checkout list 2>$null) + $repos[$r] | Where-Object { $_ } | Sort-Object -Unique
    git -C $dir sparse-checkout init --no-cone | Out-Null
    git -C $dir sparse-checkout set --no-cone @paths
    $head = (git -C $dir rev-parse HEAD 2>$null)
    if ($head -ne $src.commit) {
        git -C $dir fetch --depth 1 origin $src.commit
        if ($LASTEXITCODE) { throw "git fetch $($src.commit) failed" }
    }
    git -C $dir -c advice.detachedHead=false checkout --quiet $src.commit
    if ($LASTEXITCODE) { throw "git checkout $($src.commit) failed" }
    Write-Host "source $r at $((git -C $dir rev-parse HEAD))"
}

# ---- compile
$ns = @{ m = 'http://schemas.microsoft.com/developer/msbuild/2003' }
$failed = @()
foreach ($g in $games) {
    $out = Join-Path $Work "build\$($g.id)"
    New-Item -ItemType Directory -Force $out | Out-Null
    $srcRoot = Join-Path $Work "src\$($g.build.repo)"
    $built = @{}   # full project path -> output assembly
    foreach ($proj in $g.build.projects) {
        $projPath = [IO.Path]::GetFullPath((Join-Path $srcRoot $proj))
        $projDir = Split-Path -Parent $projPath
        [xml]$x = Get-Content -LiteralPath $projPath -Raw
        $asmName = ($x | Select-Xml '//m:PropertyGroup/m:AssemblyName' -Namespace $ns | Select-Object -First 1).Node.InnerText
        $outType = ($x | Select-Xml '//m:PropertyGroup/m:OutputType' -Namespace $ns | Select-Object -First 1).Node.InnerText
        $platform = ($x | Select-Xml '//m:PropertyGroup/m:Platform' -Namespace $ns | Select-Object -First 1).Node.InnerText
        $cfg = $x | Select-Xml '//m:PropertyGroup[@Condition]' -Namespace $ns |
            Where-Object { $_.Node.Condition -match ("Release\|" + [regex]::Escape($platform)) } | Select-Object -First 1
        $defines = if ($cfg -and $cfg.Node.DefineConstants) { $cfg.Node.DefineConstants } else { 'TRACE' }
        $unsafe = $cfg -and $cfg.Node.AllowUnsafeBlocks -eq 'true'
        $target = if ($outType -eq 'Library') { 'library' } else { 'exe' }
        $ext = if ($target -eq 'library') { 'dll' } else { 'exe' }
        $outFile = Join-Path $out "$asmName.$ext"

        $rsp = New-Object System.Collections.Generic.List[string]
        foreach ($o in '/nologo', '/nostdlib+', '/optimize+', '/debug-', '/warn:0', "/target:$target") { $rsp.Add($o) }
        $rsp.Add("/out:`"$outFile`"")
        $rsp.Add("/define:$($defines -replace '\s', '')")
        if ($unsafe) { $rsp.Add('/unsafe') }
        $rsp.Add("/reference:`"$(Join-Path $fx 'mscorlib.dll')`"")
        foreach ($r in ($x | Select-Xml '//m:Reference/@Include' -Namespace $ns)) {
            $name = ($r.Node.Value -split ',')[0].Trim()
            if ($name -eq 'mscorlib') { continue }
            $rsp.Add("/reference:`"$(Resolve-FrameworkRef $name)`"")
        }
        foreach ($r in ($x | Select-Xml '//m:ProjectReference/@Include' -Namespace $ns)) {
            $refProj = [IO.Path]::GetFullPath((Join-Path $projDir ([Uri]::UnescapeDataString($r.Node.Value))))
            $hit = @($built.Keys | Where-Object { $_ -ieq $refProj })
            if ($hit.Count -eq 0) {
                # an Xbox project may name the Windows variant of a library (or the reverse): use the one built for this game
                $want = Strip-Platform ([IO.Path]::GetFileNameWithoutExtension($refProj))
                $hit = @($built.Keys | Where-Object { (Strip-Platform ([IO.Path]::GetFileNameWithoutExtension($_))) -ieq $want })
            }
            if ($hit.Count -eq 0) { Write-Host "  ($($g.id): skipped project reference $($r.Node.Value), not a runtime assembly)"; continue }
            $rsp.Add("/reference:`"$($built[$hit[0]])`"")
        }
        foreach ($c in ($x | Select-Xml '//m:Compile/@Include' -Namespace $ns)) {
            $rsp.Add("`"$([IO.Path]::GetFullPath((Join-Path $projDir $c.Node.Value)))`"")
        }
        # .resx files become embedded .resources named <RootNamespace>.<folder.>name.resources, as MSBuild names them
        $rootNs = ($x | Select-Xml '//m:PropertyGroup/m:RootNamespace' -Namespace $ns | Select-Object -First 1).Node.InnerText
        foreach ($r in ($x | Select-Xml '//m:EmbeddedResource/@Include' -Namespace $ns)) {
            $rel = $r.Node.Value
            if ($rel -notmatch '\.resx$') { continue }
            if (-not $resgen) { Write-Host "  ($($g.id): ResGen.exe not found, $rel not embedded)"; continue }
            $logical = (@($rootNs) + ($rel -replace '\.resx$', '' -split '[\\/]')) -join '.'
            $resOut = Join-Path $out "$logical.resources"
            & $resgen /useSourcePath ([IO.Path]::GetFullPath((Join-Path $projDir $rel))) $resOut | Out-Null
            if ($LASTEXITCODE) { throw "ResGen $rel failed" }
            $rsp.Add("/resource:`"$resOut`",$logical.resources")
        }
        $rspFile = Join-Path $out "$asmName.rsp"
        [IO.File]::WriteAllLines($rspFile, $rsp)
        $log = & $csc /noconfig "@$rspFile" 2>&1
        if ($LASTEXITCODE -ne 0) {
            Write-Host "FAILED $($g.id): $proj"
            $log | Select-Object -First 40 | ForEach-Object { Write-Host "  $_" }
            $failed += $g.id
            break
        }
        $built[$projPath] = $outFile
        Write-Host ("built {0,-14} {1} ({2:N0} bytes, defines {3})" -f $g.id, (Split-Path -Leaf $outFile), (Get-Item $outFile).Length, $defines)
    }
}
if ($failed.Count) { Write-Host "failed: $($failed -join ', ')"; exit 1 }
