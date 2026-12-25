@echo off
rem Builds both programs with the C# compiler that comes with Windows. Nothing to install.
cd /d "%~dp0"
set CSC="%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
%CSC% -nologo -optimize -unsafe -platform:x64 -out:SmallestSun.exe src\*.cs
if errorlevel 1 (echo The terminal version did not build. & exit /b 1)
%CSC% -nologo -optimize -unsafe -platform:x64 -target:winexe -define:HD -r:System.Windows.Forms.dll -r:System.Drawing.dll -out:SmallestSunHD.exe src\hd\*.cs src\World.cs src\Levels.cs src\Dev.cs src\Audio.cs src\Render.cs src\Sprites.cs src\Extras.cs src\Friends.cs src\Wardrobe.cs src\Save.cs src\Controls.cs src\Rival.cs src\Game.cs
if errorlevel 1 (echo The HD version did not build. & exit /b 1)
echo Built SmallestSun.exe and SmallestSunHD.exe
