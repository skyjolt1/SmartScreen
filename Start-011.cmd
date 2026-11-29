@echo off
powershell.exe -NoProfile -Command "$r=Join-Path $env:ProgramFiles 'Intel\PresentMon'; if(Get-ChildItem $r -Filter PresentMonAPI2.dll -Recurse -ErrorAction SilentlyContinue | Select-Object -First 1){exit 0}else{exit 1}"
if not errorlevel 1 goto launch
echo The new capture backend requires the official Intel PresentMon Service.
echo The verified Intel-signed installer is already downloaded.
choice /C YN /M "Install Intel PresentMon now"
if errorlevel 2 goto launch
powershell.exe -NoProfile -Command "$ErrorActionPreference='Stop'; $p=Join-Path $HOME 'Downloads\PresentMon-v2.3.1.msi'; if((Get-FileHash $p -Algorithm SHA256).Hash -ne '763B341F6D591A31C8FD870011FB4F798F4ADA0D5BD9F4B8286DC364EEA78090'){throw 'Installer hash mismatch'}; $s=Get-AuthenticodeSignature $p; if($s.Status -ne 'Valid' -or $s.SignerCertificate.Subject -notmatch 'Intel Corporation'){throw 'Invalid installer signature'}; $i=Start-Process msiexec.exe -ArgumentList ('/i '+[char]34+$p+[char]34) -Verb RunAs -Wait -PassThru; if($i.ExitCode -notin @(0,3010)){throw ('Installer exit code '+$i.ExitCode)}; if($i.ExitCode -eq 3010){Write-Host 'Installer requests a restart.'}"
if errorlevel 1 (pause & exit /b 1)
:launch
powershell.exe -NoProfile -Command "Start-Process -FilePath '%~dp0bin\Alpha011\SmartScreen.exe' -WorkingDirectory '%~dp0' -ArgumentList '--gui' -Verb RunAs"
if errorlevel 1 pause
