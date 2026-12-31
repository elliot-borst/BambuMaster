# Builds BambuMaster's signed x64 installer on this PC: tests, publish, FFmpeg, Rainmeter, notices, Inno Setup.
#   pwsh windows/build-local.ps1 [-SkipTests] [-Unsigned]
# Signing uses the owner's Certum certificate: SimplySign Desktop must be logged in, or the build fails (-Unsigned is for
# test builds that aren't installed).
# Needs the .NET 10 SDK (%USERPROFILE%\.dotnet or on PATH), Inno Setup 6, and FFmpeg's DLLs in build\ffmpeg\win-x64
# (windows/ffmpeg/build.sh makes them on Linux; they only change when windows/ffmpeg does).
# Every build gets the next whole number: one above the last build here (build\number.txt) and the installed app.
# The result: build\installer\BambuMaster-<version>-windows-x64.exe
#   pwsh windows/build-local.ps1 -NoInstaller -Version <n>
# builds and tests that version unsigned and stops before the installer, leaving the install image in build\windows\win-x64:
# .github/workflows/release-build.yml runs it on GitHub's Windows machine, and the image is then signed and packed elsewhere.
param([switch] $SkipTests, [switch] $Unsigned, [switch] $NoInstaller, [int] $Version)
if ($NoInstaller) { $Unsigned = $true }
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
if (-not $iscc -and -not $NoInstaller) { throw 'Inno Setup 6 is not installed' }
if (-not $Unsigned) {
  $signtool = Get-ChildItem "${env:ProgramFiles(x86)}\Windows Kits\10\bin\*\x64\signtool.exe" -ErrorAction SilentlyContinue |
    Sort-Object FullName | Select-Object -Last 1 -ExpandProperty FullName
  if (-not $signtool) { throw 'signtool.exe not found (Windows SDK)' }
  $cert = Get-ChildItem Cert:\CurrentUser\My -CodeSigningCert |
    Where-Object { $_.Subject -like 'CN=Open Source Developer Elliot Borst,*' -and $_.HasPrivateKey -and $_.NotAfter -gt (Get-Date) } |
    Sort-Object NotAfter | Select-Object -Last 1
  if (-not $cert) { throw 'Signing certificate not available: log in to SimplySign Desktop' }
  if ($cert.NotAfter -lt (Get-Date).AddDays(28)) { Write-Warning "The signing certificate expires on $($cert.NotAfter.ToString('yyyy-MM-dd'))" }
  $sign = 'sign', '/sha1', $cert.Thumbprint, '/fd', 'sha256', '/tr', 'http://time.certum.pl', '/td', 'sha256', '/d', 'BambuMaster'
}
foreach ($dll in ((Get-Content "$PSScriptRoot\ffmpeg\version.txt") -match '^dlls=' -replace '^dlls=') -split '\s+') {
  if (-not (Test-Path (Join-Path $ffmpeg $dll))) { throw "$ffmpeg has no ${dll}: run windows/ffmpeg/build.sh on Linux and copy its win-x64 folder there" }
}

$counter = Join-Path $repo 'build\number.txt'
$installed = Get-Item "$env:LOCALAPPDATA\Programs\BambuMaster\BambuMaster.exe" -ErrorAction SilentlyContinue
$last = (Test-Path $counter) ? [int](Get-Content $counter) : 0
if (-not $Version) { $Version = 1 + [math]::Max($last, $installed ? $installed.VersionInfo.FileMajorPart : 0) }
"== Version $version"

Push-Location $PSScriptRoot   # global.json is here
try {
  if (-not $SkipTests) {
    $env:BAMBUMASTER_FFMPEG = $ffmpeg
    Invoke-Checked 'Build tests' { & $dotnet build BambuMaster.slnx -v q }
    '== Tests'
    $core = "$PSScriptRoot\tests\BambuMaster.Core.Tests\bin\Debug\net10.0-windows10.0.19041.0\BambuMaster.Core.Tests.exe"
    $integration = "$PSScriptRoot\tests\BambuMaster.Integration.Tests\bin\Debug\net10.0\BambuMaster.Integration.Tests.exe"
    $n = 'BambuMaster.Core.Tests'
    # The camera tests wait on real timers (35 s): beside the others, not before them.
    $results = @(
      @{ Exe = $core; Args = '-namespace', "$n.Camera" }
      @{ Exe = $core; Args = '-namespace-', "$n.Camera" }
      @{ Exe = $integration; Args = @() }
    ) | ForEach-Object -Parallel {
      $out = & $_.Exe -noColor @($_.Args) 2>&1
      [pscustomobject]@{ Code = $LASTEXITCODE; Out = $out }
    }
    foreach ($r in $results) { $r.Out | Select-String '\[FAIL\]|Total:' | ForEach-Object Line; if ($r.Code -ne 0) { $r.Out } }
    if ($results.Count -ne 3 -or ($results | Where-Object Code -ne 0)) { throw 'Tests failed' }
  }
  if (Test-Path $image) { Remove-Item -Recurse -Force $image }
  Invoke-Checked 'Publish' { & $dotnet publish src/BambuMaster.Windows -c Release -r win-x64 -o $image "-p:BuildNumber=$version" }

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

  if ($NoInstaller) { "$image (version $version, unsigned, no installer)"; return }

  $isccSign = @()
  if (-not $Unsigned) {
    # Before the installer packs them; Inno signs the installer and its uninstaller.
    $own = 'BambuMaster.exe', 'BambuMaster.dll', 'BambuMaster.Core.dll' | ForEach-Object { Join-Path $image $_ }
    Invoke-Checked 'Sign the app' { & $signtool @sign /q $own }
    $isccSign = "/Sbambumaster=`$q$signtool`$q $($sign -join ' ') `$f", '/DSignTool=bambumaster'
  }

  Invoke-Checked 'Installer' { & $iscc /Qp @isccSign "/DAppVersion=$version" /DArch=x64 "/DSourceDir=$image" "/DOutputDir=$repo\build\installer" installer\BambuMaster.iss }
  $setup = Get-Item "$repo\build\installer\BambuMaster-$version-windows-x64.exe"
  if (-not $Unsigned) { Invoke-Checked 'Verify the signatures' { & $signtool verify /pa /tw /q $setup.FullName $own } }
  Set-Content $counter $version
  Get-ChildItem "$repo\build\installer\BambuMaster-*.exe" | Sort-Object LastWriteTime -Descending | Select-Object -Skip 3 | Remove-Item
  "$($setup.FullName) ($([math]::Round($setup.Length / 1MB, 1)) MB, $($Unsigned ? 'unsigned' : 'signed'))"
}
finally { Pop-Location }
