namespace SiteEngine.Entities;

// One value of the site's mail setup, kept by the shared Delfraisse.Mail package
// (MailAccountStore): the account, the encrypted password, the sending limits,
// a pause after a hard failure, and how far the bounce check has read. WebApp's
// MailSettingsStorage reads and writes these; nothing else should.
public class MailSetting
{
	public string Key { get; set; } = string.Empty;
	public string Value { get; set; } = string.Empty;
	public DateTimeOffset UpdatedUtc { get; set; } = DateTimeOffset.UtcNow;
}
