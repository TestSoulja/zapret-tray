# ASCII-only stub used by tests in place of fix-discord-media.ps1.
# It is invoked by the real embedded run.ps1 wrapper through powershell.exe -File.
$ErrorActionPreference = 'Continue'

if ($args -contains '-StubMenu') {
    "menu=[$env:DISCORD_MEDIA_FIX_MENU]"
}
if ($args -contains '-StubStdin') {
    $line = [Console]::In.ReadLine()
    "stdin=[$line]"
}
if ($args -contains '-StubCyrillic') {
    # "Privet, mir" in Russian, built from code points to keep this file ASCII.
    $text = -join ([char[]](0x041F,0x0440,0x0438,0x0432,0x0435,0x0442,0x002C,0x0020,0x043C,0x0438,0x0440))
    "cyr=[$text]"
}
if ($args -contains '-StubErr') {
    [Console]::Error.WriteLine('stub-stderr-line')
}
"argc=$($args.Count)"
for ($i = 0; $i -lt $args.Count; $i++) {
    "arg[$i]=$($args[$i])"
}

$sleepMs = 0
$exitCode = 0
$native = $null
for ($i = 0; $i -lt $args.Count; $i++) {
    if ($args[$i] -eq '-StubSleepMs' -and ($i + 1) -lt $args.Count) { $sleepMs = [int]$args[$i + 1] }
    if ($args[$i] -eq '-StubExit' -and ($i + 1) -lt $args.Count) { $exitCode = [int]$args[$i + 1] }
    if ($args[$i] -eq '-StubNativeExit' -and ($i + 1) -lt $args.Count) { $native = [int]$args[$i + 1] }
}
if ($sleepMs -gt 0) { Start-Sleep -Milliseconds $sleepMs }

if ($args -contains '-StubNativeThenReturn') {
    cmd.exe /c "exit 5"
    return
}
if ($args -contains '-StubThrow') {
    throw 'stub-boom'
}
if ($null -ne $native) {
    cmd.exe /c "exit $native"
}
if ($args -contains '-StubExitNow' -or ($args -contains '-StubNativeExit')) {
    exit $exitCode
}
if ($exitCode -ne 0) {
    exit $exitCode
}
"stub-done"
