using System.Text;

namespace WebApp.Services;

// Writes outgoing-email failures to <site folder>/logs/email-errors.log, so
// the real cause (wrong host, TLS/certificate mismatch, rejected login,
// undecryptable stored password, ...) can be read over FTP even when nobody
// can sign in to see it in Global Admin, and even when the host's stdout log
// capture isn't working.
//
// Never written: passwords, sign-in codes, or full recipient addresses (only
// a masked form such as "pa***@example.com").
public class EmailFailureLog(IWebHostEnvironment env, ILogger<EmailFailureLog> logger)
{
	// Past this size the file is renamed to email-errors.old.log and a fresh
	// one started, so it can never grow without bound.
	public const long MaxBytes = 512 * 1024;

	private static readonly Lock FileLock = new();

	public string FilePath { get; } = Path.Combine(env.ContentRootPath, "logs", "email-errors.log");

	public void Record(string context, string? recipient, Exception ex)
	{
		var entry = new StringBuilder()
			.Append(DateTimeOffset.UtcNow.ToString("u"))
			.Append(" | ").Append(context)
			.Append(" | to ").Append(MaskEmail(recipient))
			.AppendLine();

		var depth = 0;
		for (var e = ex; e is not null && depth < 5; e = e.InnerException, depth++)
			entry.Append("  ").Append(depth == 0 ? "" : "caused by ")
				.Append(e.GetType().FullName).Append(": ").AppendLine(e.Message);

		Append(entry.ToString());
	}

	// A one-line event with no exception (e.g. an email-repair attempt).
	public void RecordEvent(string context, string message) =>
		Append($"{DateTimeOffset.UtcNow:u} | {context} | {message}{Environment.NewLine}");

	private void Append(string text)
	{
		try
		{
			lock (FileLock)
			{
				Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
				var info = new FileInfo(FilePath);
				if (info.Exists && info.Length > MaxBytes)
					File.Move(FilePath, Path.ChangeExtension(FilePath, ".old.log"), overwrite: true);
				File.AppendAllText(FilePath, text);
			}
		}
		catch (Exception writeEx)
		{
			// Diagnostics must never break sign-in itself.
			logger.LogWarning(writeEx, "Could not write {Path}", FilePath);
		}
	}

	public static string MaskEmail(string? email)
	{
		if (string.IsNullOrWhiteSpace(email))
			return "(none)";
		var at = email.IndexOf('@');
		if (at <= 0)
			return "***";
		var local = email[..at];
		return string.Concat(local.AsSpan(0, Math.Min(2, local.Length)), "***", email.AsSpan(at));
	}
}
