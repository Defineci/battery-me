@echo off
rem Draws every window with sample data into build\screens (needs Windows).
setlocal
cd /d "%~dp0.."
set "CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if not exist "%CSC%" set "CSC=%WINDIR%\Microsoft.NET\Framework\v4.0.30319\csc.exe"
if not exist build mkdir build
"%CSC%" /nologo /codepage:65001 /main:Screens /out:build\screens.exe /reference:System.dll /reference:System.Core.dll /reference:System.Drawing.dll /reference:System.Windows.Forms.dll tests\Screens.cs /recurse:src\*.cs
if errorlevel 1 exit /b 1
build\screens.exe build\screens
exit /b %errorlevel%
