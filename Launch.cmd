@echo off
setlocal
set "arg="
if /i "%~1"=="-CheckOnly" set "arg=-CheckOnly"
if /i "%~1"=="--check-only" set "arg=-CheckOnly"
if /i "%~1"=="--verify" set "arg=-Verify"
powershell.exe -NoProfile -ExecutionPolicy Bypass -File "%~dp0Daybreak\Start.ps1" %arg%
if errorlevel 1 (
  pause
  exit /b 1
)
endlocal
exit /b 0
