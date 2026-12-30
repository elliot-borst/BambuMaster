# Builds BambuMaster's x64 installer on this PC, unsigned: tests, publish, FFmpeg, Rainmeter, notices, Inno Setup.
#   pwsh windows/build-local.ps1 [-SkipTests]
# Needs the .NET 10 SDK (%USERPROFILE%\.dotnet or on PATH), Inno Setup 6, and FFmpeg's DLLs in build\ffmpeg\win-x64
# (windows/ffmpeg/build.sh makes them on Linux; they only change when windows/ffmpeg does).
# The result: build\installer\BambuMaster-<version>-windows-x64.exe
param([switch] $SkipTests)
$ErrorActionPreference = 'Stop'
$ProgressPreference = 'SilentlyContinue'
$repo = Split-Path $PSScriptRoot
$image = Join-Path $repo 'build\windows\win-x64'
$ffmpeg = Join-Path $repo 'build\ffmpeg\win-x64'
$rainmeter = Join-Path $repo 'build\rainmeter'

function Invoke-Checked([string] $what, [scriptblock] $command) {
  "== $what"
  & $command
  if ($LASTEXITCODE -ne 0) { throw "$what failed ($LASTEXITCODE)" }
}

$own = Join-Path $env:USERPROFILE '.dotnet\dotnet.exe'
$dotnet = if (Test-Path $own) { $env:DOTNET_ROOT = Split-Path $own; $own } else { 'dotnet' }
$iscc = @("$env:LOCALAPPDATA\Programs\Inno Setup 6\ISCC.exe", "${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe") |
  Where-Object { Test-Path $_ } | Select-Object -First 1
if (-not $iscc) { throw 'Inno Setup 6 is not installed' }
foreach ($dll in ((Get-Content "$PSScriptRoot\ffmpeg\version.txt") -match '^dlls=' -replace '^dlls=') -split '\s+') {
  if (-not (Test-Path (Join-Path $ffmpeg $dll))) { throw "$ffmpeg has no ${dll}: run windows/ffmpeg/build.sh on Linux and copy its win-x64 folder there" }
}

Push-Location $PSScriptRoot   # global.json is here
try {
  if (-not $SkipTests) {
    $env:BAMBUBAR_FFMPEG = $ffmpeg
    Invoke-Checked 'Build tests' { & $dotnet build BambuBar.slnx -v q }
    '== Tests (not run: ViewportTests, whose software Direct3D device fails on this PC; see CLAUDE.md)'
    $core = "$PSScriptRoot\tests\BambuBar.Core.Tests\bin\Debug\net10.0-windows10.0.19041.0\BambuBar.Core.Tests.exe"
    $integration = "$PSScriptRoot\tests\BambuBar.Integration.Tests\bin\Debug\net10.0\BambuBar.Integration.Tests.exe"
    $n = 'BambuBar.Core.Tests'
    # The camera tests wait on real timers (35 s): beside the others, not before them.
    $results = @(
      @{ Exe = $core; Args = '-namespace', "$n.Camera" }
      @{ Exe = $core; Args = '-namespace-', "$n.Camera", '-class-', "$n.Windows.ViewportTests" }
      @{ Exe = $integration; Args = @() }
    ) | ForEach-Object -Parallel {
      $out = & $_.Exe -noColor @($_.Args) 2>&1
      [pscustomobject]@{ Code = $LASTEXITCODE; Out = $out }
    }
    foreach ($r in $results) { $r.Out | Select-String '\[FAIL\]|Total:' | ForEach-Object Line; if ($r.Code -ne 0) { $r.Out } }
    if ($results.Count -ne 3 -or ($results | Where-Object Code -ne 0)) { throw 'Tests failed' }
  }
  if (Test-Path $image) { Remove-Item -Recurse -Force $image }
  Invoke-Checked 'Publish' { & $dotnet publish src/BambuBar.Windows -c Release -r win-x64 -o $image }

  '== FFmpeg, Rainmeter, notices'
  Copy-Item -Recurse $ffmpeg (Join-Path $image 'ffmpeg')
  # Downloaded once per pinned version.
  $pin = (Get-FileHash "$repo\rainmeter\version.txt").Hash
  $stamp = Join-Path $repo 'build\rainmeter.pin'
  if (-not (Test-Path $stamp) -or (Get-Content $stamp) -ne $pin) {
    & "$repo\rainmeter\ci\payload.ps1" -Out $rainmeter
    Set-Content $stamp $pin
  }
  Copy-Item -Recurse $rainmeter (Join-Path $image 'Rainmeter')
  & .\installer\notices.ps1 -App $image

  $version = .\tools\version.ps1
  Invoke-Checked 'Installer' { & $iscc /Qp "/DAppVersion=$version" /DArch=x64 "/DSourceDir=$image" "/DOutputDir=$repo\build\installer" installer\BambuBar.iss }
  Get-Item "$repo\build\installer\BambuMaster-$version-windows-x64.exe" | ForEach-Object { "$($_.FullName) ($([math]::Round($_.Length / 1MB, 1)) MB, unsigned)" }
}
finally { Pop-Location }
