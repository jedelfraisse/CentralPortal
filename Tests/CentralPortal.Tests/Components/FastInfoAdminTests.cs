using Bunit;
using CentralPortal.Tests.Support;
using Microsoft.Extensions.DependencyInjection;
using SiteEngine.Entities;
using WebApp.Components.PortalPages.GlobalAdmin;
using WebApp.Services;

namespace CentralPortal.Tests.Components;

// The two Global Admin screens behind Fast info.
public class FastInfoAdminTests : Bunit.TestContext, IDisposable
{
	private readonly TestDb _db = new();

	public FastInfoAdminTests()
	{
		Services.AddSingleton(_db.Factory);
		Services.AddSingleton<FastInfoService>();
	}

	void IDisposable.Dispose()
	{
		Dispose();
		_db.Dispose();
	}

	[Fact]
	public async Task Type_settings_rename_reorder_and_save()
	{
		var scouts = _db.AddOrganizationType("Scouts", "Troop");
		var cut = RenderComponent<FastInfoSettingsPanel>(p => p.Add(x => x.OrganizationTypeId, scouts.TypeId));

		cut.Find("button[aria-label='Move Website down']").Click();
		cut.Find("input[aria-label='Name shown for Level']").Change("Unit");
		cut.FindAll("button").Single(b => b.TextContent == "Save").Click();

		cut.WaitForAssertion(() => Assert.Contains("Saved.", cut.Markup));
		var saved = await new FastInfoService(_db.Factory).GetSettingsAsync(scouts.TypeId);
		Assert.Equal(FastInfoFields.Address, saved[0].Key);
		Assert.Equal(FastInfoFields.Website, saved[1].Key);
		Assert.Equal("Unit", saved.Single(s => s.Key == FastInfoFields.Level).EffectiveLabel);
	}

	[Fact]
	public void Link_fields_have_no_card_checkbox()
	{
		var pta = _db.AddOrganizationType("PTA");
		var cut = RenderComponent<FastInfoSettingsPanel>(p => p.Add(x => x.OrganizationTypeId, pta.TypeId));

		Assert.Empty(cut.FindAll("input[aria-label='Show Website on directory cards']"));
		Assert.Single(cut.FindAll("input[aria-label='Show Address on directory cards']"));
	}

	[Fact]
	public async Task General_information_uses_the_types_labels_and_saves()
	{
		var pta = _db.AddOrganizationType("PTA");
		var org = _db.AddOrganization("Bayside Middle PTA", pta);
		var service = new FastInfoService(_db.Factory);
		var settings = (await service.GetSettingsAsync(pta.TypeId))
			.Select(s => s.Key == FastInfoFields.Meetings ? s with { Label = "General meetings" } : s).ToList();
		await service.SaveSettingsAsync(pta.TypeId, settings);

		var cut = RenderComponent<GeneralInfoPanel>(p => p
			.Add(x => x.OrganizationId, org.Id)
			.Add(x => x.OrganizationTypeId, pta.TypeId));

		Assert.Contains("General meetings", cut.Find("label[for='gi-meetings']").TextContent);
		cut.Find("#gi-email").Change("not-an-email");
		cut.FindAll("button").Single(b => b.TextContent == "Save").Click();
		cut.WaitForAssertion(() => Assert.Contains("valid email", cut.Markup));

		cut.Find("#gi-email").Change("pta@example.org");
		cut.FindAll("button").Single(b => b.TextContent == "Save").Click();
		cut.WaitForAssertion(() => Assert.Contains("Saved.", cut.Markup));
		Assert.Equal("pta@example.org", (await service.GetGeneralInfoAsync(org.Id))!.ContactEmail);
	}

	[Fact]
	public async Task Links_can_be_added_and_saved_from_general_information()
	{
		var pta = _db.AddOrganizationType("PTA");
		var org = _db.AddOrganization("Bayside Middle PTA", pta);
		var cut = RenderComponent<GeneralInfoPanel>(p => p
			.Add(x => x.OrganizationId, org.Id)
			.Add(x => x.OrganizationTypeId, pta.TypeId));

		cut.FindAll("button").Single(b => b.TextContent.Contains("Add a link")).Click();
		cut.Find("input[aria-label='Link 1 name']").Change("Volunteer sign-ups");
		cut.Find("input[aria-label='Link 1 address']").Change("not a url");
		cut.FindAll("button").Single(b => b.TextContent == "Save").Click();
		cut.WaitForAssertion(() => Assert.Contains("full web address", cut.Markup));

		cut.Find("input[aria-label='Link 1 address']").Change("https://signup.example.org/bayside");
		cut.FindAll("button").Single(b => b.TextContent == "Save").Click();
		cut.WaitForAssertion(() => Assert.Contains("Saved.", cut.Markup));

		var links = await new FastInfoService(_db.Factory).GetLinksAsync(org.Id);
		Assert.Equal("Volunteer sign-ups", Assert.Single(links).Label);
	}
}
