using CentralPortal.Tests.Support;
using SiteEngine.Entities;
using SiteEngine.Enums;
using WebApp.Services;

namespace CentralPortal.Tests.Services;

public class FastInfoServiceTests : IDisposable
{
	private readonly TestDb _db = new();
	private readonly FastInfoService _service;
	private readonly OrganizationService _orgs;

	public FastInfoServiceTests()
	{
		_service = new FastInfoService(_db.Factory);
		_orgs = new OrganizationService(_db.Factory);
	}

	public void Dispose() => _db.Dispose();

	private static readonly DateTimeOffset Now = new(2026, 12, 5, 12, 0, 0, TimeSpan.Zero);

	private void Update<T>(object id, Action<T> change) where T : class
	{
		using var db = _db.CreateContext();
		change(db.Find<T>(id)!);
		db.SaveChanges();
	}

	private async Task<OrganizationSummary> Summary(Guid id) => (await _orgs.GetOrganizationAsync(id))!;

	// ---- Settings -----------------------------------------------------------

	[Fact]
	public async Task A_type_never_set_up_uses_the_defaults()
	{
		var pta = _db.AddOrganizationType("PTA");

		var settings = await _service.GetSettingsAsync(pta.TypeId);

		Assert.Equal(FastInfoFields.All.Select(d => d.Key), settings.Select(s => s.Key));
		Assert.All(settings, s => Assert.Null(s.Label));
	}

	[Fact]
	public async Task Saved_order_labels_and_visibility_come_back()
	{
		var scouts = _db.AddOrganizationType("Scouts", "Troop");
		var settings = await _service.GetSettingsAsync(scouts.TypeId);
		var reordered = settings.OrderByDescending(s => s.Key == FastInfoFields.Meetings).ToList();
		reordered[0] = reordered[0] with { Label = "Troop meetings", ShowOnCard = true };

		var result = await _service.SaveSettingsAsync(scouts.TypeId, reordered);
		var saved = await _service.GetSettingsAsync(scouts.TypeId);

		Assert.True(result.Success);
		Assert.Equal(FastInfoFields.Meetings, saved[0].Key);
		Assert.Equal("Troop meetings", saved[0].EffectiveLabel);
		Assert.True(saved[0].ShowOnCard);
	}

	[Fact]
	public async Task Link_fields_never_go_on_cards_and_default_labels_are_not_stored()
	{
		var pta = _db.AddOrganizationType("PTA");
		var settings = (await _service.GetSettingsAsync(pta.TypeId))
			.Select(s => s.Key == FastInfoFields.Website ? s with { ShowOnCard = true, Label = "Website" } : s)
			.ToList();

		await _service.SaveSettingsAsync(pta.TypeId, settings);
		var website = (await _service.GetSettingsAsync(pta.TypeId)).Single(s => s.Key == FastInfoFields.Website);

		Assert.False(website.ShowOnCard);
		Assert.Null(website.Label);
	}

	[Fact]
	public async Task Unknown_fields_are_rejected()
	{
		var pta = _db.AddOrganizationType("PTA");

		var result = await _service.SaveSettingsAsync(pta.TypeId, [new("Nope", "Nope", "", true, null, true, true)]);

		Assert.False(result.Success);
	}

	// ---- General information -------------------------------------------------

	[Theory]
	[InlineData("not-an-email", null)]
	[InlineData(null, "javascript:alert(1)")]
	[InlineData(null, "www.givebacks.com/bayside")]
	public void Bad_email_or_join_link_is_rejected(string? email, string? join) =>
		Assert.NotNull(FastInfoService.Validate(new GeneralInfo(null, null, email, null, join)));

	[Fact]
	public async Task General_information_saves_trimmed_and_blanks_become_empty()
	{
		var pta = _db.AddOrganizationType("PTA");
		var org = _db.AddOrganization("Bayside Middle PTA", pta);

		await _service.SaveGeneralInfoAsync(org.Id, new GeneralInfo(" 4722 Jericho Rd ", "  ", "pta@example.org", null, "https://givebacks.com/bayside"));
		var info = await _service.GetGeneralInfoAsync(org.Id);

		Assert.Equal("4722 Jericho Rd", info!.Address);
		Assert.Null(info.Phone);
		Assert.Equal("pta@example.org", info.ContactEmail);
	}

	// ---- Public page -----------------------------------------------------------

	[Fact]
	public async Task Profile_shows_only_filled_in_fields()
	{
		var pta = _db.AddOrganizationType("PTA");
		var org = _db.AddOrganization("Bayside Middle PTA", pta);
		await _service.SaveGeneralInfoAsync(org.Id, new GeneralInfo("4722 Jericho Rd", null, null, null, "https://givebacks.com/bayside"));

		var view = await _service.GetProfileAsync(await Summary(org.Id), hostedUrl: null, parentHref: null, Now);

		var keys = view.Items.Select(i => i.Key).ToList();
		Assert.Contains(FastInfoFields.Address, keys);
		Assert.Contains(FastInfoFields.Join, keys);
		Assert.DoesNotContain(FastInfoFields.Phone, keys);
		Assert.DoesNotContain(FastInfoFields.Email, keys);
		Assert.DoesNotContain(FastInfoFields.Website, keys);
		Assert.StartsWith("https://www.google.com/maps/", view.Items.Single(i => i.Key == FastInfoFields.Address).Url);
		Assert.True(view.Items.Single(i => i.Key == FastInfoFields.Join).IsButton);
	}

	[Fact]
	public async Task A_givebacks_page_can_be_the_website()
	{
		var pta = _db.AddOrganizationType("PTA");
		var org = _db.AddOrganization("Bayside Middle PTA", pta);
		Update<Organization>(org.Id, o => o.ExternalUrl = "https://givebacks.com/bayside");

		var view = await _service.GetProfileAsync(await Summary(org.Id), hostedUrl: null, parentHref: null, Now);

		var website = view.Items.Single(i => i.Key == FastInfoFields.Website);
		Assert.Equal("Website", website.Label);
		Assert.Equal("givebacks.com/bayside", website.Value);
		Assert.True(website.IsButton);
	}

	[Fact]
	public async Task Each_type_uses_its_own_words()
	{
		var scouts = _db.AddOrganizationType("Scouts", "Troop");
		var org = _db.AddOrganization("Troop 123", scouts);
		using (var db = _db.CreateContext())
		{
			db.OperationalCycles.Add(new OperationalCycle
			{
				OrganizationTypeId = scouts.TypeId, CycleTypeName = "Season", DisplayLabel = "2026-27",
				StartDate = Now.AddMonths(-3), EndDate = Now.AddMonths(6),
			});
			db.SaveChanges();
		}
		var settings = (await _service.GetSettingsAsync(scouts.TypeId))
			.Select(s => s.Key switch
			{
				FastInfoFields.Level => s with { Label = "Unit" },
				FastInfoFields.CurrentCycle => s with { ShowOnProfile = true },
				_ => s,
			}).ToList();
		await _service.SaveSettingsAsync(scouts.TypeId, settings);

		var view = await _service.GetProfileAsync(await Summary(org.Id), null, null, Now);

		var level = view.Items.Single(i => i.Key == FastInfoFields.Level);
		Assert.Equal(("Unit", "Troop"), (level.Label, level.Value));
		var cycle = view.Items.Single(i => i.Key == FastInfoFields.CurrentCycle);
		Assert.Equal(("Season", "2026-27"), (cycle.Label, cycle.Value));
	}

	[Fact]
	public async Task Hidden_fields_stay_hidden_even_when_filled_in()
	{
		var pta = _db.AddOrganizationType("PTA");
		var org = _db.AddOrganization("Bayside Middle PTA", pta);
		await _service.SaveGeneralInfoAsync(org.Id, new GeneralInfo(null, "757-555-0123", null, null, null));
		var settings = (await _service.GetSettingsAsync(pta.TypeId))
			.Select(s => s.Key == FastInfoFields.Phone ? s with { ShowOnProfile = false } : s).ToList();
		await _service.SaveSettingsAsync(pta.TypeId, settings);

		var view = await _service.GetProfileAsync(await Summary(org.Id), null, null, Now);

		Assert.DoesNotContain(view.Items, i => i.Key == FastInfoFields.Phone);
	}

	// ---- Directory cards ---------------------------------------------------------

	[Fact]
	public async Task Cards_show_the_fields_chosen_for_cards()
	{
		var pta = _db.AddOrganizationType("PTA");
		var council = _db.AddOrganization("Virginia Beach Council", pta);
		var org = _db.AddOrganization("Bayside Middle PTA", pta);
		Update<Organization>(org.Id, o => o.ParentOrganizationId = council.Id);
		await _service.SaveGeneralInfoAsync(org.Id, new GeneralInfo(null, null, null, "2nd Tuesday, 6:30 pm", null));
		var settings = (await _service.GetSettingsAsync(pta.TypeId))
			.Select(s => s.Key == FastInfoFields.Meetings ? s with { ShowOnCard = true } : s).ToList();
		await _service.SaveSettingsAsync(pta.TypeId, settings);

		var cards = await _service.GetCardItemsAsync([await Summary(org.Id)], Now);

		var texts = cards[org.Id].Select(i => i.CardText).ToList();
		Assert.Contains("Meetings: 2nd Tuesday, 6:30 pm", texts);
		Assert.Contains("Part of Virginia Beach Council", texts);
		Assert.Contains("Unit", texts);
	}

	// ---- Links (any platform) ------------------------------------------------------

	[Fact]
	public async Task Links_save_in_order_and_show_in_fast_info()
	{
		var scouts = _db.AddOrganizationType("Scouts", "Troop");
		var org = _db.AddOrganization("Troop 123", scouts);

		var result = await _service.SaveLinksAsync(org.Id,
		[
			new("Scoutbook", "https://scoutbook.scouting.org/troop123", LinkKind.Other),
			new("Facebook", "https://facebook.com/troop123", LinkKind.Social),
		]);
		var view = await _service.GetProfileAsync(await Summary(org.Id), null, null, Now);

		Assert.True(result.Success);
		Assert.Equal(["Scoutbook", "Facebook"], view.Links.Select(l => l.Label));
		Assert.Equal("Follow and get involved", view.LinksLabel);
	}

	[Theory]
	[InlineData("", "https://example.org")]
	[InlineData("Facebook", "facebook.com/troop")]
	[InlineData("Facebook", "javascript:alert(1)")]
	public void Links_need_a_name_and_a_full_web_address(string label, string url) =>
		Assert.NotNull(FastInfoService.ValidateLinks([new(label, url, LinkKind.Other)]));

	[Fact]
	public async Task Saving_links_replaces_the_list()
	{
		var pta = _db.AddOrganizationType("PTA");
		var org = _db.AddOrganization("Bayside Middle PTA", pta);
		await _service.SaveLinksAsync(org.Id, [new("Old", "https://old.example.org", LinkKind.Other)]);

		await _service.SaveLinksAsync(org.Id, [new("New", "https://new.example.org", LinkKind.Other)]);

		Assert.Equal(["New"], (await _service.GetLinksAsync(org.Id)).Select(l => l.Label));
	}

	[Fact]
	public async Task A_hosted_site_footer_uses_its_organizations_links()
	{
		var pta = _db.AddOrganizationType("PTA");
		var site = _db.AddSite("Bayside Middle");
		var org = _db.AddOrganization("Bayside Middle PTA", pta);
		Update<Organization>(org.Id, o => o.SiteId = site.Id);
		await _service.SaveLinksAsync(org.Id, [new("Volunteer sign-ups", "https://signup.example.org/bayside", LinkKind.Volunteer)]);

		var links = await _service.GetLinksForSiteAsync(site.Id);

		Assert.Equal("Volunteer sign-ups", Assert.Single(links).Label);
		Assert.Equal(org.Id, await _service.GetOrganizationIdForSiteAsync(site.Id));
	}
}
