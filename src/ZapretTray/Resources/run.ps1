[Console]::OutputEncoding = New-Object System.Text.UTF8Encoding($false)
[Console]::InputEncoding = New-Object System.Text.UTF8Encoding($false)
$OutputEncoding = [Console]::OutputEncoding
# The tray closes the child's stdin immediately. When the parent console code page
# is UTF-8, Process.Start may prepend a UTF-8 BOM to the redirected stdin; drop it
# so the engine sees a clean, empty stdin (EOF).
if ([Console]::IsInputRedirected) {
    $stdin = [Console]::In
    if ($stdin.Peek() -eq 0xFEFF) { [void]$stdin.Read() }
}
& (Join-Path $PSScriptRoot 'fix-discord-media.ps1') @args
# fix-discord-media.ps1 ends either with `exit <code>` (then $? is false and
# $LASTEXITCODE holds the engine exit code) or with a normal return / end of
# script (which means code 0). After a normal return $LASTEXITCODE may still
# hold the exit code of the last native tool (curl.exe), so it must be ignored
# in that case.
if ($?) { exit 0 }
if ($LASTEXITCODE) { exit $LASTEXITCODE }
exit 1
