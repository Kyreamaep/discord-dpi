@echo off
setlocal
title Discord DPI kurulumu
set "SRC=%~dp0"
set "DST=%USERPROFILE%\DiscordDPI"
set "DIS=%LOCALAPPDATA%\Discord"
set "CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if not exist "%CSC%" set "CSC=%WINDIR%\Microsoft.NET\Framework\v4.0.30319\csc.exe"
if not exist "%SRC%DiscordDPI.cs" (
  echo Once zip dosyasini bir klasore cikar, sonra o klasordeki KUR'a cift tikla.
  goto son
)
if not exist "%CSC%" (
  echo Windows'un .NET Framework 4 derleyicisi bulunamadi.
  goto son
)
taskkill /im DiscordDPI.exe /f >nul 2>&1
if not exist "%DST%" mkdir "%DST%"
copy /y "%SRC%DiscordDPI.cs" "%DST%\" >nul
copy /y "%SRC%KALDIR.cmd" "%DST%\" >nul
call :derle
if errorlevel 1 (
  echo Derleme olmadi. Yukaridaki yaziyi gonder.
  goto son
)
rem Yarim kalmis proxy kurali varsa geri al, surum secimini varsayilana (klasik) dondur
start "" /b /wait "%DST%\DiscordDPI.exe" --temizle
del /q "%DST%\surum.txt" 2>nul

call :discordvarmi
if not errorlevel 1 goto kisayol
call :discordkur
if errorlevel 1 goto son
call :derle

:kisayol
powershell -NoProfile -Command "$l=(New-Object -ComObject WScript.Shell).CreateShortcut([Environment]::GetFolderPath('Desktop')+'\Discord DPI.lnk'); $l.TargetPath=$env:DST+'\DiscordDPI.exe'; $l.WorkingDirectory=$env:DST; $l.Save()"
if errorlevel 1 (
  echo Kisayol olusturulamadi. Programi buradan acabilirsin: %DST%\DiscordDPI.exe
  goto son
)
echo.
echo Kuruldu. Bundan sonra Discord'u masaustundeki "Discord DPI" ile ac.
call :imza
goto son

rem --- Discord kurulu mu? 0 = evet. Kuruluysa hicbir seyine dokunulmaz.
:discordvarmi
for /d %%D in ("%DIS%\app-*") do if exist "%%D\Discord.exe" exit /b 0
for /d %%D in ("%DIS%\phoenix-*") do if exist "%%D\Discord.exe" exit /b 0
exit /b 1

:discordkur
echo Discord kurulu degil. Resmi kurulum indiriliyor, yaklasik 160 MB, birkac dakika surebilir...
set "TMPD=%TEMP%\DiscordDPI-kurulum"
set "SETUP=%TMPD%\DiscordSetup.exe"
if not exist "%TMPD%" mkdir "%TMPD%"
start "" /b /wait "%DST%\DiscordDPI.exe" --discord-indir "%SETUP%"
if errorlevel 1 (
  echo Indirilemedi. Internetini kontrol edip tekrar dene.
  echo Olmazsa su dosyayi gonder: %DST%\son-oturum.log
  exit /b 1
)
powershell -NoProfile -Command "$s=Get-AuthenticodeSignature -LiteralPath $env:SETUP; if($s.Status -eq 'Valid' -and $s.SignerCertificate.Subject -match 'O=Discord Inc\.'){exit 0}; exit 1"
if errorlevel 1 (
  echo Indirilen dosyanin Discord imzasi dogrulanamadi, kurulmadi.
  del /q "%SETUP%" 2>nul
  exit /b 1
)
echo Imza dogru: Discord Inc. Discord kuruluyor...
"%SETUP%" --silent
set /a BEKLE=0
:bekle
call :discordvarmi
if not errorlevel 1 goto discordtamam
set /a BEKLE+=1
if %BEKLE% geq 60 (
  echo Discord kurulumu tamamlanamadi. Tekrar dene.
  exit /b 1
)
ping -n 3 127.0.0.1 >nul
goto bekle
:discordtamam
del /q "%SETUP%" 2>nul
rmdir "%TMPD%" 2>nul
echo Discord kuruldu.
exit /b 0

:derle
set "ICON="
if exist "%DIS%\app.ico" set ICON=/win32icon:"%DIS%\app.ico"
"%CSC%" /nologo /optimize+ /target:winexe /out:"%DST%\DiscordDPI.exe" %ICON% /r:System.Management.dll /r:System.Windows.Forms.dll "%DST%\DiscordDPI.cs"
exit /b %errorlevel%

:imza
echo.
echo   made by
echo.
echo   #  #  #   #  ###   ####   ##   #   #
echo   # #    # #   #  #  #     #  #  ## ##
echo   ##      #    ###   ###   ####  # # #
echo   # #     #    # #   #     #  #  #   #
echo   #  #    #    #  #  ####  #  #  #   #
echo.
echo   github.com/Kyreamaep/discord-dpi
exit /b 0

:son
echo.
pause
