namespace SiteEngine.Enums;

// How a yearly Operational Cycle is labelled. Stored as int: never renumber.
public enum CycleLabelStyle
{
	// "2026-2027": a cycle that crosses New Year (a school year).
	YearSpan = 0,

	// "2026": named for the year it starts.
	StartYear = 1,

	// "FY2027": a fiscal year, named for the year it ends.
	FiscalYear = 2,
}
