@echo off
rem ============================================================
rem  Build NavisPropertyExport.dll with the csc.exe that ships with Windows.
rem  Navisworks' .NET API is only compatible within one release, so every
rem  release gets its own DLL: bin\v18 = 2021, bin\v19 = 2022, bin\v20 = 2023.
rem
rem  Usage:  build.bat            compile only
rem          build.bat install    compile, then install as a per-user bundle (no admin needed)
rem          build.bat package    compile, then make dist\NavisPropertyExport.zip for other people
rem
rem  Where the API DLLs come from (first match wins), for each release:
rem    1. api\<year>\                                      copied from another computer
rem    2. %NAVIS_ROOT%\Navisworks Manage <year>\
rem    3. %NAVIS_ROOT%\Navisworks Simulate <year>\
rem  Needed: Autodesk.Navisworks.Api.dll, Autodesk.Navisworks.ComApi.dll,
rem          Autodesk.Navisworks.Interop.ComApi.dll
rem  Releases without these DLLs are skipped.
rem
rem  NOTE for editors: this file uses goto labels instead of parenthesized blocks,
rem  because an unescaped closing parenthesis in an echo would end the block.
rem ============================================================
setlocal

rem ---------- EDIT THESE ----------
rem Folder that contains "Navisworks Manage 2023" etc.
set "NAVIS_ROOT=C:\Program Files\Autodesk"
rem C# 5 compiler that ships with .NET Framework 4.x
set "CSC=C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
rem --------------------------------

set "ASM_NAME=NavisPropertyExport"
set "OUT_DIR=%~dp0bin"
set "BUILT="
set "MISSING="

if not exist "%CSC%" goto :nocsc

call :build 2021 v18
if errorlevel 1 goto :failed
call :build 2022 v19
if errorlevel 1 goto :failed
call :build 2023 v20
if errorlevel 1 goto :failed

if "%BUILT%"=="" goto :noapi
echo.
echo [OK] Built:%BUILT%
if not "%MISSING%"=="" echo [SKIP] No API DLLs found for:%MISSING%

if /i "%~1"=="install" goto :install
if /i "%~1"=="package" goto :package
goto :done

rem ---- per-user bundle: %APPDATA%\Autodesk\ApplicationPlugins\NavisPropertyExport.bundle ----
:install
set "BUNDLE=%APPDATA%\Autodesk\ApplicationPlugins\%ASM_NAME%.bundle"
call :fill
if errorlevel 1 exit /b 1
echo [OK] Installed bundle: %BUNDLE%
goto :done

rem ---- zip for people without this repo: bundle + viewer + instructions ----
:package
set "DIST=%~dp0dist"
set "STAGE=%DIST%\%ASM_NAME%"
if exist "%STAGE%" rmdir /s /q "%STAGE%"
if exist "%STAGE%.zip" del "%STAGE%.zip"
set "BUNDLE=%STAGE%\%ASM_NAME%.bundle"
call :fill
if errorlevel 1 exit /b 1
if not exist "%STAGE%\viewer" mkdir "%STAGE%\viewer"
copy /y "%~dp0viewer\index.html" "%STAGE%\viewer\" >nul
if errorlevel 1 goto :packfail
copy /y "%~dp0bundle\INSTALL.txt" "%STAGE%\" >nul
if errorlevel 1 goto :packfail
powershell -NoProfile -ExecutionPolicy Bypass -Command "$ErrorActionPreference='Stop'; Compress-Archive -Path ($env:STAGE + '\*') -DestinationPath ($env:STAGE + '.zip') -Force"
if errorlevel 1 goto :packfail
if not exist "%STAGE%.zip" goto :packfail
echo [OK] Package: %STAGE%.zip
if not "%MISSING%"=="" echo [WARN] This package does NOT work in Navisworks:%MISSING%
goto :done

:done
endlocal
exit /b 0

rem ============ subroutines ============

rem :build YEAR VER - compile one release; returns 0 when skipped
:build
set "API=%~dp0api\%~1"
call :hasapi
if not errorlevel 1 goto :compile
set "API=%NAVIS_ROOT%\Navisworks Manage %~1"
call :hasapi
if not errorlevel 1 goto :compile
set "API=%NAVIS_ROOT%\Navisworks Simulate %~1"
call :hasapi
if not errorlevel 1 goto :compile
set "MISSING=%MISSING% %~1"
exit /b 0

:compile
echo.
echo Building for Navisworks %~1, API from: %API%
if not exist "%OUT_DIR%\%~2" mkdir "%OUT_DIR%\%~2"
rem /codepage:65001 : source files are UTF-8 (they contain Chinese UI text)
rem /lib            : lets csc find Navisworks' own dependent DLLs
"%CSC%" /nologo /target:library /platform:x64 /optimize+ /debug:pdbonly /langversion:5 /codepage:65001 /warn:4 ^
  /out:"%OUT_DIR%\%~2\%ASM_NAME%.dll" ^
  /lib:"%API%" ^
  /reference:Autodesk.Navisworks.Api.dll /reference:Autodesk.Navisworks.ComApi.dll /reference:Autodesk.Navisworks.Interop.ComApi.dll ^
  /reference:System.dll /reference:System.Core.dll /reference:System.Drawing.dll /reference:System.Windows.Forms.dll ^
  "%~dp0src\*.cs"
if errorlevel 1 exit /b 1
set "BUILT=%BUILT% %~1"
exit /b 0

rem :hasapi - 0 when the folder %API% holds all three API DLLs
:hasapi
if not exist "%API%\Autodesk.Navisworks.Api.dll" exit /b 1
if not exist "%API%\Autodesk.Navisworks.ComApi.dll" exit /b 1
if not exist "%API%\Autodesk.Navisworks.Interop.ComApi.dll" exit /b 1
exit /b 0

rem :fill - copy the manifest and the DLLs built in this run into %BUNDLE%
:fill
if not exist "%BUNDLE%" mkdir "%BUNDLE%"
copy /y "%~dp0bundle\PackageContents.xml" "%BUNDLE%\" >nul
if errorlevel 1 goto :fillfail
for %%y in (%BUILT%) do call :filldll %%y
if exist "%BUNDLE%\copy-failed.tmp" goto :fillfail
exit /b 0

:filldll
set "VER="
if "%~1"=="2021" set "VER=v18"
if "%~1"=="2022" set "VER=v19"
if "%~1"=="2023" set "VER=v20"
if not exist "%BUNDLE%\Contents\%VER%" mkdir "%BUNDLE%\Contents\%VER%"
copy /y "%OUT_DIR%\%VER%\%ASM_NAME%.dll" "%BUNDLE%\Contents\%VER%\" >nul
if errorlevel 1 echo failed>"%BUNDLE%\copy-failed.tmp"
exit /b 0

:fillfail
if exist "%BUNDLE%\copy-failed.tmp" del "%BUNDLE%\copy-failed.tmp"
echo [ERROR] Copy failed. Close Navisworks first - it locks the DLL.
exit /b 1

:nocsc
echo [ERROR] csc.exe not found: %CSC%
exit /b 1

:noapi
echo [ERROR] No Navisworks API DLLs found for 2021, 2022 or 2023.
echo         Edit NAVIS_ROOT at the top of build.bat, or copy the DLLs into api\2021, api\2022, api\2023.
exit /b 1

:failed
echo.
echo [FAILED] Build failed. See README "Troubleshooting".
exit /b 1

:packfail
echo [ERROR] Could not create the package in: %DIST%
exit /b 1
