using System.Net;

namespace WebApp.Authentication;

public record LoginEmail(string Subject, string Text, string Html);

// The sign-in code email: a plain-text version plus an HTML version where the
// code is large and easy to read (and copy) on a phone. Inline styles and a
// table layout only, since many mail apps strip <style> blocks.
public static class LoginEmailContent
{
	// Who sent it and how to reach a person: mail filters (and people) trust
	// mail that says where it's from and gives a real contact.
	public const string SiteUrl = "https://centralportal.org";
	public const string SupportAddress = "support@centralportal.org";

	public static LoginEmail Build(string code, LoginEmailTemplate template, TimeSpan lifetime)
	{
		var (subject, intro) = template switch
		{
			LoginEmailTemplate.Welcome => ("Welcome — here's your sign-in code", "Welcome! We're glad you're here."),
			LoginEmailTemplate.WelcomeBack => ("Welcome back — here's your sign-in code", "Welcome back."),
			_ => throw new ArgumentOutOfRangeException(nameof(template), template, null)
		};

		var minutes = $"{lifetime.TotalMinutes:0}";
		var footer = $"This code will expire in {minutes} minutes. " +
			"If you didn't request this code, you can safely ignore this email.";

		var text = $"{intro}\n\nYour sign-in code is: {code}\n\n{footer}\n\n" +
			$"--\nCentral Portal\n{SiteUrl}\n\nQuestions? Contact {SupportAddress}\n";

		var c = WebUtility.HtmlEncode(code);
		var html = $"""
			<!DOCTYPE html>
			<html lang="en">
			<body style="margin:0;padding:0;background:#F6F8FB;">
			<table role="presentation" width="100%" cellpadding="0" cellspacing="0" style="background:#F6F8FB;padding:24px 12px;">
			<tr><td align="center">
			<table role="presentation" width="100%" cellpadding="0" cellspacing="0" style="max-width:480px;background:#FFFFFF;border-radius:12px;font-family:Segoe UI,Helvetica,Arial,sans-serif;color:#1A2433;">
			<tr><td style="padding:28px 28px 8px;font-size:17px;line-height:1.5;">{WebUtility.HtmlEncode(intro)}</td></tr>
			<tr><td style="padding:0 28px;font-size:15px;color:#4A5568;">Your sign-in code is:</td></tr>
			<tr><td align="center" style="padding:16px 28px 20px;">
			<div style="display:inline-block;background:#EAF1FA;border-radius:10px;padding:14px 24px;font-family:Consolas,Menlo,'Courier New',monospace;font-size:40px;font-weight:700;letter-spacing:8px;color:#003366;">{c}</div>
			</td></tr>
			<tr><td style="padding:0 28px 28px;font-size:13px;line-height:1.5;color:#4A5568;">{WebUtility.HtmlEncode(footer)}</td></tr>
			</table>
			<p style="font-family:Segoe UI,Helvetica,Arial,sans-serif;font-size:12px;line-height:1.6;color:#4A5568;margin:16px 0 0;">
			<strong>Central Portal</strong><br />
			<a href="{SiteUrl}" style="color:#003366;">centralportal.org</a><br />
			Questions? Contact <a href="mailto:{SupportAddress}" style="color:#003366;">{SupportAddress}</a>
			</p>
			</td></tr>
			</table>
			</body>
			</html>
			""";

		return new LoginEmail(subject, text, html);
	}
}
