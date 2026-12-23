using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using SiteEngine.Entities;
using SiteEngine.Identity;

namespace SiteEngine.Data;

// Configuration is entirely the caller's responsibility (via DbContextOptions<AppDbContext>).
// This type never reads IConfiguration or decides its own provider — that keeps it correct
// under DI (Program.cs), factory creation (IDbContextFactory<AppDbContext>), and tests
// (TestDbContextFactory) with a single, predictable code path.
public class AppDbContext : IdentityDbContext<ApplicationUser>
{
	public AppDbContext(DbContextOptions<AppDbContext> options)
		: base(options)
	{
	}

	public DbSet<PortalConfig> PortalConfigs => Set<PortalConfig>();
	public DbSet<Site> Sites => Set<Site>();
	public DbSet<Person> People => Set<Person>();
	public DbSet<CustomRole> CustomRoles => Set<CustomRole>();
	public DbSet<OrganizationRole> OrganizationRoles => Set<OrganizationRole>();
	public DbSet<PlatformRole> PlatformRoles => Set<PlatformRole>();
	public DbSet<BoardPosition> BoardPositions => Set<BoardPosition>();
public DbSet<PortalTools> PortalTools { get; set; }
public DbSet<ToolRule> ToolRules { get; set; }
public DbSet<ToolPermission> ToolPermissions { get; set; }
public DbSet<LoginHistory> LoginHistories => Set<LoginHistory>();
public DbSet<LoginHistorySummary> LoginHistorySummaries => Set<LoginHistorySummary>();
public DbSet<SignInEmailAttempt> SignInEmailAttempts => Set<SignInEmailAttempt>();
public DbSet<MailSetting> MailSettings => Set<MailSetting>();
public DbSet<BannedEmail> BannedEmails => Set<BannedEmail>();
public DbSet<OrganizationType> OrganizationTypes => Set<OrganizationType>();
public DbSet<OrganizationLevel> OrganizationLevels => Set<OrganizationLevel>();
public DbSet<Organization> Organizations => Set<Organization>();
public DbSet<OrganizationTypeInfoField> OrganizationTypeInfoFields => Set<OrganizationTypeInfoField>();
public DbSet<OrganizationLink> OrganizationLinks => Set<OrganizationLink>();
public DbSet<OperationalCycle> OperationalCycles => Set<OperationalCycle>();
public DbSet<TypeRole> TypeRoles => Set<TypeRole>();
public DbSet<ParentAccessGrant> ParentAccessGrants => Set<ParentAccessGrant>();
public DbSet<SiteContentItem> SiteContentItems => Set<SiteContentItem>();
public DbSet<SiteSection> SiteSections => Set<SiteSection>();
public DbSet<SitePage> SitePages => Set<SitePage>();
	public DbSet<ScheduleDay> ScheduleDays => Set<ScheduleDay>();
	public DbSet<SiteCalendar> SiteCalendars => Set<SiteCalendar>();
	public DbSet<HiddenSharedCalendar> HiddenSharedCalendars => Set<HiddenSharedCalendar>();
	public DbSet<PictureFile> PictureFiles => Set<PictureFile>();
	public DbSet<Picture> Pictures => Set<Picture>();
	public DbSet<PictureLimit> PictureLimits => Set<PictureLimit>();
	public DbSet<TypeHomeBox> TypeHomeBoxes => Set<TypeHomeBox>();
	public DbSet<TypeSiteSection> TypeSiteSections => Set<TypeSiteSection>();
	public DbSet<Theme> Themes => Set<Theme>();
	public DbSet<ThemeVersion> ThemeVersions => Set<ThemeVersion>();
	public DbSet<ThemeFile> ThemeFiles => Set<ThemeFile>();
public DbSet<SignInHandoff> SignInHandoffs => Set<SignInHandoff>();
public DbSet<OrganizationTool> OrganizationTools => Set<OrganizationTool>();
public DbSet<ToolListing> ToolListings => Set<ToolListing>();


	protected override void OnModelCreating(ModelBuilder modelBuilder)
	{
		base.OnModelCreating(modelBuilder);

		// ---------------------------
		// ApplicationUser (login analytics)
		// ---------------------------
		modelBuilder.Entity<ApplicationUser>(entity =>
		{
			entity.HasOne<Site>()
				.WithMany()
				.HasForeignKey(x => x.LastLoginSiteId)
				.OnDelete(DeleteBehavior.SetNull);
		});

		// ---------------------------
		// SignInEmailAttempts: last 100 sign-in code requests
		// ---------------------------
		modelBuilder.Entity<SignInEmailAttempt>(entity =>
		{
			entity.ToTable("SignInEmailAttempts");
			entity.Property(x => x.Email).HasMaxLength(256).IsRequired();
			entity.Property(x => x.IpAddress).HasMaxLength(64);
			entity.Property(x => x.UserAgent).HasMaxLength(512);
			entity.Property(x => x.Host).HasMaxLength(255);
			entity.Property(x => x.Outcome).HasMaxLength(30).IsRequired();
			entity.Property(x => x.SmtpAccount).HasMaxLength(256);
			entity.Property(x => x.Error).HasMaxLength(2000);
			entity.Property(x => x.MessageId).HasMaxLength(255);
			entity.Property(x => x.BounceReason).HasMaxLength(1000);
			entity.HasIndex(x => x.MessageId);
		});

		// ---------------------------
		// MailSettings: the shared mail package's values (MailSetting)
		// ---------------------------
		modelBuilder.Entity<MailSetting>(entity =>
		{
			entity.ToTable("MailSettings");
			entity.HasKey(x => x.Key);
			entity.Property(x => x.Key).HasMaxLength(100);
			entity.Property(x => x.Value).IsRequired();
		});

		// ---------------------------
		// LoginHistory
		// ---------------------------
		modelBuilder.Entity<LoginHistory>(entity =>
		{
			entity.ToTable("LoginHistory");
			entity.HasKey(x => x.Id);

			entity.Property(x => x.UserId).HasMaxLength(450).IsRequired();
			entity.Property(x => x.IpAddress).HasMaxLength(64).IsRequired();
			entity.Property(x => x.UserAgent).HasMaxLength(512);
			entity.Property(x => x.Referrer).HasMaxLength(255);

			entity.HasOne<ApplicationUser>()
				.WithMany()
				.HasForeignKey(x => x.UserId)
				.OnDelete(DeleteBehavior.Cascade);

			entity.HasOne(x => x.Site)
				.WithMany()
				.HasForeignKey(x => x.SiteId)
				.OnDelete(DeleteBehavior.SetNull);

			entity.HasIndex(x => x.UserId);
			entity.HasIndex(x => x.LoginUtc);
		});

		// ---------------------------
		// LoginHistorySummary
		// ---------------------------
		modelBuilder.Entity<LoginHistorySummary>(entity =>
		{
			entity.ToTable("LoginHistorySummaries");
			entity.HasKey(x => x.Id);

			entity.Property(x => x.UserId).HasMaxLength(450).IsRequired();
			entity.Property(x => x.SchoolYear).HasMaxLength(16).IsRequired();

			entity.HasOne<ApplicationUser>()
				.WithMany()
				.HasForeignKey(x => x.UserId)
				.OnDelete(DeleteBehavior.Cascade);

			entity.HasOne(x => x.Site)
				.WithMany()
				.HasForeignKey(x => x.SiteId)
				.OnDelete(DeleteBehavior.SetNull);

			entity.HasIndex(x => new { x.UserId, x.SchoolYear }).IsUnique();
		});

		// ---------------------------
		// PortalConfig
		// ---------------------------
		modelBuilder.Entity<PortalConfig>(entity =>
		{
			entity.ToTable("PortalConfig");
			entity.HasKey(x => x.Id);

			entity.Property(x => x.Id)
				.ValueGeneratedNever();

			entity.Property(x => x.PortalName).HasMaxLength(255).IsRequired();
			entity.Property(x => x.PortalDomain).HasMaxLength(255).IsRequired();
			entity.Property(x => x.SiteNoticeText).HasMaxLength(500).IsRequired();
			entity.Property(x => x.SmtpHost).HasMaxLength(255).IsRequired();
			entity.Property(x => x.SmtpPort).IsRequired();
			entity.Property(x => x.SmtpFromAddress).HasMaxLength(255).IsRequired();
			entity.Property(x => x.SmtpUsername).HasMaxLength(255).IsRequired();
			entity.Property(x => x.SmtpPassword).HasMaxLength(255).IsRequired();
			entity.Property(x => x.UseSsl).IsRequired();
			entity.Property(x => x.EmailRepairFailedAttempts).HasDefaultValue(0);
			entity.Property(x => x.EmailRepairMaxAttempts).HasDefaultValue(5);

			entity.Property(x => x.LogoTemplateUrl).HasMaxLength(512);
			entity.Property(x => x.LogoTemplateFontFamily).HasMaxLength(100).IsRequired();
			entity.Property(x => x.LogoTemplateFontColor).HasMaxLength(20).IsRequired();
			entity.Property(x => x.LogoTemplateTextAlign).HasMaxLength(20).IsRequired();
		});

		// ---------------------------
		// OrganizationType
		// ---------------------------
		modelBuilder.Entity<OrganizationType>(entity =>
		{
			entity.Property(x => x.MemberIdentifierLabel).HasMaxLength(100);
			entity.Property(x => x.MemberName).HasMaxLength(100);
			entity.Property(x => x.DefaultLayout).HasMaxLength(40);
			entity.Property(x => x.DefaultThemeKey).HasMaxLength(60);
			entity.Property(x => x.MemberPluralName).HasMaxLength(100);
			entity.ToTable("OrganizationTypes");
			entity.HasKey(x => x.Id);

			entity.Property(x => x.Name).HasMaxLength(100).IsRequired();
			entity.Property(x => x.Description).HasMaxLength(2000).IsRequired();
			entity.Property(x => x.IconClass).HasMaxLength(100);
			entity.Property(x => x.IdentifierLabel).HasMaxLength(100);
			entity.Property(x => x.Key).HasMaxLength(100).IsRequired();
			entity.HasIndex(x => x.Key).IsUnique();
			entity.Property(x => x.Status).HasMaxLength(50).IsRequired();
			entity.Property(x => x.CycleName).HasMaxLength(100);
		});

		// ---------------------------
		// Sites
		// ---------------------------
		modelBuilder.Entity<Site>(entity =>
		{
			entity.ToTable("Sites");
			entity.HasKey(x => x.Id);

			entity.Property(x => x.PtaId).HasColumnType("char(8)").IsRequired();
			entity.Property(x => x.Hostname).HasMaxLength(255).IsRequired();
			entity.Property(x => x.Domain).HasMaxLength(255).IsRequired();
			entity.Property(x => x.SiteName).HasMaxLength(256).IsRequired();
			entity.Property(x => x.NoticeText).HasMaxLength(500);
			entity.Property(x => x.LogoUrl).HasMaxLength(512);
			entity.Property(x => x.BannerUrl).HasMaxLength(512).IsRequired();
			entity.Property(x => x.PTALogoVariantUrl).HasMaxLength(512);
			entity.Property(x => x.PartnerLogoUrl).HasMaxLength(512);
			entity.Property(x => x.DistrictLogoUrl).HasMaxLength(512);
			entity.Property(x => x.SchoolCrestUrl).HasMaxLength(512);
			entity.Property(x => x.HeaderName).HasMaxLength(100);
			entity.Property(x => x.MenuTextColor).HasMaxLength(7);

			entity.Property(x => x.Layout).HasMaxLength(40);
			entity.Property(x => x.ThemeKey).HasMaxLength(60);
			entity.Property(x => x.LayoutOptionsJson).HasMaxLength(2000);
			entity.Property(x => x.PrimaryColor).HasMaxLength(32);
			entity.Property(x => x.AccentColor).HasMaxLength(32);
			entity.Property(x => x.TopBarColor).HasMaxLength(32);
			entity.Property(x => x.FooterColor1).HasMaxLength(32);
			entity.Property(x => x.FooterColor2).HasMaxLength(32);
			entity.Property(x => x.FooterColor3).HasMaxLength(32);
			entity.Property(x => x.FooterColor4).HasMaxLength(32);


			entity.Property(x => x.ExternalUrl).HasMaxLength(512);

			entity.HasIndex(x => x.PtaId).IsUnique();
			entity.HasIndex(x => x.Hostname).IsUnique().HasFilter("[Hostname] <> ''");
			entity.HasIndex(x => x.Domain).IsUnique().HasFilter("[Domain] <> ''");

			// Site lists filter on SiteType (Portal vs organization sites) and
			// order by SiteName.
			entity.HasIndex(x => new { x.SiteType, x.SiteName });
		});

		// ---------------------------
		// Person
		// ---------------------------
		modelBuilder.Entity<Person>(entity =>
		{
			entity.ToTable("People");
			entity.HasKey(x => x.Id);

			entity.Property(x => x.FirstName).HasMaxLength(128).IsRequired();
			entity.Property(x => x.LastName).HasMaxLength(128).IsRequired();
			entity.Property(x => x.DisplayName).HasMaxLength(256).IsRequired();

			entity.Property(x => x.Email).HasMaxLength(255);
			entity.Property(x => x.Phone).HasMaxLength(32);

			// An Account is linked to at most one Person.
			entity.HasOne(x => x.IdentityUser)
				.WithMany()
				.HasForeignKey(x => x.IdentityUserId)
				.OnDelete(DeleteBehavior.Cascade);
			entity.HasIndex(x => x.IdentityUserId).IsUnique().HasFilter("[IdentityUserId] IS NOT NULL");

			// One record per email among people without an account; an account
			// holder is found by their account (PersonService.ForEmailAsync).
			entity.HasIndex(x => x.Email).IsUnique().HasFilter("[Email] IS NOT NULL AND [IdentityUserId] IS NULL");

			entity.HasOne<Organization>()
				.WithMany()
				.HasForeignKey(x => x.AddedByOrganizationId)
				.OnDelete(DeleteBehavior.NoAction);
		});

		// ---------------------------
		// CustomRole
		// ---------------------------
		modelBuilder.Entity<CustomRole>(entity =>
		{
			entity.ToTable("CustomRoles");
			entity.HasKey(x => x.Id);

			entity.Property(x => x.Name).HasMaxLength(128).IsRequired();
			entity.Property(x => x.Description).HasMaxLength(500);
			entity.Property(x => x.Actions).HasMaxLength(4000).IsRequired();
			entity.Property(x => x.CopiedActions).HasMaxLength(4000);
			entity.HasIndex(x => new { x.OrganizationId, x.Name }).IsUnique();

			// Deleting a premade role clears this first (RoleService).
			entity.HasOne<TypeRole>()
				.WithMany()
				.HasForeignKey(x => x.CopiedFromTypeRoleId)
				.OnDelete(DeleteBehavior.NoAction);

			entity.HasOne<Organization>()
				.WithMany()
				.HasForeignKey(x => x.OrganizationId)
				.OnDelete(DeleteBehavior.Cascade);
		});

		// ---------------------------
		// OrganizationRole (was SiteUserRole, keyed by Site)
		// ---------------------------
		modelBuilder.Entity<OrganizationRole>(entity =>
		{
			entity.ToTable("OrganizationRoles");
			entity.HasKey(x => x.Id);

			// A cycle someone holds a role in can't be deleted (OrganizationService).
			entity.HasOne(x => x.OperationalCycle)
				.WithMany()
				.HasForeignKey(x => x.OperationalCycleId)
				.OnDelete(DeleteBehavior.NoAction);

			// Deleting an Organization (legal requests only, md/DataRights.md)
			// takes its roles with it; people's accounts stay.
			entity.HasOne(x => x.Organization)
				.WithMany()
				.HasForeignKey(x => x.OrganizationId)
				.OnDelete(DeleteBehavior.Cascade);

			entity.HasOne(x => x.Person)
				.WithMany()
				.HasForeignKey(x => x.PersonId)
				.OnDelete(DeleteBehavior.Cascade);

			entity.HasOne(x => x.CustomRole)
				.WithMany()
				.HasForeignKey(x => x.CustomRoleId)
				.OnDelete(DeleteBehavior.NoAction);

			entity.HasOne(x => x.TypeRole)
				.WithMany()
				.HasForeignKey(x => x.TypeRoleId)
				.OnDelete(DeleteBehavior.NoAction);
		});

		// ---------------------------
		// PlatformRole (Global Admin, Portal admin)
		// ---------------------------
		modelBuilder.Entity<PlatformRole>(entity =>
		{
			entity.ToTable("PlatformRoles");
			entity.HasKey(x => x.Id);
			entity.HasIndex(x => new { x.PersonId, x.Role }).IsUnique();

			entity.HasOne(x => x.Person)
				.WithMany()
				.HasForeignKey(x => x.PersonId)
				.OnDelete(DeleteBehavior.Cascade);
		});

		// ---------------------------
		// BoardPosition
		// ---------------------------
		modelBuilder.Entity<BoardPosition>(entity =>
		{
			entity.ToTable("BoardPositions");
			entity.HasKey(x => x.Id);

			entity.Property(x => x.PositionName).HasMaxLength(128).IsRequired();
			entity.Property(x => x.SchoolYear).HasMaxLength(16).IsRequired();

			entity.HasOne(x => x.Person)
				.WithMany()
				.HasForeignKey(x => x.PersonId)
				.OnDelete(DeleteBehavior.Cascade);

			entity.HasOne(x => x.Organization)
				.WithMany()
				.HasForeignKey(x => x.OrganizationId)
				.OnDelete(DeleteBehavior.Cascade);
		});

		// ---------------------------
		// OrganizationLevel
		// ---------------------------
		modelBuilder.Entity<OrganizationLevel>(entity =>
		{
			entity.Property(x => x.PluralName).HasMaxLength(100);
			entity.Property(x => x.IdentifierLabel).HasMaxLength(100);
			entity.ToTable("OrganizationLevels");
			entity.HasKey(x => x.Id);

			entity.Property(x => x.Name).HasMaxLength(128).IsRequired();

			entity.HasOne(x => x.OrganizationType)
				.WithMany()
				.HasForeignKey(x => x.OrganizationTypeId)
				.OnDelete(DeleteBehavior.Restrict);

			// A level name only needs to be unique within its own Organization
			// Type — "Council" can exist for both PTA and a different type.
			entity.HasIndex(x => new { x.OrganizationTypeId, x.Name }).IsUnique();
		});

		// ---------------------------
		// Organization
		// ---------------------------
		modelBuilder.Entity<OrganizationLink>(entity =>
		{
			entity.ToTable("OrganizationLinks");
			entity.HasKey(x => x.Id);
			entity.Property(x => x.Label).HasMaxLength(100).IsRequired();
			entity.Property(x => x.Url).HasMaxLength(512).IsRequired();
			entity.HasIndex(x => x.OrganizationId);
			entity.HasOne(x => x.Organization)
				.WithMany()
				.HasForeignKey(x => x.OrganizationId)
				.OnDelete(DeleteBehavior.Cascade);
		});

		// What visitors read about each tool (md/Tools-HowTo.md).
		modelBuilder.Entity<ToolListing>(entity =>
		{
			entity.ToTable("ToolListings");
			entity.HasKey(x => x.Key);
			entity.Property(x => x.Key).HasMaxLength(100);
			entity.Property(x => x.Name).HasMaxLength(150).IsRequired();
			entity.Property(x => x.Summary).HasMaxLength(300).IsRequired();
			entity.Property(x => x.Status).HasMaxLength(50).IsRequired();
			entity.Property(x => x.Category).HasMaxLength(100).IsRequired();
			entity.Property(x => x.IconClass).HasMaxLength(100);
			entity.Property(x => x.Tile).HasMaxLength(30);
			entity.Property(x => x.ForTypes).HasMaxLength(500);
		});

		// Tools turned on per Organization (md/ToolsArchitecture.md §3).
		modelBuilder.Entity<OrganizationTool>(entity =>
		{
			entity.ToTable("OrganizationTools");
			entity.HasKey(x => new { x.OrganizationId, x.ToolName });
			entity.Property(x => x.ToolName).HasMaxLength(100);
			entity.HasOne(x => x.Organization)
				.WithMany()
				.HasForeignKey(x => x.OrganizationId)
				.OnDelete(DeleteBehavior.Cascade);
		});

		modelBuilder.Entity<OrganizationTypeInfoField>(entity =>
		{
			entity.ToTable("OrganizationTypeInfoFields");
			entity.HasKey(x => x.Id);
			entity.Property(x => x.FieldKey).HasMaxLength(40).IsRequired();
			entity.Property(x => x.Label).HasMaxLength(100);
			entity.HasIndex(x => new { x.OrganizationTypeId, x.FieldKey }).IsUnique();
			entity.HasOne(x => x.OrganizationType)
				.WithMany()
				.HasForeignKey(x => x.OrganizationTypeId)
				.OnDelete(DeleteBehavior.Cascade);
		});

		modelBuilder.Entity<Organization>(entity =>
		{
			entity.ToTable("Organizations");
			entity.HasKey(x => x.Id);

			entity.Property(x => x.Name).HasMaxLength(256).IsRequired();
			entity.Property(x => x.IdentifierValue).HasMaxLength(64);
			entity.Property(x => x.Description).HasMaxLength(2000);
			entity.Property(x => x.ExternalUrl).HasMaxLength(512);
			entity.Property(x => x.Address).HasMaxLength(500);
			entity.Property(x => x.Phone).HasMaxLength(50);
			entity.Property(x => x.ContactEmail).HasMaxLength(256);
			entity.Property(x => x.MeetingInfo).HasMaxLength(500);
			entity.Property(x => x.JoinUrl).HasMaxLength(512);
			entity.Property(x => x.OutreachNotes).HasMaxLength(8000);
			entity.Property(x => x.RetiredReason).HasMaxLength(500);

			entity.HasOne(x => x.OrganizationType)
				.WithMany()
				.HasForeignKey(x => x.OrganizationTypeId)
				.OnDelete(DeleteBehavior.Restrict);

			entity.HasOne(x => x.OrganizationLevel)
				.WithMany()
				.HasForeignKey(x => x.OrganizationLevelId)
				.OnDelete(DeleteBehavior.Restrict);

			entity.HasOne(x => x.ParentOrganization)
				.WithMany(x => x.ChildOrganizations)
				.HasForeignKey(x => x.ParentOrganizationId)
				.OnDelete(DeleteBehavior.Restrict);

			// SetNull (not Restrict) — deleting a Site should orphan the
			// Organization's SiteId, not block the delete or take the
			// Organization down with it. An Organization outliving its Site is
			// exactly the "0 or 1 Site" relationship this framework models.
			entity.HasOne(x => x.Site)
				.WithMany()
				.HasForeignKey(x => x.SiteId)
				.OnDelete(DeleteBehavior.SetNull);

			// An Organization has at most one Site, so the reverse direction
			// needs enforcing too — filtered so multiple NULLs (the common case
			// for non-site-eligible Organizations) don't collide under the
			// unique constraint.
			entity.HasIndex(x => x.SiteId).IsUnique().HasFilter("[SiteId] IS NOT NULL");

			// Unique within its own Organization Type, not globally — two
			// different Types can run entirely separate numbering schemes
			// without colliding (see Organization.IdentifierValue).
			entity.HasIndex(x => new { x.OrganizationTypeId, x.IdentifierValue })
				.IsUnique()
				.HasFilter("[IdentifierValue] IS NOT NULL");

			entity.HasIndex(x => x.ParentOrganizationId);
			entity.HasIndex(x => x.OrganizationTypeId);
		});

		// ---------------------------
		// OperationalCycle
		// ---------------------------
		modelBuilder.Entity<TypeRole>(entity =>
		{
			entity.ToTable("TypeRoles");
			entity.HasKey(x => x.Id);

			entity.Property(x => x.Key).HasMaxLength(100).IsRequired();
			entity.Property(x => x.Name).HasMaxLength(128).IsRequired();
			entity.Property(x => x.Description).HasMaxLength(500);
			entity.Property(x => x.Actions).HasMaxLength(4000).IsRequired();
			entity.HasIndex(x => new { x.OrganizationTypeId, x.Key }).IsUnique();

			// Like levels: remove a type's roles before the type.
			entity.HasOne(x => x.OrganizationType)
				.WithMany()
				.HasForeignKey(x => x.OrganizationTypeId)
				.OnDelete(DeleteBehavior.Restrict);
		});

		modelBuilder.Entity<OperationalCycle>(entity =>
		{
			entity.ToTable("OperationalCycles");
			entity.HasKey(x => x.Id);

			entity.Property(x => x.CycleTypeName).HasMaxLength(128).IsRequired();
			entity.Property(x => x.DisplayLabel).HasMaxLength(128).IsRequired();

			entity.HasOne(x => x.OrganizationType)
				.WithMany()
				.HasForeignKey(x => x.OrganizationTypeId)
				.OnDelete(DeleteBehavior.Restrict);

			entity.HasIndex(x => x.OrganizationTypeId);
		});

		// ---------------------------
		// ParentAccessGrant
		// ---------------------------
		modelBuilder.Entity<ParentAccessGrant>(entity =>
		{
			entity.ToTable("ParentAccessGrants");
			entity.HasKey(x => x.Id);

			entity.HasOne(x => x.ParentOrganization)
				.WithMany()
				.HasForeignKey(x => x.ParentOrganizationId)
				.OnDelete(DeleteBehavior.Restrict);

			entity.HasOne(x => x.ChildOrganization)
				.WithMany()
				.HasForeignKey(x => x.ChildOrganizationId)
				.OnDelete(DeleteBehavior.Restrict);

			// One grant per (parent, child) pair — revoking access deletes the
			// row rather than leaving a second, conflicting one behind.
			entity.HasIndex(x => new { x.ParentOrganizationId, x.ChildOrganizationId }).IsUnique();
		});

		// ---------------------------
		// BannedEmail
		// ---------------------------
		modelBuilder.Entity<BannedEmail>(entity =>
		{
			entity.ToTable("BannedEmails");
			entity.HasKey(x => x.Id);

			entity.Property(x => x.Email).HasMaxLength(255).IsRequired();
			entity.Property(x => x.Reason).HasMaxLength(1024);

			entity.HasIndex(x => x.Email).IsUnique();
		});

		// ---------------------------
		// SiteSection and SitePage: a site's menu and its pages
		// ---------------------------
		modelBuilder.Entity<SiteSection>(entity =>
		{
			entity.ToTable("SiteSections");
			entity.HasKey(x => x.Id);
			entity.Property(x => x.Title).HasMaxLength(100).IsRequired();
			entity.Property(x => x.Slug).HasMaxLength(100).IsRequired();
			entity.Property(x => x.Key).HasMaxLength(50);
			entity.Property(x => x.Intro).HasMaxLength(1000);
			entity.Property(x => x.EditorRoles).HasMaxLength(2000).IsRequired();
			entity.HasIndex(x => new { x.SiteId, x.Slug }).IsUnique();

			// Deleting a Site removes its menu, and with it its pages.
			entity.HasOne(x => x.Site)
				.WithMany()
				.HasForeignKey(x => x.SiteId)
				.OnDelete(DeleteBehavior.Cascade);
		});

		// Themes (md/GroupsAndBusinesses.md section 3): imported zips, each
		// import a version with its files.
		modelBuilder.Entity<Theme>(entity =>
		{
			entity.ToTable("Themes");
			entity.HasKey(x => x.Id);
			entity.Property(x => x.Key).HasMaxLength(60).IsRequired();
			entity.HasIndex(x => x.Key).IsUnique();
			entity.Property(x => x.Name).HasMaxLength(100).IsRequired();
			entity.Property(x => x.Description).HasMaxLength(500);
			entity.Property(x => x.Layout).HasMaxLength(40).IsRequired();
			entity.Property(x => x.Suits).HasMaxLength(500).IsRequired();
			entity.Property(x => x.Status).HasMaxLength(20).IsRequired();
		});
		modelBuilder.Entity<ThemeVersion>(entity =>
		{
			entity.ToTable("ThemeVersions");
			entity.HasKey(x => x.Id);
			entity.Property(x => x.ContentHash).HasMaxLength(64).IsRequired();
			entity.HasIndex(x => new { x.ThemeId, x.Number }).IsUnique();
			entity.HasOne(x => x.Theme).WithMany(t => t.Versions).HasForeignKey(x => x.ThemeId).OnDelete(DeleteBehavior.Cascade);
		});
		modelBuilder.Entity<ThemeFile>(entity =>
		{
			entity.ToTable("ThemeFiles");
			entity.HasKey(x => x.Id);
			entity.Property(x => x.Path).HasMaxLength(200).IsRequired();
			entity.Property(x => x.ContentType).HasMaxLength(60).IsRequired();
			entity.HasIndex(x => new { x.ThemeVersionId, x.Path }).IsUnique();
			entity.HasOne(x => x.ThemeVersion).WithMany(v => v.Files).HasForeignKey(x => x.ThemeVersionId).OnDelete(DeleteBehavior.Cascade);
		});

		modelBuilder.Entity<TypeSiteSection>(entity =>
		{
			entity.ToTable("TypeSiteSections");
			entity.HasKey(x => x.Id);

			entity.Property(x => x.Key).HasMaxLength(100).IsRequired();
			entity.Property(x => x.Title).HasMaxLength(40).IsRequired();
			entity.Property(x => x.Slug).HasMaxLength(100).IsRequired();
			entity.Property(x => x.Intro).HasMaxLength(1000);
			entity.Property(x => x.Kind).HasConversion<int>();
			entity.HasIndex(x => new { x.OrganizationTypeId, x.Key }).IsUnique();

			// Only a starter: it goes with its type.
			entity.HasOne(x => x.OrganizationType)
				.WithMany()
				.HasForeignKey(x => x.OrganizationTypeId)
				.OnDelete(DeleteBehavior.Cascade);
		});

		modelBuilder.Entity<TypeHomeBox>(entity =>
		{
			entity.ToTable("TypeHomeBoxes");
			entity.HasKey(x => x.Id);

			entity.Property(x => x.Key).HasMaxLength(100).IsRequired();
			entity.Property(x => x.Title).HasMaxLength(100).IsRequired();
			entity.Property(x => x.Hint).HasMaxLength(300);
			entity.Property(x => x.Example).HasMaxLength(2000);
			entity.HasIndex(x => new { x.OrganizationTypeId, x.Key }).IsUnique();

			// Only suggestions: they go with their type.
			entity.HasOne(x => x.OrganizationType)
				.WithMany()
				.HasForeignKey(x => x.OrganizationTypeId)
				.OnDelete(DeleteBehavior.Cascade);
		});

		modelBuilder.Entity<SitePage>(entity =>
		{
			entity.ToTable("SitePages");
			entity.HasKey(x => x.Id);

			entity.Property(x => x.Title).HasMaxLength(200).IsRequired();
			entity.Property(x => x.Slug).HasMaxLength(100).IsRequired();
			entity.Property(x => x.Summary).HasMaxLength(300);
			entity.Property(x => x.Key).HasMaxLength(100);
			entity.Property(x => x.Body).IsRequired();
			entity.Property(x => x.UpdatedByIdentityUserId).HasMaxLength(450);
			entity.HasIndex(x => new { x.SectionId, x.Slug }).IsUnique();
			entity.HasIndex(x => x.SiteId);

			// A page goes with its section, and so with its Site.
			entity.HasOne(x => x.Section)
				.WithMany(s => s.Pages)
				.HasForeignKey(x => x.SectionId)
				.OnDelete(DeleteBehavior.Cascade);
		});

		// ---------------------------
		// ScheduleDay: a site's schedule (A/B days, game days) and days off
		// ---------------------------
		modelBuilder.Entity<ScheduleDay>(entity =>
		{
			entity.ToTable("ScheduleDays");
			entity.HasKey(x => x.Id);
			entity.Property(x => x.Label).HasMaxLength(20);
			entity.Property(x => x.Note).HasMaxLength(200);
			entity.HasIndex(x => new { x.CalendarId, x.Date }).IsUnique();
			entity.HasIndex(x => x.SiteId);

			// The days go with their calendar (and so with its Site: SQL
			// Server allows one cascade path, so the Site key doesn't cascade).
			entity.HasOne<SiteCalendar>()
				.WithMany()
				.HasForeignKey(x => x.CalendarId)
				.OnDelete(DeleteBehavior.Cascade);
			entity.HasOne<Site>()
				.WithMany()
				.HasForeignKey(x => x.SiteId)
				.OnDelete(DeleteBehavior.NoAction);
		});

		// ---------------------------
		// SiteCalendar: a site's calendars; HiddenSharedCalendar: a parent's
		// shared calendar a child site has turned off
		// ---------------------------
		modelBuilder.Entity<SiteCalendar>(entity =>
		{
			entity.ToTable("SiteCalendars");
			entity.HasKey(x => x.Id);
			entity.Property(x => x.Name).HasMaxLength(60).IsRequired();
			entity.HasIndex(x => x.SiteId);
			entity.HasOne<Site>()
				.WithMany()
				.HasForeignKey(x => x.SiteId)
				.OnDelete(DeleteBehavior.Cascade);
		});

		modelBuilder.Entity<HiddenSharedCalendar>(entity =>
		{
			entity.ToTable("HiddenSharedCalendars");
			entity.HasKey(x => new { x.SiteId, x.CalendarId });
			entity.HasIndex(x => x.CalendarId);
			entity.HasOne<Site>()
				.WithMany()
				.HasForeignKey(x => x.SiteId)
				.OnDelete(DeleteBehavior.Cascade);
			// CalendarService.DeleteAsync removes these before the calendar.
			entity.HasOne<SiteCalendar>()
				.WithMany()
				.HasForeignKey(x => x.CalendarId)
				.OnDelete(DeleteBehavior.NoAction);
		});

		// ---------------------------
		// Pictures: one stored file per fingerprint, one entry per owner, limits
		// ---------------------------
		modelBuilder.Entity<PictureFile>(entity =>
		{
			entity.ToTable("PictureFiles");
			entity.HasKey(x => x.Id);
			entity.Property(x => x.Hash).HasMaxLength(64).IsRequired();
			entity.Property(x => x.Url).HasMaxLength(300).IsRequired();
			entity.Property(x => x.ContentType).HasMaxLength(50).IsRequired();
			entity.HasIndex(x => x.Hash);
			entity.HasIndex(x => x.Url).IsUnique();
		});

		modelBuilder.Entity<Picture>(entity =>
		{
			entity.ToTable("Pictures");
			entity.HasKey(x => x.Id);
			entity.Property(x => x.Name).HasMaxLength(200).IsRequired();
			entity.Property(x => x.UploadedByIdentityUserId).HasMaxLength(450);
			entity.Property(x => x.OwnerKind).HasConversion<int>();

			// An owner has each file once (NULLs count as equal here: one
			// Central Portal entry per file).
			entity.HasIndex(x => new { x.OwnerKind, x.OrganizationTypeId, x.OrganizationId, x.PictureFileId })
				.IsUnique()
				.HasFilter(null);

			entity.HasOne(x => x.File)
				.WithMany(f => f.Pictures)
				.HasForeignKey(x => x.PictureFileId)
				.OnDelete(DeleteBehavior.Restrict);

			// A group's pictures go with it. A type's must be moved or removed
			// before the type is (types are retired, not deleted), and one
			// cascade path keeps SQL Server happy.
			entity.HasOne<Organization>()
				.WithMany()
				.HasForeignKey(x => x.OrganizationId)
				.OnDelete(DeleteBehavior.Cascade);
			entity.HasOne<OrganizationType>()
				.WithMany()
				.HasForeignKey(x => x.OrganizationTypeId)
				.OnDelete(DeleteBehavior.Restrict);
		});

		modelBuilder.Entity<PictureLimit>(entity =>
		{
			entity.ToTable("PictureLimits");
			entity.HasKey(x => x.Id);
			entity.HasIndex(x => x.OrganizationId).IsUnique().HasFilter(null);
			entity.HasOne<Organization>()
				.WithMany()
				.HasForeignKey(x => x.OrganizationId)
				.OnDelete(DeleteBehavior.Cascade);

			// The default for every group: 10 MB uploads, 2000 pixels on the
			// longest side, 200 MB in all (md/LaunchLog.md, picture library).
			entity.HasData(new PictureLimit
			{
				Id = PictureLimit.DefaultId,
				OrganizationId = null,
				MaxUploadBytes = 10L * 1024 * 1024,
				MaxLongSidePixels = 2000,
				MaxTotalBytes = 200L * 1024 * 1024,
			});
		});

		// ---------------------------
		// SiteContentItem
		// ---------------------------
		modelBuilder.Entity<SiteContentItem>(entity =>
		{
			entity.ToTable("SiteContentItems");
			entity.HasKey(x => x.Id);

			entity.Property(x => x.Title).HasMaxLength(200).IsRequired();
			entity.Property(x => x.Summary).HasMaxLength(4000);
			entity.Property(x => x.LinkUrl).HasMaxLength(1024);
			entity.Property(x => x.LinkLabel).HasMaxLength(100);
			entity.Property(x => x.Location).HasMaxLength(200);
			entity.Property(x => x.GroupName).HasMaxLength(100);
			entity.Property(x => x.UpdatedByIdentityUserId).HasMaxLength(450);

			// Deleting a Site removes its content with it.
			entity.HasOne(x => x.Site)
				.WithMany()
				.HasForeignKey(x => x.SiteId)
				.OnDelete(DeleteBehavior.Cascade);

			// Every read is "this site's items of these kinds".
			entity.HasIndex(x => new { x.SiteId, x.Kind });

			// A dated item's calendar. CalendarService.DeleteAsync removes a
			// calendar's items first (one cascade path from Sites).
			entity.HasOne<SiteCalendar>()
				.WithMany()
				.HasForeignKey(x => x.CalendarId)
				.OnDelete(DeleteBehavior.NoAction);
			entity.HasIndex(x => x.CalendarId);
		});

		// ---------------------------
		// SignInHandoff (one-time sign-in links, portal -> a group's site)
		// ---------------------------
		modelBuilder.Entity<SignInHandoff>(entity =>
		{
			entity.ToTable("SignInHandoffs");
			entity.HasKey(x => x.Id);

			entity.Property(x => x.TokenHash).HasMaxLength(64).IsRequired();
			entity.Property(x => x.IdentityUserId).HasMaxLength(450).IsRequired();

			entity.HasIndex(x => x.TokenHash).IsUnique();
			entity.HasIndex(x => x.CreatedAtUtc);

			entity.HasOne<ApplicationUser>()
				.WithMany()
				.HasForeignKey(x => x.IdentityUserId)
				.OnDelete(DeleteBehavior.Cascade);

			entity.HasOne<Site>()
				.WithMany()
				.HasForeignKey(x => x.SiteId)
				.OnDelete(DeleteBehavior.Cascade);
		});
	}
}
