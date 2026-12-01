@echo off
setlocal

rem Copy the Release build to a portable run folder.
rem Usage: copy-release-to-run-folder.bat "<destination folder>"
rem    or: set SCNLAUNCHER_RUN_DIR=<destination folder>, then run it without argument.
set "PROJECT_DIR=%~dp0ScnLauncher\bin\Release\net48"
set "DEST=%~1"
if "%DEST%"=="" set "DEST=%SCNLAUNCHER_RUN_DIR%"
if "%DEST%"=="" (
  echo Usage: %~nx0 "^<destination folder^>"
  echo    or set SCNLAUNCHER_RUN_DIR to the destination folder.
  exit /b 2
)

echo Copying Release: "%PROJECT_DIR%" -^> "%DEST%"
if not exist "%PROJECT_DIR%" (
  echo The source folder does not exist: "%PROJECT_DIR%"
  echo Build the solution in Release configuration first.
  exit /b 1
)
robocopy "%PROJECT_DIR%" "%DEST%" /E /NFL /NDL /NJH /NJS /nc /ns /np
if errorlevel 8 (
  echo robocopy failed.
  exit /b 1
)
echo OK.
