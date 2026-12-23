namespace WebApp.Services;

// Small in-memory record of system-level facts that describe *this running
// process*, not portal content — so they don't belong in PortalConfig/the
// database. Populated once by Program.cs at startup. Resets on every restart;
// that's intentional: it's inherently scoped to "since this process last
// started". (Email's status is the shared mail package's: the Email Server
// page shows it.)
public sealed class SystemDiagnosticsState
{
	public DateTimeOffset? LastStartupValidationUtc { get; private set; }

	public void RecordStartupValidation() => LastStartupValidationUtc = DateTimeOffset.UtcNow;
}
