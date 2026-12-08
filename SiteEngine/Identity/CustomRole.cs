namespace SiteEngine.Identity;

// A role name an Organization defines for itself ("Treasurer", "Den Leader"),
// held through an OrganizationRole.
public class CustomRole
{
	public Guid Id { get; set; }
	public Guid OrganizationId { get; set; }
	public string SchoolYear { get; set; } = string.Empty; // "2026-2027"
	public string Name { get; set; } = string.Empty;
}
