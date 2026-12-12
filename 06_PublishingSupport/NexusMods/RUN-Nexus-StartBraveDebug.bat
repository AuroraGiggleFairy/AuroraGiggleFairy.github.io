@echo off
setlocal
cd /d "%~dp0"

echo === Start Dedicated Brave Automation Window (port 9222) ===
echo.
echo Your personal Brave can stay open -- this runs in its own isolated profile!
echo Once the window opens, log in if prompted.
echo.

set "PYTHON_EXE=%~dp0..\..\.venv\Scripts\python.exe"
if not exist "%PYTHON_EXE%" (
    set "PYTHON_EXE=python"
)

"%PYTHON_EXE%" Workflow\SCRIPT-NexusPlaywright.py start-brave-debug
if errorlevel 1 (
    echo.
    echo FAILED to start Brave automation window on port 9222.
    pause
    exit /b 1
)

echo.
echo Brave is running and listening on port 9222.
pause
