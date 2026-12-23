namespace SiteEngine.Enums;

// Where a new site of this type gets its masthead logo (the type's website
// starter, md/GroupsAndBusinesses.md section 3). Stored as int with explicit
// values: append, never reorder.
public enum TypeLogoRule
{
	// The group's name, or the logo it uploads.
	None = 0,

	// Generated from the National PTA template (PtaLogoGenerationService).
	// Only for PTAs: the template is a PTA logo.
	PtaTemplate = 1,
}
