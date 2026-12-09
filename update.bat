@echo off
rem ============================================================
rem  Double-click to update this folder from GitHub (main), then open the viewer.
rem  - Only fast-forwards; never overwrites your local changes.
rem  - If the plugin sources changed, it tells you to rebuild. It does NOT rebuild
rem    by itself, because Navisworks must be closed first:  build.bat install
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
if "%OLD%"=="%NEW%" goto :uptodate
echo Updated: %OLD:~0,7% to %NEW:~0,7%
git diff --quiet %OLD% %NEW% -- src build.bat bundle
if errorlevel 1 goto :pluginchanged
goto :openviewer

:uptodate
echo Already up to date.
goto :openviewer

:pluginchanged
echo.
echo [NOTE] The Navisworks plugin sources changed.
echo        To use the new plugin: close Navisworks, run build.bat install, then restart Navisworks.
echo        The viewer does not need this.
echo.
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
