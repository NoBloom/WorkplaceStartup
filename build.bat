@echo off
rem Baut WorkplaceStartup.exe mit dem C#-Compiler, der in Windows schon eingebaut ist (.NET Framework 4).
cd /d "%~dp0"
set "CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if not exist "%CSC%" set "CSC=%WINDIR%\Microsoft.NET\Framework\v4.0.30319\csc.exe"
if not exist "%CSC%" (
  echo Kein C#-Compiler gefunden. Ist .NET Framework 4 installiert?
  if not defined CI pause
  exit /b 1
)
echo Suche System.Speech.dll ...
set "SPEECH="
for /f "delims=" %%F in ('dir /s /b "%WINDIR%\Microsoft.NET\assembly\System.Speech.dll" 2^>nul') do if not defined SPEECH set "SPEECH=%%F"
if not defined SPEECH for /f "delims=" %%F in ('dir /s /b "%WINDIR%\Microsoft.NET\System.Speech.dll" 2^>nul') do if not defined SPEECH set "SPEECH=%%F"
if not defined SPEECH (
  echo System.Speech.dll wurde nicht gefunden.
  if not defined CI pause
  exit /b 1
)
echo Gefunden: %SPEECH%
"%CSC%" /nologo /codepage:65001 /target:winexe /optimize+ /out:WorkplaceStartup.exe /r:"%SPEECH%" /r:System.Web.Extensions.dll /r:System.Windows.Forms.dll /r:System.Drawing.dll /r:System.Core.dll WorkplaceStartup.cs
if errorlevel 1 (
  echo.
  echo Bauen fehlgeschlagen - siehe Meldung oben.
  if not defined CI pause
  exit /b 1
)
echo.
echo Fertig: WorkplaceStartup.exe liegt in diesem Ordner.
if not defined CI pause
