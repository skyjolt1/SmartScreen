$ErrorActionPreference='Stop'
Set-Location (Split-Path $PSScriptRoot -Parent)
$out=Join-Path $PWD 'bin\Setup023'
New-Item -ItemType Directory -Force $out | Out-Null
$payload=Join-Path $out ('payload-'+[guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory $payload | Out-Null
$zip=Join-Path $out 'payload.zip'
$portable=Join-Path $out 'SmartScreen-0.0.23-beta-win-x64.zip'
try {
 dotnet publish -c Release -r win-x64 --self-contained false -p:SmartScreenGui=true -p:DebugType=None -p:DebugSymbols=false -o $payload
 if($LASTEXITCODE -ne 0){throw 'GUI publish failed'}
 # Optional local PresentMon Console must not be redistributed with this package.
 if(Test-Path "$payload\Tools\PresentMon.exe"){Remove-Item "$payload\Tools\PresentMon.exe"}
 Copy-Item Docs\Tedd-LICENSE.txt,README.md,README.en.md,LICENSE $payload
 Copy-Item Docs\Licenses "$payload\Licenses" -Recurse
 Add-Type -AssemblyName System.IO.Compression.FileSystem
 if(Test-Path $portable){Remove-Item $portable}
 [IO.Compression.ZipFile]::CreateFromDirectory($payload,$portable,[IO.Compression.CompressionLevel]::Optimal,$false)
 $f="$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319"
 $c="$f\csc.exe"
 $common=@('/nologo','/target:winexe','/platform:x64','/optimize+','/codepage:65001','/r:System.Windows.Forms.dll','/r:System.Core.dll','/r:Microsoft.CSharp.dll',"/r:$f\System.IO.Compression.dll","/r:$f\System.IO.Compression.FileSystem.dll")
 & $c @common '/define:REMOVE' '/win32manifest:app.manifest' "/out:$payload\Uninstall.exe" Setup\Setup.cs
 if($LASTEXITCODE -ne 0){throw 'Uninstaller compile failed'}
 if(Test-Path $zip){Remove-Item $zip -Force}
 [IO.Compression.ZipFile]::CreateFromDirectory($payload,$zip,[IO.Compression.CompressionLevel]::Optimal,$false)
 & $c @common "/resource:$zip,payload.zip" "/out:$out\Verify.exe" Setup\Setup.cs
 if($LASTEXITCODE -ne 0){throw 'Verifier compile failed'}
 $v=Start-Process -FilePath "$out\Verify.exe" -ArgumentList '--verify' -PassThru -Wait
 if($v.ExitCode -ne 0){throw 'Embedded package verification failed'}
 $installer=Join-Path $out 'SmartScreen-Setup-0.0.23-beta.exe'
 & $c @common '/win32manifest:app.manifest' "/resource:$zip,payload.zip" "/out:$installer" Setup\Setup.cs
 if($LASTEXITCODE -ne 0){throw 'Installer compile failed'}
 $hashes=foreach($file in $installer,$portable){$h=Get-FileHash $file -Algorithm SHA256;"$($h.Hash.ToLowerInvariant())  $([IO.Path]::GetFileName($file))"}
 $hashes | Set-Content (Join-Path $out 'SHA256SUMS.txt') -Encoding ascii
 Write-Output 'INSTALLER_VERIFY_EXIT=0'
 Get-Item $installer,$portable | Select-Object Name,Length
} finally {
 if(Test-Path $payload){Remove-Item $payload -Recurse -Force}
}
