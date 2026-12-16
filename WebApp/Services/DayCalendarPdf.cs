using System.Globalization;
using System.Text.RegularExpressions;
using UglyToad.PdfPig;
using UglyToad.PdfPig.Content;
using UglyToad.PdfPig.DocumentLayoutAnalysis.TextExtractor;

namespace WebApp.Services;

// One weekday read from a calendar file, before anyone has checked it.
public sealed record ImportedDay(DateOnly Date, string? Label, bool Closed, string? Note);

// What a file gave: its days, the first and last day of school when it
// says so, and anything it couldn't read (shown on the review screen).
public sealed record DayCalendarRead(
	IReadOnlyList<ImportedDay> Days,
	IReadOnlyList<string> Problems,
	DateOnly? FirstDay = null,
	DateOnly? LastDay = null);

// Reads the two calendars a school hands out as PDFs (Menu & pages →
// Calendar → Schedule), with PdfPig (Apache 2.0):
//
// - The school's A/B calendar: one month a page, a Sun-Sat grid where each
//   day's number sits at the top left of its box, then the day's labels
//   ("Staff Day", "Labor Day", "End Q1") and its letter in bold ("A" red,
//   "B" blue). The text alone comes out in reading order, so each word is
//   placed in its box by position: the day numbers give the columns and rows.
//   A weekday with no letter is a day off.
// - The district's calendar: one page for the year whose grid is only colors,
//   so only its legend is read: "Labor Day: Sept. 4 and 7", "Winter Break:
//   Dec. 21-31; Jan. 1", and lists under a heading that says "closed".
//
// Formats change from year to year and school to school, so nothing read here
// is saved without the review screen (ScheduleService.Combine).
public static partial class DayCalendarPdf
{
	// A word on a page and where it sits (PDF points, y up from the bottom).
	public sealed record PdfWord(string Text, double Left, double Bottom, double Size, bool Bold);

	public static DayCalendarRead ReadLetterCalendar(Stream pdf)
	{
		using var doc = PdfDocument.Open(pdf);
		return ReadLetterPages(doc.GetPages().Select(page => (IReadOnlyList<PdfWord>)page.GetWords().Select(ToWord).ToList()));
	}

	public static DayCalendarRead ReadDistrictCalendar(Stream pdf)
	{
		using var doc = PdfDocument.Open(pdf);
		var lines = doc.GetPages()
			.SelectMany(page => ContentOrderTextExtractor.GetText(page).Split('\n'))
			.ToList();
		return ReadDistrictLegend(lines);
	}

	private static PdfWord ToWord(Word w)
	{
		var first = w.Letters.Count > 0 ? w.Letters[0] : null;
		var font = first?.FontName ?? "";
		return new PdfWord(w.Text, w.BoundingBox.Left, w.BoundingBox.Bottom, first?.PointSize ?? 0,
			font.Contains("Bold", StringComparison.OrdinalIgnoreCase) || font.Contains("Black", StringComparison.OrdinalIgnoreCase));
	}

	// ---------------- The A/B calendar: one month a page ----------------

	public static DayCalendarRead ReadLetterPages(IEnumerable<IReadOnlyList<PdfWord>> pages)
	{
		var days = new List<ImportedDay>();
		var problems = new List<string>();
		var pageNumber = 0;
		foreach (var words in pages)
		{
			pageNumber++;
			days.AddRange(ReadMonthPage(words, pageNumber, problems));
		}

		var duplicates = days.GroupBy(d => d.Date).Where(g => g.Count() > 1).Select(g => g.Key).ToList();
		foreach (var date in duplicates)
			problems.Add($"{date:MMMM d, yyyy} is in the file twice; the first is used.");

		return new DayCalendarRead(days.DistinctBy(d => d.Date).OrderBy(d => d.Date).ToList(), problems);
	}

	private static IEnumerable<ImportedDay> ReadMonthPage(IReadOnlyList<PdfWord> words, int pageNumber, List<string> problems)
	{
		if (FindMonth(words) is not var (year, month))
		{
			if (words.Count > 0)
				problems.Add($"Page {pageNumber}: no month and year found, so it was skipped.");
			yield break;
		}

		var daysInMonth = DateTime.DaysInMonth(year, month);
		var numbers = FindDayNumbers(words, daysInMonth);
		if (numbers.Count < daysInMonth)
		{
			problems.Add(numbers.Count == 0
				? $"{MonthName(month)} {year}: no day numbers found, so it was skipped."
				: $"{MonthName(month)} {year}: only days 1 to {numbers.Count} were found.");
			if (numbers.Count == 0)
				yield break;
		}

		// Each column's left edge: the leftmost day number in it.
		var column = (int day) => (int)new DateOnly(year, month, day).DayOfWeek;
		var columnLeft = new double?[7];
		for (var d = 1; d <= numbers.Count; d++)
		{
			var c = column(d);
			columnLeft[c] = Math.Min(columnLeft[c] ?? double.MaxValue, numbers[d - 1].Left);
		}
		var rows = numbers.Select(n => Math.Round(n.Bottom)).Distinct().OrderByDescending(y => y).ToList();
		var used = new HashSet<PdfWord>(numbers);

		for (var d = 1; d <= numbers.Count; d++)
		{
			var date = new DateOnly(year, month, d);
			if (date.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday)
				continue;

			var number = numbers[d - 1];
			var c = column(d);
			var left = (columnLeft[c] ?? number.Left) - 4;
			var right = Enumerable.Range(c + 1, 6 - c).Select(i => columnLeft[i]).FirstOrDefault(x => x is not null) is { } next
				? next - 4
				: double.MaxValue;
			var top = number.Bottom + 1;
			var rowIndex = rows.IndexOf(Math.Round(number.Bottom));
			var bottom = rowIndex + 1 < rows.Count ? rows[rowIndex + 1] + 1 : double.MinValue;

			var inBox = words
				.Where(w => !used.Contains(w) && w.Left >= left && w.Left < right && w.Bottom < top && w.Bottom > bottom)
				.OrderByDescending(w => Math.Round(w.Bottom))
				.ThenBy(w => w.Left)
				.ToList();

			var letters = inBox.Where(IsLetter).ToList();
			var note = string.Join(' ', inBox.Except(letters).Select(w => w.Text.TrimStart('*')));
			if (letters.Count > 1)
				problems.Add($"{date:MMMM d}: more than one letter ({string.Join(", ", letters.Select(l => l.Text))}); the first is used.");

			var letter = letters.FirstOrDefault()?.Text.ToUpperInvariant();
			yield return new ImportedDay(date, letter, letter is null, note.Length == 0 ? null : note);
		}
	}

	// A day's letter: one or two bold letters or digits ("A", "B", "6").
	private static bool IsLetter(PdfWord w) =>
		w.Bold && w.Text.Length is 1 or 2 && w.Text.All(char.IsLetterOrDigit);

	// The page's title: a month name with a four-digit year after it on the
	// same line; the largest one if there are several.
	private static (int Year, int Month)? FindMonth(IReadOnlyList<PdfWord> words)
	{
		(int, int)? best = null;
		double bestSize = 0;
		foreach (var w in words)
		{
			if (MonthNumber(w.Text) is not { } month)
				continue;
			var year = words.FirstOrDefault(y => y != w && Math.Abs(y.Bottom - w.Bottom) < 3 && y.Left > w.Left
				&& y.Text.Length == 4 && int.TryParse(y.Text, out var n) && n is > 1990 and < 2200);
			if (year is not null && w.Size > bestSize)
			{
				best = (int.Parse(year.Text, CultureInfo.InvariantCulture), month);
				bestSize = w.Size;
			}
		}
		return best;
	}

	// The day numbers 1, 2, 3 ... in reading order: plain (not bold) whole
	// numbers, taken in sequence so a stray number in a label can't break in.
	private static List<PdfWord> FindDayNumbers(IReadOnlyList<PdfWord> words, int daysInMonth)
	{
		var found = new List<PdfWord>();
		foreach (var w in words.Where(w => !w.Bold && w.Text.Length <= 2 && w.Text.All(char.IsAsciiDigit))
				 .OrderByDescending(w => Math.Round(w.Bottom)).ThenBy(w => w.Left))
		{
			if (found.Count < daysInMonth && int.Parse(w.Text, CultureInfo.InvariantCulture) == found.Count + 1)
				found.Add(w);
		}
		return found;
	}

	// ---------------- The district calendar: its legend ----------------

	public static DayCalendarRead ReadDistrictLegend(IEnumerable<string> rawLines)
	{
		var lines = rawLines.Select(l => l.Trim()).Where(l => l.Length > 0).ToList();
		var problems = new List<string>();

		var firstYear = lines.Select(l => YearSpan().Match(l)).FirstOrDefault(m => m.Success) is { } span
			? int.Parse(span.Groups[1].Value, CultureInfo.InvariantCulture)
			: (int?)null;

		DateOnly? firstDay = null, lastDay = null;
		foreach (var line in lines)
		{
			var m = FullDate().Match(line);
			if (!m.Success || MonthNumber(m.Groups["m"].Value) is not { } month)
				continue;
			var date = new DateOnly(int.Parse(m.Groups["y"].Value, CultureInfo.InvariantCulture), month, int.Parse(m.Groups["d"].Value, CultureInfo.InvariantCulture));
			if (line.Contains("first day", StringComparison.OrdinalIgnoreCase))
				firstDay = date;
			else if (line.Contains("last day", StringComparison.OrdinalIgnoreCase))
				lastDay = date;
		}
		firstYear ??= firstDay?.Year;
		if (firstYear is null)
			return new DayCalendarRead([], ["No school year found (a line like \"2026–2027\" or \"First day of school: Aug. 24, 2026\")."]);

		// Fall months are the first year, spring months the second.
		DateOnly DateOf(int month, int day) => new(month >= 7 ? firstYear.Value : firstYear.Value + 1, month, day);

		var days = new Dictionary<DateOnly, ImportedDay>();
		var closedGroup = false;
		string? groupName = null;
		foreach (var line in lines)
		{
			var colon = line.IndexOf(':');
			var label = colon > 0 ? line[..colon].Trim() : null;
			var rest = colon > 0 ? line[(colon + 1)..] : line;

			if (label is not null && (label.Contains("first day", StringComparison.OrdinalIgnoreCase) || label.Contains("last day", StringComparison.OrdinalIgnoreCase)))
				continue;

			var dates = ReadDateList(rest, DateOf);
			if (dates is null)
			{
				if (label is null)
				{
					// A heading: "Holidays (school closed)", "Staff Days (school
					// closed for students)", "Quarters".
					closedGroup = line.Contains("closed", StringComparison.OrdinalIgnoreCase);
					groupName = Singular(Parenthetical().Replace(line, "").Trim());
				}
				continue;
			}
			if (!closedGroup)
				continue;

			var note = label is not null ? Parenthetical().Replace(label, "").Trim() : groupName;
			foreach (var date in dates.Where(d => d.DayOfWeek is not (DayOfWeek.Saturday or DayOfWeek.Sunday)))
			{
				if (!days.TryAdd(date, new ImportedDay(date, null, true, note)))
					problems.Add($"{date:MMMM d} is listed twice (\"{days[date].Note}\" and \"{note}\").");
			}
		}

		if (days.Count == 0)
			problems.Add("No days off were found in the file's legend.");

		return new DayCalendarRead(days.Values.OrderBy(d => d.Date).ToList(), problems, firstDay, lastDay);
	}

	// "Sept. 4 and 7", "Dec. 21–31; Jan. 1", "March 29–April 2", "June 18
	// (observed)". Null when the text isn't a list of dates.
	private static List<DateOnly>? ReadDateList(string text, Func<int, int, DateOnly> dateOf)
	{
		var items = Parenthetical().Replace(text, "")
			.Split([';', ','], StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
			.SelectMany(part => AndSplit().Split(part))
			.Select(p => p.Trim())
			.Where(p => p.Length > 0)
			.ToList();
		if (items.Count == 0)
			return null;

		var dates = new List<DateOnly>();
		int? month = null;
		foreach (var item in items)
		{
			var m = DateItem().Match(item);
			if (!m.Success)
				return null;
			if (m.Groups["m1"].Success)
				month = MonthNumber(m.Groups["m1"].Value) ?? (int?)null;
			if (month is null || !m.Groups["m1"].Success && dates.Count == 0)
				return null;

			var start = Valid(month.Value, m.Groups["d1"].Value, dateOf);
			if (start is null)
				return null;
			if (!m.Groups["d2"].Success)
			{
				dates.Add(start.Value);
				continue;
			}
			if (m.Groups["m2"].Success)
				month = MonthNumber(m.Groups["m2"].Value) ?? month;
			var end = Valid(month.Value, m.Groups["d2"].Value, dateOf);
			if (end is null || end < start)
				return null;
			for (var d = start.Value; d <= end; d = d.AddDays(1))
				dates.Add(d);
		}
		return dates;
	}

	private static DateOnly? Valid(int month, string day, Func<int, int, DateOnly> dateOf)
	{
		var d = int.Parse(day, CultureInfo.InvariantCulture);
		if (d < 1 || d > 31)
			return null;
		try { return dateOf(month, d); }
		catch (ArgumentOutOfRangeException) { return null; }
	}

	private static string Singular(string heading) =>
		heading.EndsWith(" Days", StringComparison.OrdinalIgnoreCase) ? heading[..^1] : heading;

	// ---------------- Months ----------------

	private static readonly string[] Months =
		["jan", "feb", "mar", "apr", "may", "jun", "jul", "aug", "sep", "oct", "nov", "dec"];

	// "August", "AUGUST", "Aug.", "Sept." → 8 or 9; anything else null.
	public static int? MonthNumber(string word)
	{
		var w = word.Trim().TrimEnd('.').ToLowerInvariant();
		if (w.Length < 3)
			return null;
		var index = Array.IndexOf(Months, w[..3]);
		if (index < 0)
			return null;
		var full = CultureInfo.InvariantCulture.DateTimeFormat.GetMonthName(index + 1).ToLowerInvariant();
		return full.StartsWith(w, StringComparison.Ordinal) || w == "sept" ? index + 1 : null;
	}

	private static string MonthName(int month) => CultureInfo.InvariantCulture.DateTimeFormat.GetMonthName(month);

	[GeneratedRegex(@"\b(20\d\d)\s*[–—-]\s*(20\d\d)\b")]
	private static partial Regex YearSpan();

	[GeneratedRegex(@"(?<m>[A-Za-z]{3,9})\.?\s+(?<d>\d{1,2}),\s*(?<y>20\d\d)")]
	private static partial Regex FullDate();

	[GeneratedRegex(@"\([^)]*\)")]
	private static partial Regex Parenthetical();

	[GeneratedRegex(@"\s+and\s+", RegexOptions.IgnoreCase)]
	private static partial Regex AndSplit();

	[GeneratedRegex(@"^(?:(?<m1>[A-Za-z]{3,9})\.?\s+)?(?<d1>\d{1,2})(?:\s*[–—-]\s*(?:(?<m2>[A-Za-z]{3,9})\.?\s+)?(?<d2>\d{1,2}))?$")]
	private static partial Regex DateItem();
}
