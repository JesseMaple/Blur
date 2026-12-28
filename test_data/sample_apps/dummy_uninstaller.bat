@echo off
if "%~1"=="" (
  echo uninstalled>"%~dp0uninstalled.marker"
) else (
  echo uninstalled>"%~1"
)
exit /b 0
