@echo off
setlocal

rem Runs Central Portal straight from the source, no publish step, under
rem "dotnet watch": saving a file applies simple changes (Razor markup, CSS,
rem method bodies) to the running site; press Ctrl+R in this window to
rem rebuild and restart for anything else. Changes to SiteEngine and the
rem tools under Tools\ are watched too.
rem Uses the "https" profile in WebApp\Properties\launchSettings.json:
rem   https://localhost:7238 (matches PortalDomain in the dev database, so
rem   group sites work at https://<hostname>.localhost:7238) and http://localhost:5115.
rem Development environment: sign-in codes aren't emailed; on localhost the
rem login page shows the code instead.
rem Ctrl+R restarts, Ctrl+C stops.

pushd "%~dp0"

tasklist /FI "IMAGENAME eq WebApp.exe" | find /I "WebApp.exe" >nul
if %ERRORLEVEL%==0 (
    echo A WebApp process appears to be running, perhaps from publish-local-run.bat.
    echo Stop it first, or it may hold the port.
    echo.
    pause
)

echo Building and starting Central Portal at https://localhost:7238 (watching for changes) ...
echo.

dotnet watch run --project .\WebApp\WebApp.csproj --launch-profile https
set EXITCODE=%ERRORLEVEL%

popd
if %EXITCODE% neq 0 (
    echo.
    echo Central Portal stopped with an error ^(exit code %EXITCODE%^).
    pause
)
exit /b %EXITCODE%
