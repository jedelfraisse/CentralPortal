using CentralPortal.Tests.Support;
using SiteEngine.Entities;
using SiteEngine.Enums;
using WebApp.Services;

namespace CentralPortal.Tests.Services;

// A Division site's "Our Local Units" page lists only its own public members.
public class DivisionMembersTests : IDisposable
{
	private readonly TestDb _db = new();

	public void Dispose() => _db.Dispose();

	[Fact]
	public async Task Lists_only_this_divisions_public_members()
	{
		var pta = _db.AddOrganizationType("PTA");
		var council = _db.AddOrganization("Virginia Beach Council", pta);
		var other = _db.AddOrganization("Norfolk Council", pta);
		var bayside = _db.AddOrganization("Bayside Middle PTA", pta);
		var hidden = _db.AddOrganization("Hidden PTA", pta, OrganizationVisibility.Private);
		var norfolkSchool = _db.AddOrganization("Granby High PTSA", pta);
		using (var db = _db.CreateContext())
		{
			db.Find<Organization>(bayside.Id)!.ParentOrganizationId = council.Id;
			db.Find<Organization>(hidden.Id)!.ParentOrganizationId = council.Id;
			db.Find<Organization>(norfolkSchool.Id)!.ParentOrganizationId = other.Id;
			db.SaveChanges();
		}

		var service = new OrganizationService(_db.Factory);
		var members = await service.GetDirectoryOrganizationsAsync(parentOrganizationId: council.Id);

		Assert.Equal("Bayside Middle PTA", Assert.Single(members).Name);
	}
}
