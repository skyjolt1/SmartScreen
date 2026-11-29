$ErrorActionPreference='Stop'
Set-Location (Split-Path $PSScriptRoot -Parent)
dotnet build -c Release --no-restore -p:SmartScreenGui=true -o bin\Alpha023
if($LASTEXITCODE -ne 0){throw 'GUI build failed'}
$f="$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319"
$c="$f\csc.exe"
$out=Join-Path $PWD 'bin\Setup023'
New-Item -ItemType Directory -Force $out | Out-Null
$payload=Join-Path $out ('payload-'+[guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory $payload | Out-Null
$zip=Join-Path $out 'payload.zip'
try {
 $common=@('/nologo','/target:winexe','/platform:x64','/optimize+','/codepage:65001','/r:System.Windows.Forms.dll','/r:System.Core.dll','/r:Microsoft.CSharp.dll',"/r:$f\System.IO.Compression.dll","/r:$f\System.IO.Compression.FileSystem.dll")
 & $c @common '/define:REMOVE' '/win32manifest:app.manifest' "/out:$payload\Uninstall.exe" Setup\Setup.cs
 if($LASTEXITCODE -ne 0){throw 'Uninstaller compile failed'}
 Copy-Item bin\Alpha023\* $payload -Recurse -Force
 Copy-Item Docs\Tedd-LICENSE.txt,README.md,README.en.md,LICENSE $payload
 if(Test-Path $zip){Remove-Item $zip -Force}
 Add-Type -AssemblyName System.IO.Compression.FileSystem
 [IO.Compression.ZipFile]::CreateFromDirectory($payload,$zip,[IO.Compression.CompressionLevel]::Optimal,$false)
 & $c @common "/resource:$zip,payload.zip" "/out:$out\Verify.exe" Setup\Setup.cs
 if($LASTEXITCODE -ne 0){throw 'Verifier compile failed'}
 $v=Start-Process -FilePath "$out\Verify.exe" -ArgumentList '--verify' -PassThru -Wait
 if($v.ExitCode -ne 0){throw 'Embedded package verification failed'}
 & $c @common '/win32manifest:app.manifest' "/resource:$zip,payload.zip" "/out:$out\SmartScreen-Setup-0.0.23.exe" Setup\Setup.cs
 if($LASTEXITCODE -ne 0){throw 'Installer compile failed'}
 Write-Output 'INSTALLER_VERIFY_EXIT=0'
 Get-Item "$out\SmartScreen-Setup-0.0.23.exe" | Select-Object FullName,Length
} finally {
 if(Test-Path $payload){Remove-Item $payload -Recurse -Force}
}



