@echo off
rem ============================================================
rem  Build NavisPropertyExport.dll with the csc.exe that ships with Windows.
rem  Usage:  build.bat            compile only
rem          build.bat install    compile, then install as a per-user bundle (no admin needed)
rem ============================================================
setlocal

rem ---------- EDIT THESE ----------
rem Navisworks install folder (must contain Autodesk.Navisworks.Api.dll)
set "NAVIS_DIR=C:\Program Files\Autodesk\Navisworks Manage 2023"
rem C# 5 compiler that ships with .NET Framework 4.x
set "CSC=C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
rem --------------------------------

set "ASM_NAME=NavisPropertyExport"
set "OUT_DIR=%~dp0bin"

if not exist "%CSC%" (
  echo [ERROR] csc.exe not found: %CSC%
  exit /b 1
)
if not exist "%NAVIS_DIR%\Autodesk.Navisworks.Api.dll" (
  echo [ERROR] Autodesk.Navisworks.Api.dll not found in: %NAVIS_DIR%
  echo         Edit NAVIS_DIR at the top of build.bat.
  exit /b 1
)
if not exist "%NAVIS_DIR%\Autodesk.Navisworks.ComApi.dll" (
  echo [ERROR] Autodesk.Navisworks.ComApi.dll not found in: %NAVIS_DIR%
  exit /b 1
)
if not exist "%NAVIS_DIR%\Autodesk.Navisworks.Interop.ComApi.dll" (
  echo [ERROR] Autodesk.Navisworks.Interop.ComApi.dll not found in: %NAVIS_DIR%
  exit /b 1
)
if not exist "%OUT_DIR%" mkdir "%OUT_DIR%"

rem /codepage:65001 : source files are UTF-8 (they contain Chinese UI text)
rem /lib            : lets csc find Navisworks' own dependent DLLs
"%CSC%" /nologo /target:library /platform:x64 /optimize+ /debug:pdbonly /langversion:5 /codepage:65001 /warn:4 ^
  /out:"%OUT_DIR%\%ASM_NAME%.dll" ^
  /lib:"%NAVIS_DIR%" ^
  /reference:Autodesk.Navisworks.Api.dll /reference:Autodesk.Navisworks.ComApi.dll /reference:Autodesk.Navisworks.Interop.ComApi.dll ^
  /reference:System.dll /reference:System.Core.dll /reference:System.Drawing.dll /reference:System.Windows.Forms.dll ^
  "%~dp0src\*.cs"
if errorlevel 1 (
  echo.
  echo [FAILED] Build failed. See README "Troubleshooting".
  exit /b 1
)
echo.
echo [OK] Built: %OUT_DIR%\%ASM_NAME%.dll

if /i not "%~1"=="install" goto :done

rem Per-user bundle: %APPDATA%\Autodesk\ApplicationPlugins\NavisPropertyExport.bundle
set "BUNDLE=%APPDATA%\Autodesk\ApplicationPlugins\%ASM_NAME%.bundle"
set "DEST=%BUNDLE%\Contents\v20"
if not exist "%DEST%" mkdir "%DEST%"
copy /y "%~dp0bundle\PackageContents.xml" "%BUNDLE%\" >nul
if errorlevel 1 (
  echo [ERROR] Copy of PackageContents.xml failed.
  exit /b 1
)
copy /y "%OUT_DIR%\%ASM_NAME%.dll" "%DEST%\" >nul
if errorlevel 1 (
  echo [ERROR] Copy failed. Close Navisworks first - it locks the DLL.
  exit /b 1
)
echo [OK] Installed bundle: %BUNDLE%

:done
endlocal
