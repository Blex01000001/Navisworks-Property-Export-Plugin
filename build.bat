@echo off
rem ============================================================
rem  Build NavisPropertyExport.dll with the csc.exe that ships with Windows.
rem  Usage:  build.bat            compile only
rem          build.bat install    compile, then copy to the per-user plugin folder
rem ============================================================
setlocal

rem ---------- EDIT THESE ----------
rem Navisworks install folder (must contain Autodesk.Navisworks.Api.dll)
set "NAVIS_DIR=C:\Program Files\Autodesk\Navisworks Simulate 2023"
rem Per-user plugin root: %APPDATA%\<this name>\Plugins\<PluginName>\<PluginName>.dll
set "NAVIS_APPDATA_NAME=Autodesk Navisworks Simulate 2023"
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
if not exist "%OUT_DIR%" mkdir "%OUT_DIR%"

rem /codepage:65001 : source files are UTF-8 (they contain Chinese UI text)
rem /lib            : lets csc find Navisworks' own dependent DLLs
"%CSC%" /nologo /target:library /platform:x64 /optimize+ /debug:pdbonly /langversion:5 /codepage:65001 /warn:4 ^
  /out:"%OUT_DIR%\%ASM_NAME%.dll" ^
  /lib:"%NAVIS_DIR%" ^
  /reference:Autodesk.Navisworks.Api.dll ^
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

set "DEST=%APPDATA%\%NAVIS_APPDATA_NAME%\Plugins\%ASM_NAME%"
if not exist "%DEST%" mkdir "%DEST%"
copy /y "%OUT_DIR%\%ASM_NAME%.dll" "%DEST%\" >nul
if errorlevel 1 (
  echo [ERROR] Copy failed. Close Navisworks first - it locks the DLL.
  exit /b 1
)
echo [OK] Installed to: %DEST%

:done
endlocal
