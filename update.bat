@echo off
rem ============================================================
rem  Double-click to update this folder from GitHub (main), then open the viewer.
rem  - Only fast-forwards; never overwrites your local changes.
rem  - If the plugin sources changed, it tells you to rebuild (it does NOT rebuild
rem    by itself, because Navisworks must be closed first):
rem        build.bat install
rem ============================================================
setlocal
cd /d "%~dp0"

where git >nul 2>nul
if errorlevel 1 (
  echo [ERROR] git was not found in PATH.
  pause
  exit /b 1
)

git rev-parse --is-inside-work-tree >nul 2>nul
if errorlevel 1 (
  echo [ERROR] This folder is not a git repository (it looks like a downloaded zip).
  echo         Clone it once instead, then run update.bat from the cloned folder:
  echo           git clone https://github.com/Blex01000001/Navisworks-Property-Export-Plugin.git
  pause
  exit /b 1
)

for /f "delims=" %%b in ('git rev-parse --abbrev-ref HEAD') do set "BRANCH=%%b"
if /i not "%BRANCH%"=="main" (
  echo [WARN] Current branch is "%BRANCH%", not main. Switching to main...
  git checkout main
  if errorlevel 1 (
    echo [ERROR] Could not switch to main. Commit or discard local changes first.
    pause
    exit /b 1
  )
)

for /f "delims=" %%h in ('git rev-parse HEAD') do set "OLD=%%h"

echo Updating from GitHub...
git pull --ff-only origin main
if errorlevel 1 (
  echo.
  echo [ERROR] Update failed. Check the network, or local changes that conflict with the update.
  pause
  exit /b 1
)

for /f "delims=" %%h in ('git rev-parse HEAD') do set "NEW=%%h"

echo.
if "%OLD%"=="%NEW%" (
  echo Already up to date.
) else (
  echo Updated: %OLD:~0,7% -^> %NEW:~0,7%
  git diff --quiet %OLD% %NEW% -- src build.bat bundle
  if errorlevel 1 (
    echo.
    echo [NOTE] The Navisworks plugin sources changed.
    echo        To use the new plugin: close Navisworks, then run build.bat install, then restart Navisworks.
    echo        ^(The viewer does not need this.^)
    echo.
    pause
  )
)

start "" "%~dp0viewer\index.html"
endlocal
