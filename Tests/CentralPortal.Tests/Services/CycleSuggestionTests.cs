using SiteEngine;
using SiteEngine.Entities;
using SiteEngine.Enums;
using P = SiteEngine.CycleSuggestion.Past;

namespace CentralPortal.Tests.Services;

// The Add cycle form's suggestion learns from past cycles of the same kind.
// Modelled on a pool league: a yearly membership (the main cycle, which roles
// follow) plus Spring, Summer and Fall sessions, the Fall one running past
// New Year.
public class CycleSuggestionTests
{
	private static readonly DateTime Today = new(2026, 12, 15);

	private static OrganizationType League(bool repeats = true) => new()
	{
		CycleRepeatsYearly = repeats, CycleName = "Membership Year", CycleStartMonth = 1, CycleStartDay = 1,
		CycleLabelStyle = CycleLabelStyle.StartYear,
	};

	private static readonly List<P> Sessions =
	[
		new("Session", "Spring 2025", new(2025, 1, 13), new(2025, 4, 27)),
		new("Session", "Summer 2025", new(2025, 5, 12), new(2025, 8, 10)),
		new("Session", "Fall 2025", new(2025, 9, 8), new(2026, 1, 11)),
		new("Session", "Spring 2026", new(2026, 1, 26), new(2026, 5, 3)),
		new("Session", "Summer 2026", new(2026, 5, 18), new(2026, 8, 16)),
		new("Session", "Fall 2026", new(2026, 9, 14), new(2027, 1, 17)),
		new("Membership Year", "2026", new(2026, 1, 1), new(2026, 12, 31)),
		new("Membership Year", "2027", new(2027, 1, 1), new(2027, 12, 31)),
	];

	[Fact]
	public void A_session_rotation_comes_round_again_a_year_on()
	{
		var s = CycleSuggestion.Next(League(), Sessions, "Session", Today)!;

		// Spring followed Fall last time: Spring 2027 on last Spring's dates, a year on.
		Assert.Equal(("Session", "Spring 2027", new DateTime(2027, 1, 26), new DateTime(2027, 5, 3)), (s.Kind, s.Label, s.Start, s.End));
	}

	[Fact]
	public void The_main_yearly_cycle_follows_its_pattern()
	{
		var s = CycleSuggestion.Next(League(), Sessions, "membership year", Today)!;
		Assert.Equal(("Membership Year", "2028", new DateTime(2028, 1, 1), new DateTime(2028, 12, 31)), (s.Kind, s.Label, s.Start, s.End));
	}

	[Fact]
	public void Without_a_rotation_it_keeps_the_usual_length_gap_and_weekday()
	{
		// Nine-week sessions starting on Mondays, a week apart.
		List<P> past =
		[
			new("Session", "Session 1", new(2026, 1, 5), new(2026, 3, 8)),
			new("Session", "Session 2", new(2026, 3, 16), new(2026, 5, 17)),
			new("Session", "Session 3", new(2026, 5, 25), new(2026, 7, 26)),
		];
		var s = CycleSuggestion.Next(League(repeats: false), past, null, Today)!;

		Assert.Equal(("Session", "Session 4", new DateTime(2026, 8, 3), new DateTime(2026, 10, 4)), (s.Kind, s.Label, s.Start, s.End));
		Assert.Equal(DayOfWeek.Monday, s.Start.DayOfWeek);
	}

	[Fact]
	public void Same_named_sessions_weeks_apart_are_not_a_yearly_rotation()
	{
		List<P> past =
		[
			new("Clinic", "Clinic", new(2026, 9, 1), new(2026, 9, 28)),
			new("Clinic", "Clinic", new(2026, 10, 6), new(2026, 11, 2)),
		];
		var s = CycleSuggestion.Next(League(repeats: false), past, "Clinic", Today)!;
		Assert.Equal((new DateTime(2026, 11, 10), new DateTime(2026, 12, 7)), (s.Start, s.End));
	}

	[Fact]
	public void Year_long_cycles_move_their_label_on()
	{
		List<P> past = [new("Fiscal Year", "FY2026", new(2025, 10, 1), new(2026, 9, 30))];
		var s = CycleSuggestion.Next(League(repeats: false), past, null, Today)!;
		Assert.Equal(("FY2027", new DateTime(2026, 10, 1), new DateTime(2027, 9, 30)), (s.Label, s.Start, s.End));
	}

	[Fact]
	public void A_kind_with_no_history_suggests_nothing()
	{
		Assert.Null(CycleSuggestion.Next(League(repeats: false), Sessions, "Tournament", Today));
	}

	[Fact]
	public void Roles_follow_only_the_main_cycle_when_a_type_repeats()
	{
		Assert.True(League().IsRoleCycle(" membership year "));
		Assert.False(League().IsRoleCycle("Session"));
		Assert.True(League(repeats: false).IsRoleCycle("Session"));
	}
}
