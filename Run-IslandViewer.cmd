@echo off
setlocal
cd /d "%~dp0"

rem No island name and no package path are hardcoded here. With no arguments the viewer
rem shows the game picker (Anno 1800 / Anno 117, each with its own shipped logo); after a
rem game is chosen it lists that game's islands. Pass "<gameFolder> <island>", "--game 117",
rem "--island <stem>" or "--list-islands" to skip the windows. --list-games prints the installs.

rem Release, not Debug: the viewer's per-frame work (the Anno 117 ocean spectrum runs on the CPU)
rem is 3-5x slower in Debug - measured 14 ms/frame in Release against 38 ms in Debug for the same
rem spectrum, i.e. 37-41 fps against 10-16 at 1280x720. Pass --debug to build the Debug configuration.
set "CONFIG=Release"
for %%A in (%*) do if /I "%%A"=="--debug" set "CONFIG=Debug"
if /I "%CONFIG%"=="Debug" set "VIEWER=%~dp0src\IslandEditor.Viewer\bin\Debug\net10.0-windows\IslandViewer.dll"
if /I "%CONFIG%"=="Release" set "VIEWER=%~dp0src\IslandEditor.Viewer\bin\Release\net10.0-windows\IslandViewer.dll"

echo Building IslandViewer (%CONFIG%) with warnings treated as errors...
dotnet build "%~dp0src\IslandEditor.Viewer\IslandEditor.Viewer.csproj" -c %CONFIG%
if errorlevel 1 (
	pause
	exit /b 1
)

if not exist "%VIEWER%" (
	echo IslandViewer build completed without producing "%VIEWER%".
	pause
	exit /b 1
)

if "%~1"=="" (
	dotnet "%VIEWER%"
) else (
	dotnet "%VIEWER%" %*
)

if errorlevel 1 pause
