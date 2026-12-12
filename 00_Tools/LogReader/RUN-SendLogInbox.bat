@echo off
setlocal
set "HERE=%~dp0"
cd /d "%HERE%"

py -3 "%HERE%SCRIPT-SendLogInbox.py"
set "EXIT_CODE=%ERRORLEVEL%"
echo.
if not "%EXIT_CODE%"=="0" (
    echo SendLog inbox failed with code %EXIT_CODE%.
)
pause
exit /b %EXIT_CODE%
