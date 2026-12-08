$csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$out = Join-Path $PSScriptRoot 'bin'
New-Item -ItemType Directory -Force $out | Out-Null
& $csc /nologo /target:winexe /optimize+ /out:"$out\Frostfire.exe" /win32icon:"$PSScriptRoot\assets\frostfire.ico" /r:System.Windows.Forms.dll /r:System.Drawing.dll /r:System.Core.dll (Get-ChildItem "$PSScriptRoot\src\*.cs").FullName
exit $LASTEXITCODE
