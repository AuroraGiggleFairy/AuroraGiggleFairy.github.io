@echo off
setlocal

cd /d "%~dp0"

set "REPO_ROOT=%~dp0"
set "PYTHON_EXE=%REPO_ROOT%.venv\Scripts\python.exe"
set "PYTHONDONTWRITEBYTECODE=1"

if not exist "%PYTHON_EXE%" (
    echo ERROR: Python environment not found at "%PYTHON_EXE%"
    echo Run the workspace setup or recreate the .venv before using this launcher.
    echo.
    pause
    exit /b 1
)

set "MOD_NAME=%~1"
if "%MOD_NAME%"=="" (
    echo.
    set /p "MOD_NAME=Mod to publish (folder name, short name like QuickAdmin, or GigglePack): "
)
if "%MOD_NAME%"=="" (
    echo No mod name given.
    pause
    exit /b 2
)

echo ============================================================
echo  PUBLISH ONE MOD: %MOD_NAME%
echo ============================================================
echo Full publish flow for this one mod only.
echo DRY RUN is the default: nothing is written unless you add --live
echo.
echo   Dry run : RUN-Publish-OneMod.bat QuickAdmin
echo   Live    : RUN-Publish-OneMod.bat QuickAdmin --live
echo   GigglePack (pack-level): RUN-Publish-OneMod.bat GigglePack
echo   Names   : RUN-Publish-OneMod.bat --list
echo.

shift
"%PYTHON_EXE%" "%REPO_ROOT%00_Support\Automation\workflow\07_publish_one_mod.py" "%MOD_NAME%" %1 %2 %3 %4 %5 %6 %7 %8 %9
set "EXIT_CODE=%ERRORLEVEL%"

echo.
echo Publish-one-mod exited with code %EXIT_CODE%.
pause
exit /b %EXIT_CODE%