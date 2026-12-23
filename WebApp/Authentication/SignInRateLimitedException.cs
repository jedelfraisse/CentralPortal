namespace WebApp.Authentication;

// Shown to the visitor as is (Login.razor shows an InvalidOperationException's message).
public sealed class SignInRateLimitedException()
	: InvalidOperationException("Too many sign-in emails have been requested. Please wait a while and try again.");

// Sending is paused after a hard failure (the mail server refused the login, or
// said the sender is blocked). Never says why: that's on the admin Email page.
public sealed class SignInEmailPausedException(DateTimeOffset until)
	: InvalidOperationException($"Sign-in emails are paused for now because of a problem with our mail. Please try again after {until.ToLocalTime():t}.");

public sealed class SignInEmailInvalidException()
	: InvalidOperationException("That email address can't receive mail. Please check it and try again.");
