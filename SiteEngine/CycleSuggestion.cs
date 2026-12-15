using System.Text.RegularExpressions;
using SiteEngine.Entities;

namespace SiteEngine;

// Suggests the next Operational Cycle of a kind ("School Year", "Session")
// from the ones before it, for the Add cycle form. In order:
//   1. The type's yearly main cycle: from its pattern (CycleSchedule).
//   2. A rotation it has seen before: if Fall followed Spring last time, Fall
//      again, on the same dates a year on (keeps summer breaks and seasons
//      that cross the new year, and their own lengths).
//   3. Otherwise the usual length and the usual gap since the last one, on
//      the weekday they usually start.
// Labels: a rotation's name with its years moved on, "Session 4" → "Session 5",
// or for year-long cycles every year moved on ("FY2026" → "FY2027").
public static partial class CycleSuggestion
{
	public sealed record Past(string Kind, string Label, DateTime Start, DateTime End);
	public sealed record Suggestion(string Kind, string Label, DateTime Start, DateTime End);

	public static Suggestion? Next(OrganizationType type, IReadOnlyList<Past> cycles, string? kind, DateTime today)
	{
		kind = string.IsNullOrWhiteSpace(kind) ? cycles.MaxBy(c => c.Start)?.Kind : kind.Trim();
		if (type.CycleRepeatsYearly && (kind is null || type.IsRoleCycle(kind)))
			return Yearly(type, cycles, today);
		if (kind is null)
			return null;

		var history = cycles.Where(c => string.Equals(c.Kind.Trim(), kind, StringComparison.OrdinalIgnoreCase))
			.OrderBy(c => c.Start).ToList();
		if (history.Count == 0)
			return null;
		return Rotation(kind, history) ?? Spacing(kind, history);
	}

	private static Suggestion Yearly(OrganizationType type, IReadOnlyList<Past> cycles, DateTime today)
	{
		var main = cycles.Where(c => type.IsRoleCycle(c.Kind)).MaxBy(c => c.Start);
		var from = main is null ? today : main.End.AddDays(1);
		var next = CycleSchedule.Containing(type, new DateTimeOffset(DateTime.SpecifyKind(from.Date, DateTimeKind.Unspecified), TimeSpan.Zero));
		return new Suggestion(type.MainCycleName, next.Label, next.Start.Date, next.End.Date);
	}

	// The cycle that followed the latest one's name the last time that name
	// came round, a whole number of years later.
	private static Suggestion? Rotation(string kind, List<Past> history)
	{
		var latest = history[^1];
		var name = NameOf(latest.Label);
		if (name.Length == 0)
			return null;
		for (var i = history.Count - 2; i >= 0; i--)
		{
			if (!string.Equals(NameOf(history[i].Label), name, StringComparison.OrdinalIgnoreCase))
				continue;
			// Only a yearly round: same-named sessions weeks apart aren't a rotation.
			if ((latest.Start - history[i].Start).Days is < 330 or > 400)
				return null;
			var then = history[i + 1];
			var years = 0;
			while (then.Start.AddYears(years) <= latest.End)
				years++;
			if (years == 0)
				return null;
			return new Suggestion(kind, MoveYears(then.Label, years), then.Start.AddYears(years), then.End.AddYears(years));
		}
		return null;
	}

	private static Suggestion Spacing(string kind, List<Past> history)
	{
		var latest = history[^1];
		var recent = history.TakeLast(4).ToList();
		var length = Median(recent.Select(c => (c.End - c.Start).Days));
		var gaps = recent.Zip(recent.Skip(1), (a, b) => (b.Start - a.End).Days - 1).ToList();
		var gap = gaps.Count == 0 ? 0 : Math.Max(0, Median(gaps));

		var start = latest.End.AddDays(1 + gap);
		if (recent.Count > 1 && recent.All(c => c.Start.DayOfWeek == latest.Start.DayOfWeek))
			while (start.DayOfWeek != latest.Start.DayOfWeek)
				start = start.AddDays(1);
		var end = start.AddDays(length);

		return new Suggestion(kind, LabelAfter(history, start, length), start, end);
	}

	private static string LabelAfter(List<Past> history, DateTime start, int length)
	{
		var latest = history[^1];
		// "Session 4" after "Session 3": count on.
		var number = TrailingNumber().Match(latest.Label);
		if (number.Success && !IsYear(number.Value))
		{
			var before = history.Count > 1 ? TrailingNumber().Match(history[^2].Label) : Match.Empty;
			if (history.Count == 1 || (before.Success && int.Parse(before.Value) == int.Parse(number.Value) - 1))
				return latest.Label[..number.Index] + (int.Parse(number.Value) + 1);
		}
		if (length is >= 360 and <= 370)
			return MoveYears(latest.Label, 1);
		return "";
	}

	// A label without its years: "Fall 2026" → "Fall", "2026-2027" → "".
	private static string NameOf(string label) => Years().Replace(label, "").Trim(' ', '-', '/');

	private static string MoveYears(string label, int years) =>
		Years().Replace(label, m => (int.Parse(m.Value) + years).ToString());

	private static bool IsYear(string s) => s.Length == 4 && s[0] is '1' or '2';

	private static int Median(IEnumerable<int> values)
	{
		var sorted = values.Order().ToList();
		return sorted.Count == 0 ? 0 : sorted[(sorted.Count - 1) / 2];
	}

	[GeneratedRegex(@"(?<!\d)(19|20)\d\d(?!\d)")]
	private static partial Regex Years();

	[GeneratedRegex(@"\d+$")]
	private static partial Regex TrailingNumber();
}
