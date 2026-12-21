# Compiles and runs the self-contained test harness (no NuGet, no test frameworks).
# ASCII-only on purpose (Windows PowerShell 5.1). Prints "RESULT: all N checks passed" on success.
param(
    [switch]$BuildOnly
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$csc = Join-Path $env:SystemRoot 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (-not (Test-Path -LiteralPath $csc)) { throw 'csc.exe (.NET Framework 4.x) was not found.' }

$vendorScript = Join-Path $root 'vendor\fix-discord-media\fix-discord-media.ps1'
$wrapper = Join-Path $root 'src\ZapretTray\Resources\run.ps1'
$appIcon = Join-Path $root 'src\ZapretTray\Resources\app.ico'
$notices = Join-Path $root 'THIRD-PARTY-NOTICES.txt'
$license = Join-Path $root 'LICENSE'

$bin = Join-Path $PSScriptRoot 'bin'
if (-not (Test-Path -LiteralPath $bin)) { New-Item -ItemType Directory -Path $bin | Out-Null }
$out = Join-Path $bin 'ZapretTray.Tests.exe'

$src = @()
foreach ($dir in @('src\ZapretTray\Core', 'src\ZapretTray\Resources')) {
    $src += @(Get-ChildItem -LiteralPath (Join-Path $root $dir) -Filter '*.cs' -File | ForEach-Object { $_.FullName })
}
$ui = Join-Path $root 'src\ZapretTray\UI'
foreach ($name in @('IconFactory.cs', 'RaccoonArt.cs', 'Theme.cs', 'AboutForm.cs', 'StatusForm.cs', 'FirstRunDialog.cs', 'UpdateDialog.cs', 'ConfirmDialog.cs', 'TrayIcon.cs')) {
    $src += Join-Path $ui $name
}
$src += @(Get-ChildItem -LiteralPath $PSScriptRoot -Filter '*.cs' -File | ForEach-Object { $_.FullName })
if ($src.Count -eq 0) { throw 'No test sources found.' }

$cscArgs = @(
    '/nologo',
    '/target:exe',
    '/platform:anycpu',
    '/optimize-',
    '/debug+',
    '/codepage:65001',
    "/out:$out",
    "/resource:$vendorScript,ZapretTray.fix-discord-media.ps1",
    "/resource:$wrapper,ZapretTray.run.ps1",
    "/resource:$notices,ZapretTray.THIRD-PARTY-NOTICES.txt",
    "/resource:$license,ZapretTray.LICENSE.txt",
    "/resource:$appIcon,ZapretTray.app.ico",
    '/r:System.dll',
    '/r:System.Core.dll',
    '/r:System.Drawing.dll',
    '/r:System.Windows.Forms.dll',
    '/r:System.Web.Extensions.dll',
    '/r:System.Management.dll',
    '/r:System.IO.Compression.dll',
    '/r:System.IO.Compression.FileSystem.dll'
) + $src

& $csc @cscArgs
if ($LASTEXITCODE -ne 0) { throw "Test build failed (csc exit code $LASTEXITCODE)." }
if ($BuildOnly) { Write-Host "Built: $out"; exit 0 }

& $out
$code = $LASTEXITCODE
exit $code
