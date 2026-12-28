@echo off
setlocal
title Discord DPI kaldirma
set "DST=%USERPROFILE%\DiscordDPI"
taskkill /im DiscordDPI.exe /f >nul 2>&1
timeout /t 1 /nobreak >nul 2>&1
powershell -NoProfile -Command "Remove-Item -LiteralPath ([Environment]::GetFolderPath('Desktop')+'\Discord DPI.lnk') -ErrorAction SilentlyContinue"
del /q "%DST%\DiscordDPI.exe" "%DST%\DiscordDPI.cs" "%DST%\son-oturum.log" 2>nul
echo Kaldirildi. Discord'un kendisine dokunulmadi.
pause
cd /d "%USERPROFILE%"
(del /q "%DST%\KALDIR.cmd" & rmdir "%DST%") 2>nul
