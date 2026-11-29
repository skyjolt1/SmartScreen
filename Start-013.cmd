@echo off
powershell.exe -NoProfile -Command "Start-Process -FilePath '%~dp0bin\Alpha013\SmartScreen.exe' -WorkingDirectory '%~dp0' -ArgumentList '--gui' -Verb RunAs"
