@echo off
rem ============================================================
rem  Double-click to update this folder from GitHub (main), install the plugin if
rem  needed, then open the viewer.
rem  - Only fast-forwards; never overwrites your local changes.
rem  - Plugin: if its sources changed since the last install, it runs build.bat install,
rem    unless Navisworks is running (the DLL is locked then): it skips and says so,
rem    and the next run tries again. The last installed commit is kept in bin\installed-commit.txt.
rem  NOTE for editors: never put an unescaped closing parenthesis inside an echo
rem  that sits in a parenthesized block - it ends the block and breaks the script.
rem  This file uses goto labels instead of blocks for that reason.
rem ============================================================
setlocal
cd /d "%~dp0"

where git >nul 2>nul
if errorlevel 1 goto :nogit

git rev-parse --is-inside-work-tree >nul 2>nul
if errorlevel 1 goto :notrepo

set "BRANCH="
for /f "delims=" %%b in ('git rev-parse --abbrev-ref HEAD') do set "BRANCH=%%b"
if /i "%BRANCH%"=="main" goto :onmain
echo [WARN] Current branch is "%BRANCH%", not main. Switching to main...
git checkout main
if errorlevel 1 goto :nocheckout

:onmain
for /f "delims=" %%h in ('git rev-parse HEAD') do set "OLD=%%h"

echo Updating from GitHub...
git pull --ff-only origin main
if errorlevel 1 goto :pullfail

for /f "delims=" %%h in ('git rev-parse HEAD') do set "NEW=%%h"
echo.
if "%OLD%"=="%NEW%" echo Already up to date.
if not "%OLD%"=="%NEW%" echo Updated: %OLD:~0,7% to %NEW:~0,7%

rem ---- plugin: install when sources changed since the last installed commit ----
set "MARK=%~dp0bin\installed-commit.txt"
set "INST="
if exist "%MARK%" set /p INST=<"%MARK%"
if "%INST%"=="" goto :needplugin
git diff --quiet %INST% %NEW% -- src build.bat bundle
if errorlevel 1 goto :needplugin
echo Plugin is up to date.
goto :openviewer

:needplugin
tasklist /fi "imagename eq Roamer.exe" 2>nul | find /i "Roamer.exe" >nul
if not errorlevel 1 goto :navisrunning
echo.
echo Installing the Navisworks plugin...
call "%~dp0build.bat" install
if errorlevel 1 goto :buildfail
if not exist "%~dp0bin" mkdir "%~dp0bin"
>"%MARK%" echo %NEW%
echo Plugin installed. Restart Navisworks to use it.
goto :openviewer

:navisrunning
echo.
echo [SKIP] The plugin has an update, but Navisworks is running, so it was not installed.
echo        Close Navisworks and run update.bat again to install it.
pause
goto :openviewer

:buildfail
echo.
echo [ERROR] Building or installing the plugin failed. See the messages above.
pause
goto :openviewer

:openviewer
start "" "%~dp0viewer\index.html"
endlocal
exit /b 0

:nogit
echo [ERROR] git was not found in PATH.
pause
exit /b 1

:notrepo
echo [ERROR] This folder is not a git repository. It looks like a downloaded zip.
echo         Clone it once instead, then run update.bat from the cloned folder:
echo           git clone https://github.com/Blex01000001/Navisworks-Property-Export-Plugin.git
pause
exit /b 1

:nocheckout
echo [ERROR] Could not switch to main. Commit or discard local changes first.
pause
exit /b 1

:pullfail
echo.
echo [ERROR] Update failed. Check the network, or local changes that conflict with the update.
pause
exit /b 1
