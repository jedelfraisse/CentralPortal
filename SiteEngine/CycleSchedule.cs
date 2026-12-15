using SiteEngine.Entities;
using SiteEngine.Enums;

namespace SiteEngine;

// Works out a type's yearly Operational Cycles from its repeat settings
// (OrganizationType.CycleRepeatsYearly...). Dates are whole days in UTC: a
// cycle runs from its start date to the day before the next one starts.
public static class CycleSchedule
{
	public sealed record YearCycle(string Label, DateTimeOffset Start, DateTimeOffset End);

	// The yearly cycle that starts in startYear.
	public static YearCycle For(OrganizationType type, int startYear)
	{
		var start = StartOf(type, startYear);
		var next = StartOf(type, startYear + 1);
		var endYear = next.AddDays(-1).Year;
		var label = type.CycleLabelStyle switch
		{
			CycleLabelStyle.StartYear => $"{startYear}",
			CycleLabelStyle.FiscalYear => $"FY{endYear}",
			_ => endYear == startYear ? $"{startYear}" : $"{startYear}-{endYear}",
		};
		return new YearCycle(label, start, next.AddDays(-1));
	}

	// The yearly cycle running on a date.
	public static YearCycle Containing(OrganizationType type, DateTimeOffset date)
	{
		var year = date.UtcDateTime.Date < StartOf(type, date.Year).UtcDateTime ? date.Year - 1 : date.Year;
		return For(type, year);
	}

	private static DateTimeOffset StartOf(OrganizationType type, int year)
	{
		var month = Math.Clamp(type.CycleStartMonth, 1, 12);
		var day = Math.Clamp(type.CycleStartDay, 1, DateTime.DaysInMonth(year, month));
		return new DateTimeOffset(year, month, day, 0, 0, 0, TimeSpan.Zero);
	}
}
