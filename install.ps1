$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot
$dest = Join-Path $env:LOCALAPPDATA 'Programs\Frostfire'
$openrgbUrl = 'https://codeberg.org/OpenRGB/OpenRGB/releases/download/release_1.1/OpenRGB_1.1_Windows_64_8e16de2.zip'
$engine = 'engine\OpenRGB\OpenRGB Windows 64-bit\OpenRGB.exe'
$task = 'Frostfire OpenRGB'

Write-Host 'Building Frostfire...'
& (Join-Path $root 'build.ps1')
if ($LASTEXITCODE -ne 0) { throw 'build failed' }

Get-Process Frostfire -ErrorAction SilentlyContinue | Stop-Process -Force
Start-Sleep -Milliseconds 500
New-Item -ItemType Directory -Force $dest | Out-Null
Copy-Item (Join-Path $root 'bin\Frostfire.exe') $dest -Force

if (-not (Test-Path (Join-Path $dest $engine))) {
    $local = Join-Path $root 'engine\OpenRGB'
    $target = Join-Path $dest 'engine\OpenRGB'
    if (Test-Path $local) {
        Write-Host 'Copying OpenRGB...'
        New-Item -ItemType Directory -Force (Split-Path $target) | Out-Null
        Copy-Item $local $target -Recurse -Force
    } else {
        Write-Host 'Downloading OpenRGB 1.1...'
        $zip = Join-Path $env:TEMP 'OpenRGB_1.1.zip'
        Invoke-WebRequest -Uri $openrgbUrl -OutFile $zip -UseBasicParsing
        Expand-Archive $zip -DestinationPath $target -Force
        Remove-Item $zip
    }
}

$shell = New-Object -ComObject WScript.Shell
$link = $shell.CreateShortcut((Join-Path $env:APPDATA 'Microsoft\Windows\Start Menu\Programs\Frostfire.lnk'))
$link.TargetPath = Join-Path $dest 'Frostfire.exe'
$link.WorkingDirectory = $dest
$link.Save()

$run = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Run'
$startup = Get-ItemProperty $run -ErrorAction SilentlyContinue
if ($startup.Frostfire) {
    Set-ItemProperty $run -Name Frostfire -Value ('"' + (Join-Path $dest 'Frostfire.exe') + '" --tray')
}

Write-Host 'Registering OpenRGB to start at login (approve the admin prompt)...'
$exe = Join-Path $dest $engine
$register = @"
`$a = New-ScheduledTaskAction -Execute '$exe' -Argument '--server --startminimized' -WorkingDirectory '$(Split-Path $exe)'
`$t = New-ScheduledTaskTrigger -AtLogOn -User '$env:USERNAME'
`$p = New-ScheduledTaskPrincipal -UserId '$env:USERNAME' -LogonType Interactive -RunLevel Highest
`$s = New-ScheduledTaskSettingsSet -AllowStartIfOnBatteries -DontStopIfGoingOnBatteries -ExecutionTimeLimit ([TimeSpan]::Zero) -MultipleInstances IgnoreNew
Register-ScheduledTask -TaskName '$task' -Action `$a -Trigger `$t -Principal `$p -Settings `$s -Force | Out-Null
"@
$encoded = [Convert]::ToBase64String([Text.Encoding]::Unicode.GetBytes($register))
Start-Process powershell.exe -ArgumentList '-NoProfile', '-EncodedCommand', $encoded -Verb RunAs -WindowStyle Hidden -Wait
if (-not (Get-ScheduledTask -TaskName $task -ErrorAction SilentlyContinue)) {
    Write-Warning 'OpenRGB login task was not created. Frostfire will ask for admin each time it starts OpenRGB.'
}

if (-not (Get-CimInstance Win32_SystemDriver -Filter "Name='PawnIO'" -ErrorAction SilentlyContinue)) {
    Write-Warning 'PawnIO is not installed, so RGB RAM will not show up. Get it from https://pawnio.eu if you need it.'
}

Write-Host "Installed to $dest"
Start-Process (Join-Path $dest 'Frostfire.exe')
