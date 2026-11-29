@echo off
powershell.exe -NoProfile -Command "Start-Process -FilePath '%~dp0bin\Release\net10.0-windows\SmartScreen.exe' -WorkingDirectory '%~dp0' -ArgumentList '--gui' -Verb RunAs"
