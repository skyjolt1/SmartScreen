$root = $PSScriptRoot
$exe = Join-Path $root 'bin\Release\net10.0-windows\SmartScreen.exe'
if (!(Test-Path $exe)) { throw 'Build Release first.' }
Start-Process -FilePath $exe -WorkingDirectory $root -ArgumentList '--gui' -Verb RunAs
