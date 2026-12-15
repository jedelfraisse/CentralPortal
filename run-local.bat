@echo off
setlocal

rem Runs Central Portal straight from the source, no publish step.
rem Uses the "https" profile in WebApp\Properties\launchSettings.json:
rem   https://localhost:7238 (matches PortalDomain in the dev database, so
rem   group sites work at https://<hostname>.localhost:7238) and http://localhost:5115.
rem Development environment: sign-in codes aren't emailed; on localhost the
rem login page shows the code instead.
rem Press Ctrl+C to stop.

pushd "%~dp0"

tasklist /FI "IMAGENAME eq WebApp.exe" | find /I "WebApp.exe" >nul
if %ERRORLEVEL%==0 (
    echo A WebApp process appears to be running, perhaps from publish-local-run.bat.
    echo Stop it first, or it may hold the port.
    echo.
    pause
)

echo Building and starting Central Portal at https://localhost:7238 ...
echo.

dotnet run --project .\WebApp\WebApp.csproj --launch-profile https
set EXITCODE=%ERRORLEVEL%

popd
if %EXITCODE% neq 0 (
    echo.
    echo Central Portal stopped with an error ^(exit code %EXITCODE%^).
    pause
)
exit /b %EXITCODE%
