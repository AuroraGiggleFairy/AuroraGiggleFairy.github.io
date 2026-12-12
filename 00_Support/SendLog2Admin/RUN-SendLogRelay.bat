@echo off
setlocal
set "HERE=%~dp0"
cd /d "%HERE%"

if not exist "%HERE%DISCORD-WEBHOOK.txt" (
    echo Missing DISCORD-WEBHOOK.txt in this folder.
    echo The webhook stays here. Do not copy it into the mod zip.
    echo.
    pause
    exit /b 1
)

echo Starting SendLog2Admin relay. Leave this window open while testers send logs.
echo.
py -3 "%HERE%SCRIPT-SendLogRelay.py" %*
set "EXIT_CODE=%ERRORLEVEL%"
echo.
if not "%EXIT_CODE%"=="0" (
    echo Relay stopped with code %EXIT_CODE%.
)
pause
exit /b %EXIT_CODE%
