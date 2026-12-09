@echo off
rem ============================================================
rem  Build NavisMeshTest.dll (mesh export test, separate from the main plugin).
rem  Usage:  build-meshtest.bat            compile only
rem          build-meshtest.bat install    compile, then install as a per-user bundle
rem ============================================================
setlocal

rem ---------- EDIT THESE (same values as ..\build.bat) ----------
set "NAVIS_DIR=C:\Program Files\Autodesk\Navisworks Manage 2023"
set "CSC=C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
rem --------------------------------

set "ASM_NAME=NavisMeshTest"
set "OUT_DIR=%~dp0..\bin"

if not exist "%CSC%" (
  echo [ERROR] csc.exe not found: %CSC%
  exit /b 1
)
for %%F in (Autodesk.Navisworks.Api.dll Autodesk.Navisworks.ComApi.dll Autodesk.Navisworks.Interop.ComApi.dll) do (
  if not exist "%NAVIS_DIR%\%%F" (
    echo [ERROR] %%F not found in: %NAVIS_DIR%
    echo         Edit NAVIS_DIR at the top of this file.
    exit /b 1
  )
)
if not exist "%OUT_DIR%" mkdir "%OUT_DIR%"

"%CSC%" /nologo /target:library /platform:x64 /optimize+ /debug:pdbonly /langversion:5 /codepage:65001 /warn:4 ^
  /out:"%OUT_DIR%\%ASM_NAME%.dll" ^
  /lib:"%NAVIS_DIR%" ^
  /reference:Autodesk.Navisworks.Api.dll /reference:Autodesk.Navisworks.ComApi.dll /reference:Autodesk.Navisworks.Interop.ComApi.dll ^
  /reference:System.dll /reference:System.Core.dll /reference:System.Windows.Forms.dll ^
  "%~dp0MeshTestPlugin.cs"
if errorlevel 1 (
  echo.
  echo [FAILED] Build failed. Send me the error text.
  exit /b 1
)
echo.
echo [OK] Built: %OUT_DIR%\%ASM_NAME%.dll

if /i not "%~1"=="install" goto :done

set "BUNDLE=%APPDATA%\Autodesk\ApplicationPlugins\%ASM_NAME%.bundle"
set "DEST=%BUNDLE%\Contents\v20"
if not exist "%DEST%" mkdir "%DEST%"
copy /y "%~dp0PackageContents.xml" "%BUNDLE%\" >nul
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
