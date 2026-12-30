@echo off
setlocal
cd /d "%~dp0.."
set "CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if not exist "%CSC%" set "CSC=%WINDIR%\Microsoft.NET\Framework\v4.0.30319\csc.exe"
if not exist build mkdir build
"%CSC%" /nologo /codepage:65001 /main:Tests /out:build\tests.exe /reference:System.dll /reference:System.Core.dll /reference:System.Drawing.dll /reference:System.Windows.Forms.dll tests\Tests.cs /recurse:src\*.cs
if errorlevel 1 exit /b 1
build\tests.exe
exit /b %errorlevel%
