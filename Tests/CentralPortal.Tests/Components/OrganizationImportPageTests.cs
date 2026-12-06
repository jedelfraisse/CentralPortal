using Bunit;
using CentralPortal.Tests.Support;
using Microsoft.Extensions.DependencyInjection;
using SiteEngine.Enums;
using WebApp.Components.PortalPages.GlobalAdmin;
using WebApp.Services;

namespace CentralPortal.Tests.Components;

public class OrganizationImportPageTests : Bunit.TestContext, IDisposable
{
	private readonly TestDb _db = new();

	public OrganizationImportPageTests()
	{
		Services.AddSingleton(_db.Factory);
		Services.AddSingleton<OrganizationService>();
		Services.AddSingleton<OrganizationImportService>();
	}

	void IDisposable.Dispose()
	{
		Dispose();
		_db.Dispose();
	}

	[Fact]
	public void Paste_preview_then_import()
	{
		var pta = _db.AddOrganizationType("PTA", "Local Unit");
		using (var db = _db.CreateContext())
		{
			db.OrganizationTypes.Find(pta.TypeId)!.IdentifierRequirement = IdentifierRequirement.Optional;
			db.SaveChanges();
		}
		var cut = RenderComponent<OrganizationImport>();

		cut.Find("textarea").Input("PTA ID\tPTA\tAddress\tCity\tZIP Code\n00014540\tBayside Middle School PTA\t965 Newtown Rd\tVirginia Beach\t23462-1338");
		cut.FindAll("button").Single(b => b.TextContent == "Preview").Click();
		cut.WaitForAssertion(() => Assert.Contains("1 new", cut.Markup));
		cut.FindAll("button").Single(b => b.TextContent.Trim() == "Import 1").Click();

		cut.WaitForAssertion(() => Assert.Contains("1 added", cut.Markup));
		using var check = _db.CreateContext();
		Assert.Equal("Bayside Middle School PTA", check.Organizations.Single(o => o.IdentifierValue == "00014540").Name);
	}
}
