@echo off
powershell.exe -NoProfile -Command "Start-Process -FilePath '%~dp0bin\Alpha015\SmartScreen.exe' -WorkingDirectory '%~dp0' -ArgumentList '--gui' -Verb RunAs"
