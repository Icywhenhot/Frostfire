$dest = Join-Path $env:LOCALAPPDATA 'Programs\Frostfire'

Get-Process Frostfire -ErrorAction SilentlyContinue | Stop-Process -Force
Remove-ItemProperty 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Run' -Name Frostfire -ErrorAction SilentlyContinue
Remove-Item (Join-Path $env:APPDATA 'Microsoft\Windows\Start Menu\Programs\Frostfire.lnk') -ErrorAction SilentlyContinue

$cleanup = @"
Get-Process OpenRGB -ErrorAction SilentlyContinue | Stop-Process -Force
Unregister-ScheduledTask -TaskName 'Frostfire OpenRGB' -Confirm:`$false -ErrorAction SilentlyContinue
"@
$encoded = [Convert]::ToBase64String([Text.Encoding]::Unicode.GetBytes($cleanup))
Start-Process powershell.exe -ArgumentList '-NoProfile', '-EncodedCommand', $encoded -Verb RunAs -WindowStyle Hidden -Wait

Start-Sleep -Seconds 1
Remove-Item $dest -Recurse -Force -ErrorAction SilentlyContinue
Write-Host 'Frostfire removed. Your settings are still in %APPDATA%\Frostfire if you reinstall.'
