using Bunit;
using CentralPortal.Tests.Support;
using Microsoft.Extensions.DependencyInjection;
using WebApp.Components.OrganizationPages.Admin;
using WebApp.Services;

namespace CentralPortal.Tests.Components;

// Menu & pages → Calendar → Calendars: a group's own calendars (add, share) and
// the ones its parent group shares (show or not).
public class CalendarsPanelTests : Bunit.TestContext
{
	private readonly TestDb _db = new();
	private readonly CalendarService _calendars;
	private readonly Guid _council, _school;

	public CalendarsPanelTests()
	{
		JSInterop.Mode = JSRuntimeMode.Loose; // the dialog focuses itself
		_calendars = new CalendarService(_db.Factory);
		Services.AddSingleton(_calendars);

		var type = _db.AddOrganizationType("PTA", "Unit");
		_council = _db.AddSite("City Council of PTAs").Id;
		_school = _db.AddSite("Bayside Middle PTA").Id;
		var councilOrg = _db.AddOrganization("City Council of PTAs", type);
		var schoolOrg = _db.AddOrganization("Bayside Middle PTA", type);
		using var db = _db.CreateContext();
		db.Organizations.Find(councilOrg.Id)!.SiteId = _council;
		var school = db.Organizations.Find(schoolOrg.Id)!;
		school.SiteId = _school;
		school.ParentOrganizationId = councilOrg.Id;
		db.SaveChanges();
	}

	protected override void Dispose(bool disposing)
	{
		base.Dispose(disposing);
		if (disposing)
			_db.Dispose();
	}

	[Fact]
	public void A_council_adds_a_school_calendar_and_shares_it_with_its_schools()
	{
		var cut = RenderComponent<CalendarsPanel>(p => p.Add(x => x.SiteId, _council).Add(x => x.ChildrenName, "Schools"));
		cut.WaitForState(() => cut.Markup.Contains("PTA Calendar"));

		cut.Find("#calendar-add").Click();
		cut.Find("#calendar-name").Change("School Calendar");
		cut.Find("#calendar-titles").Change(true);
		cut.Find("#calendar-shared").Change(true);
		Assert.Contains("Share with our schools", cut.Markup);
		cut.Find(".modal-footer .btn-primary").Click();

		cut.WaitForAssertion(() => Assert.Contains("Added School Calendar", cut.Markup));
		Assert.Contains("Shared with our schools", cut.Markup);
		Assert.Contains("Titles only", cut.Markup);
		Assert.Contains("No group above ours shares a calendar yet", cut.Markup);
	}

	[Fact]
	public async Task A_school_can_turn_off_a_calendar_its_council_shares()
	{
		var shared = (await _calendars.SaveAsync(_council, new CalendarEdit(null, "School Calendar", true, true))).Calendar!;

		var cut = RenderComponent<CalendarsPanel>(p => p.Add(x => x.SiteId, _school));
		cut.WaitForState(() => cut.Markup.Contains("School Calendar"));
		Assert.Contains("from City Council of PTAs", cut.Markup);
		Assert.Contains("Shown on our calendar", cut.Markup);

		cut.Find($"#show-{shared.Id}").Change(false);

		cut.WaitForAssertion(() => Assert.Contains("Not shown", cut.Markup));
		Assert.Single(await _calendars.ShownOnAsync(_school));
	}
}
