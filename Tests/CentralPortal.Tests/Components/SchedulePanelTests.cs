using Bunit;
using CentralPortal.Tests.Support;
using Microsoft.Extensions.DependencyInjection;
using WebApp.Components.OrganizationPages.Admin;
using WebApp.Services;

namespace CentralPortal.Tests.Components;

// Menu & pages → Calendar → Schedule: the kept days as months, adding and fixing one day.
public class SchedulePanelTests : Bunit.TestContext
{
	private readonly TestDb _db = new();
	private readonly ScheduleService _days;
	private readonly Guid _siteId;
	private readonly Guid _calendarId;

	public SchedulePanelTests()
	{
		JSInterop.Mode = JSRuntimeMode.Loose; // the dialog focuses itself
		_days = new ScheduleService(_db.Factory);
		Services.AddSingleton(_days);
		_siteId = _db.AddSite().Id;
		_calendarId = new CalendarService(_db.Factory).ListOwnAsync(_siteId).GetAwaiter().GetResult()[0].Id;
	}

	protected override void Dispose(bool disposing)
	{
		base.Dispose(disposing);
		if (disposing)
			_db.Dispose();
	}

	[Fact]
	public void With_no_days_it_says_how_to_start()
	{
		var cut = RenderComponent<SchedulePanel>(p => p.Add(x => x.SiteId, _siteId).Add(x => x.CalendarId, _calendarId));

		Assert.Contains("Nothing on the schedule yet", cut.Markup);
		Assert.Empty(cut.FindAll(".sd-month"));
		cut.FindAll("button.btn-primary").Single(b => b.TextContent.Contains("Read in")).Click();
		Assert.Contains("The school's A/B calendar", cut.Find("[role=dialog]").TextContent);
	}

	[Fact]
	public async Task A_day_clicked_on_the_calendar_can_become_a_snow_day()
	{
		var thu = new DateOnly(2027, 2, 4);
		await _days.ReplaceAsync(_siteId, _calendarId, [new(thu, "A", false, null), new(thu.AddDays(1), "B", false, null)]);
		var cut = RenderComponent<SchedulePanel>(p => p.Add(x => x.SiteId, _siteId).Add(x => x.CalendarId, _calendarId));

		Assert.Single(cut.FindAll(".sd-month"));
		cut.Find("button[title^='Thursday, February 4']").Click();
		cut.Find("#sd-closed").Change(true);
		cut.Find("#sd-note").Change("Snow day");
		cut.Find("#sd-recount").Change(true);
		cut.Find(".modal-footer .btn-primary").Click();

		cut.WaitForAssertion(() => Assert.Contains("moved the letters after it along", cut.Markup));
		var saved = await _days.ListAsync(_calendarId);
		Assert.True(saved[0].Closed);
		Assert.Equal("Snow day", saved[0].Note);
		Assert.Equal("A", saved[1].Label);
	}
}
