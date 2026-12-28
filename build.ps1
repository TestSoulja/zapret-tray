# Builds a single dist\ZapretTray.exe with the in-box .NET Framework 4.x csc.exe.
# No NuGet, no third-party libraries. ASCII-only on purpose (Windows PowerShell 5.1).
param(
    [switch]$Quiet
)

$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot

$csc = Join-Path $env:SystemRoot 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (-not (Test-Path -LiteralPath $csc)) {
    $csc = Join-Path $env:SystemRoot 'Microsoft.NET\Framework\v4.0.30319\csc.exe'
}
if (-not (Test-Path -LiteralPath $csc)) { throw 'csc.exe (.NET Framework 4.x) was not found.' }

$engineSha = '9B1547A556EA0C3E01A75DD246C28C31A19C17A9E637D9F35F43B47CE275F0F1'
$vendorScript = Join-Path $root 'vendor\fix-discord-media\fix-discord-media.ps1'
if (-not (Test-Path -LiteralPath $vendorScript)) { throw "Missing vendored engine: $vendorScript" }
$actual = (Get-FileHash -LiteralPath $vendorScript -Algorithm SHA256).Hash
if ($actual -ne $engineSha) {
    throw "Vendored engine SHA-256 mismatch: $actual (expected $engineSha). The embedded file must be the exact CRLF copy of v1.12.0."
}

$dist = Join-Path $root 'dist'
if (-not (Test-Path -LiteralPath $dist)) { New-Item -ItemType Directory -Path $dist | Out-Null }
$out = Join-Path $dist 'ZapretTray.exe'
if (Test-Path -LiteralPath $out) { Remove-Item -LiteralPath $out -Force }

$src = @()
foreach ($rel in @('src\ZapretTray', 'src\ZapretTray\Core', 'src\ZapretTray\UI', 'src\ZapretTray\Resources')) {
    $dir = Join-Path $root $rel
    $src += @(Get-ChildItem -LiteralPath $dir -Filter '*.cs' -File | Sort-Object Name | ForEach-Object { $_.FullName })
}
if ($src.Count -eq 0) { throw 'No C# sources found.' }

$manifest = Join-Path $root 'src\ZapretTray\app.manifest'
$appIcon = Join-Path $root 'src\ZapretTray\Resources\app.ico'
$wrapper = Join-Path $root 'src\ZapretTray\Resources\run.ps1'
$notices = Join-Path $root 'THIRD-PARTY-NOTICES.txt'
$license = Join-Path $root 'LICENSE'

$cscArgs = @(
    '/nologo',
    '/target:winexe',
    '/platform:anycpu',
    '/optimize+',
    '/debug-',
    '/codepage:65001',
    "/out:$out",
    "/win32manifest:$manifest",
    "/win32icon:$appIcon",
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
if ($LASTEXITCODE -ne 0) { throw "csc.exe failed with exit code $LASTEXITCODE." }
if (-not (Test-Path -LiteralPath $out)) { throw 'csc.exe did not produce the exe.' }

$exeHash = (Get-FileHash -LiteralPath $out -Algorithm SHA256).Hash
$size = (Get-Item -LiteralPath $out).Length
# SHA256SUMS.txt for self-update: "<UPPER HEX>  ZapretTray.exe", ASCII, no BOM, LF.
$sums = Join-Path $dist 'SHA256SUMS.txt'
$sumsText = $exeHash + '  ZapretTray.exe' + "`n"
[System.IO.File]::WriteAllText($sums, $sumsText, (New-Object System.Text.ASCIIEncoding))
if (-not $Quiet) {
    Write-Host ("Built:   {0}" -f $out)
    Write-Host ("Size:    {0} bytes" -f $size)
    Write-Host ("SHA-256: {0}" -f $exeHash)
    Write-Host ("SUMS:    {0}" -f $sums)
}
