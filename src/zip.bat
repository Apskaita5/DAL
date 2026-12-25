@echo off
setlocal EnableExtensions DisableDelayedExpansion

rem ===== Locate 7-Zip (PATH first, then default install folders) =====
set "SEVENZIP="
for %%P in (7z.exe) do set "SEVENZIP=%%~$PATH:P"
if not defined SEVENZIP if exist "%ProgramFiles%\7-Zip\7z.exe" set "SEVENZIP=%ProgramFiles%\7-Zip\7z.exe"
if not defined SEVENZIP if exist "%ProgramFiles(x86)%\7-Zip\7z.exe" set "SEVENZIP=%ProgramFiles(x86)%\7-Zip\7z.exe"
if not defined SEVENZIP (
    echo 7-Zip not found. Install it or add 7z.exe to PATH.
    exit /b 1
)

rem ===== Archive name: <current folder name>_<yyyyMMdd_HHmmss>.zip =====
for %%I in ("%CD%") do set "BASENAME=%%~nxI"
for /f %%T in ('powershell -NoProfile -Command "Get-Date -Format yyyyMMdd_HHmmss"') do set "TS=%%T"
set "ZIP=%CD%\%BASENAME%_%TS%.zip"

rem ===== Exclusions (applied recursively at any depth) =====
set "EXCL=-xr!.vs -xr!bin -xr!obj -xr!packages -xr!TestResults -xr!*.user -xr!*.suo"

rem ===== Add each subfolder to the same archive =====
for /d %%D in (*) do (
    echo Adding "%%D" ...
    "%SEVENZIP%" a -tzip "%ZIP%" "%%D" %EXCL% -bso0 -bsp0
    if errorlevel 2 (
        echo 7-Zip failed on "%%D".
        exit /b 1
    )
)

echo.
echo Done: "%ZIP%"
endlocal