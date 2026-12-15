namespace WebApp.Authentication;

// Development never sends sign-in email (test addresses would bounce off the
// real mail server). Login.razor on localhost shows the code instead, through
// the usual EmailSendFailedException path; it isn't logged as a failure.
public sealed class DevelopmentEmailSkippedException()
	: Exception("Development never sends sign-in email");
