@echo off
setlocal
set "arg=-Remove"
powershell.exe -NoProfile -ExecutionPolicy Bypass -File "%~dp0Daybreak\Start.ps1" %arg%
if errorlevel 1 (
  pause
  exit /b 1
)
pause
endlocal
exit /b 0
