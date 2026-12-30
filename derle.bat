@echo off
rem Pil Gostergesi - Windows'un kendi C# derleyicisiyle derler. Kurulum gerekmez.
rem Builds with the C# compiler that ships with Windows. "derle.bat ci" = no pause, no start.
setlocal
cd /d "%~dp0"

set "CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if not exist "%CSC%" set "CSC=%WINDIR%\Microsoft.NET\Framework\v4.0.30319\csc.exe"
if not exist "%CSC%" (
  echo csc.exe bulunamadi / not found. .NET Framework 4 gerekli.
  if not "%~1"=="ci" pause
  exit /b 1
)

echo Derleniyor / Building...
"%CSC%" /nologo /target:winexe /optimize+ /codepage:65001 /win32icon:assets\pil.ico /win32manifest:assets\app.manifest /out:PilGostergesi.exe /reference:System.dll /reference:System.Core.dll /reference:System.Drawing.dll /reference:System.Windows.Forms.dll /recurse:src\*.cs
if errorlevel 1 (
  echo.
  echo Derleme basarisiz / Build failed.
  echo Program calisiyorsa once saatin yanindaki simgeden Cikis de, sonra tekrar dene.
  echo Devam ederse yukaridaki hata mesajini gonder.
  if not "%~1"=="ci" pause
  exit /b 1
)

if "%~1"=="ci" exit /b 0
echo.
echo Hazir / Done: PilGostergesi.exe
start "" "%~dp0PilGostergesi.exe"
