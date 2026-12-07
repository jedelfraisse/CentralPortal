# Graceful publish — as built for Central Portal

The plan below came from another project that publishes with a local batch
file. Central Portal deploys from GitHub Actions over FTP to Plesk/IIS, so it
is adapted like this:

| Plan | Central Portal |
|---|---|
| `UpdateNotice` singleton + `UpdateNoticeBanner` | `WebApp/Services/UpdateNotice.cs`, `WebApp/Components/Shared/UpdateNoticeBanner.razor` (rendered from `Routes.razor`, so every layout gets it) |
| Live user count from a circuit tracker | `ActiveCircuitTracker` + `TrackingCircuitHandler` (same file). Everyone with the site open is counted: each signed-in person once, plus each anonymous tab (admins too). |
| `POST /maintenance/update-notice`, loopback only | Same URL, but the deploy runs on GitHub, not the server, so loopback can't work. Instead the deploy uploads a random one-time token over FTP to the content root (`update-notice.token`, never served) and sends it in an `X-Update-Token` header. Only someone with FTP access can do that. The token must be under 15 minutes old and is deleted when used; anything else gets a 404. Nothing to configure. |
| `app_offline.htm` | `Deployment/app_offline.htm`, navy Central Portal styling, polls every 5 s. |
| Reconnect box | `App.razor` (`#components-reconnect-modal`) + styles in `wwwroot/portal-pages.css`. Uses the existing `/health` endpoint. |
| `PushToStage.bat` | `.github/workflows/stage.yml` and `live.yml`, using `Deployment/announce-update.sh` (announce, wait 30 s if anyone is connected; the portal's reply lists every other hosted site, which is announced to as well with a fresh token, because the host can run a subdomain such as vbccpta as its own process that never hears the portal's announcement) and `Deployment/wait-for-health.sh` (24 checks, 5 s apart). Site URLs are set in each workflow's `SITE_URL`. |
| Scheduled publish (Task Scheduler) | Not built. GitHub Actions can do this later with a `schedule:` trigger if wanted. |

Deploy order: build + test → publish → announce (maybe wait) → upload
`app_offline.htm` → FTP upload → delete `app_offline.htm` → health check.
An older build without the endpoint just answers 404, and the deploy carries
on without a warning.

---

## Original plan

Graceful publish: update warning, offline page and auto-reconnect (Blazor Server on IIS)
What it does
Before the publish, the publish script tells the running site an update is coming. Every open page shows a countdown banner. The site replies with how many people have it open (visitors, members and admins alike), and the script waits out the 30-second warning if that number is above 0.
During the publish, app_offline.htm is in the site folder, so IIS answers every request with a branded 503 page. That page checks every 5 seconds and reloads itself when the site is back.
When the circuit drops, a custom reconnect box replaces Blazor's default "Reconnecting… / Failed" box. If the server came back as a new process (the circuit is rejected), the page reloads at once. If Blazor gave up retrying, the page polls /health and reloads when the site answers. The reload keeps the URL, so people land back on the page they were on.
After the publish, the script calls /health until it gets a 200. That first request is also what starts the app under IIS, including its migrations. When run by hand, the script ends on "Press any key" so you can see how it went.
Optional: you can schedule an unattended publish through Task Scheduler. It writes a log and deletes its own task when it's done.
1. Countdown banner (server side)
UpdateNotice.cs: a singleton holding DateTime? offlineAt plus a Changed event, with Announce(TimeSpan) and Clear().

It's in memory and per process, so the restart clears it.
OfflineAt returns null once it is 5 minutes past due. That covers a script that announced an update and then never took the site offline.
UpdateNoticeBanner.razor, placed in MainLayout:

It subscribes to Changed and redraws through InvokeAsync.
A 1-second Timer runs only while a notice is up, and stops itself once the notice goes stale.
Text: "<App> is being updated in N seconds. Finish what you're typing; the page will come back on its own in about a minute." When the countdown reaches 0, or there was no wait, it says "being updated now".
CSS: position: fixed; top: 0; z-index above all other overlays, yellow (#ffc107), so it doesn't shift the layout.
Endpoint, POST /maintenance/update-notice?seconds=60 in Program.cs:

Loopback only: any caller that isn't the server itself gets a 404, so nobody on the network can put banners on people's screens. The endpoint is .AllowAnonymous().DisableAntiforgery().
It counts distinct signed-in user IDs from the live circuit/session tracker, leaving out admins (the people who run updates).
It calls notice.Announce(others > 0 ? clamp(seconds, 0, 900) : 0), so the banner never promises a countdown the script won't wait for.
It returns a plain number followed by \r\n, with Cache-Control: no-store, so a batch file can read it.
2. app_offline.htm
Plain HTML with inline CSS and JS only, because nothing else from the site can load while it's there.
It shows a spinner, "<App> is being updated", "usually takes about a minute" and "no need to refresh".
Script:

fetch(location.href, { cache: "no-store", redirect: "manual" })
  .then(r => { if (r.status !== 503) location.reload(); else schedule(); })
  .catch(schedule);   // every 5 s; after 60 s show "Still updating (N min)"
redirect: "manual" makes a redirect to the login page count as "the site is up".

3. Reconnect box (App.razor + app.css)
Blazor uses an element with id="components-reconnect-modal" when the page has one. It puts these classes on it: components-reconnect-show, -retrying, -failed, -rejected and -hide.


<div id="components-reconnect-modal" class="hi-reconnect" role="alert" aria-live="polite">
  <div class="hi-reconnect-box">spinner + "Reconnecting…" + "If it's being updated, this page will come back on its own"</div>
</div>

new MutationObserver(() => {
  const c = modal.classList;
  if (c.contains('components-reconnect-rejected') || c.contains('components-reconnect-resume-failed'))
    location.reload();                       // server restarted: it's up, so reload now
  else if (c.contains('components-reconnect-failed'))
    pollEvery4s('/health', ok => location.reload());
  else if (c.contains('components-reconnect-hide'))
    stopPolling();
}).observe(modal, { attributes: true, attributeFilter: ['class'] });
CSS: .hi-reconnect { display:none }, and with any of show/retrying/failed/rejected it becomes a fixed full-screen dim overlay with a centered box. The app needs a /health endpoint that returns 200.

4. Publish script order (PushToStage.bat)
curl -f -k -s -X POST --data "" --max-time 30 "<url>/maintenance/update-notice?seconds=60", read into OTHERS.
If OTHERS > 0, wait WARN_SECONDS. If it's 0, carry on. If it's empty (old build or site down), print a note and carry on.
Copy app_offline.htm into the site folder, wait 3 seconds for IIS to release the DLLs, run dotnet publish, then delete app_offline.htm.
Call /health every 5 seconds, up to N tries, until it returns 200. Exit 0 if it does, exit 2 if it never does.
When run by hand, pause at the end. With the nopause argument it neither waits nor pauses, because the calling script does its own.
Batch-file gotchas we hit
--data "" is required. IIS refuses a POST with no body (411 Length Required).
Use -f on curl, so an error status prints nothing rather than an HTML error page.
Check the reply is all digits. An HTML error page once got through, and cmd treated its < and > as redirection, which broke the whole run:

for /f "delims=" %%N in ('curl ...') do if not defined OTHERS set "OTHERS=%%N"
if defined OTHERS for /f "delims=0123456789" %%X in ("%OTHERS%") do set "OTHERS="
Don't use findstr to read the reply. It ignores a last line with no CRLF, so a bare 0 was lost. That's also why the endpoint sends \r\n.
Don't use timeout /t. It refuses to run without a console, which breaks scheduled runs. Use this instead:

:sleep
set /a "PINGS=%~1+1"
ping -n %PINGS% 127.0.0.1 >nul
exit /b 0
Elevation: when the script re-launches itself elevated with Start-Process -Verb RunAs, pass -ArgumentList '%~1' through. Also print that the run continues in a new window, because the original window closes.
Under IIS the app only starts on its first request. The /health loop is what starts it and runs the migrations, so in a multi-part publish, run it before starting dependent services.
5. Scheduled publish (optional, Schedule-Publish.ps1)
Usage: PushToStageAll.bat 22:00 (tomorrow if that time has passed), status or cancel.
It registers a one-time task under \<App>\ that runs cmd /c "<script>" scheduled, as the current user with -LogonType S4U -RunLevel Highest. No password is stored. The trade-off is that the run has no network credentials, which a local publish doesn't need.
ExecutionTimeLimit is 1 hour.
The scheduled entry point runs call "%~f0" unattended > log 2>&1, then -Cancels its own task. unattended sets PAUSE=rem.
When scheduling, it warns if git status shows uncommitted changes, because the scheduled run publishes the folder as it is at that time.