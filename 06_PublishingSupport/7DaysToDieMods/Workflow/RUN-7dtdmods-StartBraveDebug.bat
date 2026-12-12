@echo off
setlocal
cd /d "%~dp0"

echo === Start Dedicated Brave Automation Window (port 9222) ===
echo Your personal Brave can stay open -- this runs in its own isolated profile!

python SCRIPT-7dtdmods-Playwright.py start-chrome-debug
if errorlevel 1 (
  echo FAILED to start Brave automation window.
  pause
  exit /b 1
)

echo.
echo Brave automation window is ready on port 9222.
echo Log in once on 7DaysToDieMods if prompted, then leave it open.
endlocal
