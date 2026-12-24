@echo off
rem Builds SmallestSun.exe with the C# compiler that comes with Windows. Nothing to install.
cd /d "%~dp0"
"%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe" -nologo -optimize -unsafe -platform:x64 -out:SmallestSun.exe src\*.cs
if errorlevel 1 (echo Build failed. & exit /b 1)
echo Built SmallestSun.exe
