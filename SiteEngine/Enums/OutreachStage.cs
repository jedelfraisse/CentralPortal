namespace SiteEngine.Enums;

// Where Central Portal stands with a group it's reaching out to about joining
// or getting a website: our own simple pipeline (no CRM assumed, CLAUDE.md
// §0a). Ours, not theirs: never shown on their page or to their members.
// Separate from Visibility: a prospect is usually Private (not listed), but
// a listed group can still be a prospect for a website. See
// md/PostLaunchTasks.md "Future idea: Outreach".
public enum OutreachStage
{
	None,
	Prospect,
	Contacted,
	Interested,
	SettingUp,
	Active,
	NotInterested
}
