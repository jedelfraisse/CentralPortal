using System.Text.Json.Nodes;
using SiteEngine.Entities;
using SiteEngine.Enums;

namespace SiteEngine.Data;

public static class SeedData
{
	// Stable IDs
	public const int DefaultGlobalConfigId = 1;
	public static readonly Guid DefaultPortalSiteId =
		Guid.Parse("0F89AC2B-A0AC-40B8-B886-FD117E35903C");

	// Static fallback defaults (used if JSON missing)
	public static readonly PortalConfig DefaultGlobalConfig = new()
	{
		PortalName = "",
		PortalDomain = "",
		SmtpHost = "",
		SmtpPort = 587,
		SmtpFromAddress = "",
		SmtpUsername = "",
		SmtpPassword = "",
		UseSsl = true
	};

	public const string CommunityGroupTypeName = "Community group";
	public const string CommunityGroupTypeKey = "CommunityGroup";

	public static readonly Site DefaultPortalSite = new()
	{
		SiteType = SiteType.Portal,
		PtaId = "00000000",
		Hostname = "",
		Domain = "",
		SiteName = "Central Portal",
		LogoUrl = "/images/logo.png",
		BannerUrl = "/images/banner.png",
		PrimaryColor = "#003366",
		AccentColor = "#FFCC00",
		ShowInSearchEngines = true,
		CreatedAtUtc = DateTimeOffset.UtcNow,
		UpdatedAtUtc = DateTimeOffset.UtcNow
	};

	// ------------------------------------------------------------
	// Load defaults from portaldefaults.json (if present)
	// ------------------------------------------------------------
	private static JsonNode? LoadDefaultsJson()
	{
		var path = Path.Combine(AppContext.BaseDirectory, "portaldefaults.json");
		if (!File.Exists(path))
			return null;

		return JsonNode.Parse(File.ReadAllText(path));
	}

	// ------------------------------------------------------------
	// Main seeding method
	// ------------------------------------------------------------
	public static void EnsureSeedData(AppDbContext db)
	{
		var json = LoadDefaultsJson();

		// ------------------------------------------------------------
		// 1. PortalConfig
		// ------------------------------------------------------------
		var config = db.PortalConfigs.FirstOrDefault(c => c.Id == DefaultGlobalConfigId);
		if (config == null)
		{
			var cfgJson = json?["PortalConfig"];

			var newConfig = new PortalConfig
			{
				Id = DefaultGlobalConfigId,
				PortalName = cfgJson?["PortalName"]?.ToString() ?? DefaultGlobalConfig.PortalName,
				PortalDomain = cfgJson?["PortalDomain"]?.ToString() ?? DefaultGlobalConfig.PortalDomain,
				SmtpHost = cfgJson?["SmtpHost"]?.ToString() ?? DefaultGlobalConfig.SmtpHost,
				SmtpPort = int.TryParse(cfgJson?["SmtpPort"]?.ToString(), out var port)
					? port : DefaultGlobalConfig.SmtpPort,
				SmtpFromAddress = cfgJson?["SmtpFromAddress"]?.ToString() ?? DefaultGlobalConfig.SmtpFromAddress,
				SmtpUsername = cfgJson?["SmtpUsername"]?.ToString() ?? DefaultGlobalConfig.SmtpUsername,
				SmtpPassword = cfgJson?["SmtpPassword"]?.ToString() ?? DefaultGlobalConfig.SmtpPassword,
				UseSsl = bool.TryParse(cfgJson?["UseSsl"]?.ToString(), out var ssl)
					? ssl : DefaultGlobalConfig.UseSsl
			};

			db.PortalConfigs.Add(newConfig);
		}
		else if (config.SiteNoticeText == PortalConfig.EarlierSiteNoticeText)
		{
			// "early development" became "continued development"; wording
			// someone changed is left alone.
			config.SiteNoticeText = PortalConfig.DefaultSiteNoticeText;
		}
		foreach (var noticeSite in db.Sites.Where(s => s.NoticeText == PortalConfig.EarlierSiteNoticeText).ToList())
			noticeSite.NoticeText = PortalConfig.DefaultSiteNoticeText;

		// ------------------------------------------------------------
		// 2. Portal Site
		// ------------------------------------------------------------
		var site = db.Sites.FirstOrDefault(s => s.Id == DefaultPortalSiteId);
		if (site == null)
		{
			var siteJson = json?["PortalSite"];

			var newSite = new Site
			{
				Id = DefaultPortalSiteId,
				SiteType = SiteType.Portal,
				PtaId = siteJson?["PtaId"]?.ToString() ?? DefaultPortalSite.PtaId,
				Hostname = siteJson?["Hostname"]?.ToString() ?? DefaultPortalSite.Hostname,
				Domain = siteJson?["Domain"]?.ToString() ?? DefaultPortalSite.Domain,
				SiteName = siteJson?["SiteName"]?.ToString() ?? DefaultPortalSite.SiteName,
				LogoUrl = siteJson?["LogoUrl"]?.ToString() ?? DefaultPortalSite.LogoUrl,
				BannerUrl = siteJson?["BannerUrl"]?.ToString() ?? DefaultPortalSite.BannerUrl,
				PrimaryColor = siteJson?["PrimaryColor"]?.ToString() ?? DefaultPortalSite.PrimaryColor,
				AccentColor = siteJson?["AccentColor"]?.ToString() ?? DefaultPortalSite.AccentColor,
				ShowInSearchEngines = true,
				CreatedAtUtc = DateTimeOffset.UtcNow,
				UpdatedAtUtc = DateTimeOffset.UtcNow
			};

			db.Sites.Add(newSite);
		}

		// ------------------------------------------------------------
		// 3. Organization Types
		// ------------------------------------------------------------
		if (!db.OrganizationTypes.Any())
		{
			var pta = new OrganizationType
			{
				Key = "PTA",
				Name = "PTA",
				Description = "Parent Teacher Associations connect families, teachers, and " +
					"schools — organizing everything from fundraisers and family events to " +
					"advocacy for students, all built on the National PTA's everychild.onevoice. " +
					"mission. School PTAs belong to councils (citywide or regional), and each " +
					"can have its own site on this portal.",
				IconClass = "fa-solid fa-people-roof",
				SortOrder = 1,
				LogoRule = TypeLogoRule.PtaTemplate,
				// School years, July 1 to June 30, made ahead each year (CycleService).
				CycleRepeatsYearly = true, CycleName = "School Year", CycleStartMonth = 7, CycleStartDay = 1,
			};
			db.OrganizationTypes.Add(pta);
			// A starting point an admin can extend (State, National) or rename
			// under Global Admin → Organization Types → Levels.
			db.OrganizationLevels.Add(new OrganizationLevel { OrganizationType = pta, Name = "Council", Rank = 1, IsSiteEligible = true });
			db.OrganizationLevels.Add(new OrganizationLevel { OrganizationType = pta, Name = "School", Rank = 2, IsSiteEligible = true });

			// Kinds of group we expect but don't offer yet: hidden, Concept. Existing
			// databases got these from the OrganizationTypePackages migration.
			var union = AddHiddenStarterTypes(db);

			// Premade roles. Existing databases got these from the TypeRoles
			// migration; keep the two in step.
			AddPremadeRoles(db, pta, PtaPremadeRoles);
			AddPremadeRoles(db, union, LaborUnionPremadeRoles);
		}

		// The catch-all type (CLAUDE.md §1a): for a group that doesn't fit a
		// specific kind yet. One level, plain words, no processes. Added on any
		// install that doesn't have it, not just a fresh one.
		if (!db.OrganizationTypes.Any(t => t.Key == CommunityGroupTypeKey || t.Name == CommunityGroupTypeName))
		{
			var communityGroup = new OrganizationType
			{
				Key = CommunityGroupTypeKey,
				Name = CommunityGroupTypeName,
				Description = "Any community group that doesn't fit a more specific kind yet: a civic " +
					"league, a club, a neighborhood association. It gets its listing, members and " +
					"tools, and a website if it wants one, with no set rules or processes. When " +
					"several groups of one kind join, they can move to a type of their own.",
				IconClass = "fa-solid fa-people-group",
				SortOrder = 99,
			};
			db.OrganizationTypes.Add(communityGroup);
			db.OrganizationLevels.Add(new OrganizationLevel
			{
				OrganizationType = communityGroup, Name = "Group", Rank = 1, IsSiteEligible = true,
			});
		}

		db.SaveChanges();

		// ------------------------------------------------------------
		// 4. Move legacy fixed site links into OrganizationLinks
		// ------------------------------------------------------------
		db.SaveChanges();
		MoveLegacySiteLinks(db);

		// ------------------------------------------------------------
		// 5. Retire the old "PTA Portal" default name
		// ------------------------------------------------------------
		RenameLegacyPortalDefaults(db);

		db.SaveChanges();
	}

	// Installs seeded before the rename to Central Portal still carry the old
	// PTA-branded defaults on the Portal site row (the defaults above only
	// apply when the row is first created). Replace them only when they are
	// still the exact old default text, so a name an admin chose on purpose is
	// never overwritten. Idempotent: does nothing once renamed.
	public static void RenameLegacyPortalDefaults(AppDbContext db)
	{
		var portal = db.Sites.FirstOrDefault(s => s.Id == DefaultPortalSiteId);
		if (portal is null)
			return;

		var changed = false;
		if (portal.SiteName == "PTA Portal")
		{
			portal.SiteName = DefaultPortalSite.SiteName;
			changed = true;
		}
		if (changed)
			portal.UpdatedAtUtc = DateTimeOffset.UtcNow;
	}

	// The old fixed Site columns (GiveBacksURL, FaceBookURL, ...) assumed
	// specific platforms (CLAUDE.md §0a). Copy any values into the site's
	// Organization as ordinary OrganizationLinks, then clear the columns so
	// this never copies twice. (Every site has an Organization: sites
	// are only created from one, and the Phase 1 backfill linked the rest.)
	// Workplace groups and labor unions (md/PostLaunchTasks.md, "Workplace groups,
	// unions and buying groups"): hidden and Concept until we've talked to a
	// real one. The OrganizationTypePackages migration adds the same two to
	// databases that already had types; keep the text in step.
	public const string LaborUnionDescription =
		"Labor unions run by their members: a local, the council above it and the national or " +
		"international union. Officers change, and elections, meetings, dues and yearly filings " +
		"come round every year.";
	public const string WorkplaceGroupDescription =
		"Volunteer groups inside a workplace: a social committee, a giving campaign, an employee " +
		"resource group or a club. Leaders change every year or two; what they know stays with the group.";

	// Premade roles (md/Roles.md): Key, Name, access level, extra actions.
	// The levels already bring most actions; these add what a role needs
	// beyond its level.
	public static readonly (string Key, string Name, string Description, SiteRole Level, string Actions)[] PtaPremadeRoles =
	[
		("President", "President", "Leads the board and the group. Can run everything on the site.", SiteRole.SiteAdmin, ""),
		("VicePresident", "Vice President", "Stands in for the President and often runs events.", SiteRole.Officer, "EventHub.Manage"),
		("Secretary", "Secretary", "Keeps minutes and records.", SiteRole.Officer, ""),
		("Treasurer", "Treasurer", "Looks after the money: budget, deposits and reports.", SiteRole.Officer, ""),
		("CommitteeChair", "Committee Chair", "Leads one committee or event.", SiteRole.Member, "EventHub.View"),
	];

	public static readonly (string Key, string Name, string Description, SiteRole Level, string Actions)[] LaborUnionPremadeRoles =
	[
		("President", "President", "Leads the local and its executive board.", SiteRole.SiteAdmin, ""),
		("SecretaryTreasurer", "Secretary-Treasurer", "Keeps records and the local's money.", SiteRole.Officer, ""),
		("Steward", "Steward", "Represents members at work.", SiteRole.Member, ""),
	];

	private static void AddPremadeRoles(AppDbContext db, OrganizationType type,
		(string Key, string Name, string Description, SiteRole Level, string Actions)[] roles)
	{
		for (var i = 0; i < roles.Length; i++)
		{
			var r = roles[i];
			db.TypeRoles.Add(new TypeRole
			{
				OrganizationType = type, Key = r.Key, Name = r.Name, Description = r.Description,
				AccessLevel = r.Level, Actions = r.Actions, SortOrder = i + 1,
			});
		}
	}

	private static OrganizationType AddHiddenStarterTypes(AppDbContext db)
	{
		var union = new OrganizationType
		{
			Key = "LaborUnion", Name = "Labor union", Description = LaborUnionDescription,
			IconClass = "fa-solid fa-helmet-safety", SortOrder = 50,
			Status = ReleaseStatus.Concept, IsVisible = false,
		};
		db.OrganizationTypes.Add(union);
		db.OrganizationLevels.Add(new OrganizationLevel { OrganizationType = union, Name = "International union", Rank = 1, IsSiteEligible = true });
		db.OrganizationLevels.Add(new OrganizationLevel { OrganizationType = union, Name = "Council", Rank = 2, IsSiteEligible = true });
		db.OrganizationLevels.Add(new OrganizationLevel { OrganizationType = union, Name = "Local", Rank = 3, IsSiteEligible = true });

		var workplace = new OrganizationType
		{
			Key = "WorkplaceGroup", Name = "Workplace group", Description = WorkplaceGroupDescription,
			IconClass = "fa-solid fa-briefcase", SortOrder = 60,
			Status = ReleaseStatus.Concept, IsVisible = false,
		};
		db.OrganizationTypes.Add(workplace);
		db.OrganizationLevels.Add(new OrganizationLevel { OrganizationType = workplace, Name = "Group", Rank = 1, IsSiteEligible = true });
		return union;
	}

	public static void MoveLegacySiteLinks(AppDbContext db)
	{
		var sites = db.Sites
			.Where(s => s.GiveBacksURL != "" || s.SignUpGeniusURL != "" || s.FaceBookURL != ""
				|| s.InstagramURL != "" || s.TwitterURL != "")
			.ToList();

		foreach (var site in sites)
		{
			var orgId = db.Organizations.Where(o => o.SiteId == site.Id).Select(o => (Guid?)o.Id).FirstOrDefault();
			if (orgId is null)
				continue;

			var order = db.OrganizationLinks.Count(l => l.OrganizationId == orgId);
			void Move(string label, LinkKind kind, string url)
			{
				if (string.IsNullOrWhiteSpace(url))
					return;
				db.OrganizationLinks.Add(new OrganizationLink
				{
					OrganizationId = orgId.Value, Label = label, Url = url.Trim(), Kind = kind, SortOrder = order++,
				});
			}

			Move("Join or donate (GiveBacks)", LinkKind.JoinOrDonate, site.GiveBacksURL);
			Move("Volunteer sign-ups (SignUpGenius)", LinkKind.Volunteer, site.SignUpGeniusURL);
			Move("Facebook", LinkKind.Social, site.FaceBookURL);
			Move("Instagram", LinkKind.Social, site.InstagramURL);
			Move("X (Twitter)", LinkKind.Social, site.TwitterURL);

			site.GiveBacksURL = site.SignUpGeniusURL = site.FaceBookURL = site.InstagramURL = site.TwitterURL = string.Empty;
		}

		db.SaveChanges();
	}
}
