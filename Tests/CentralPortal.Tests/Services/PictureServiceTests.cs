using CentralPortal.Tests.Support;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Logging.Abstractions;
using SiteEngine.Entities;
using SiteEngine.Tools;
using SkiaSharp;
using WebApp.Services;

namespace CentralPortal.Tests.Services;

// A group's picture library: one file per picture however often it's
// uploaded, each group's own entry, the size limit, and pictures uploaded
// before the library given to the groups whose pages use them.
public class PictureServiceTests : IDisposable
{
	private readonly TestDb _db = new();
	private readonly string _root = Path.Combine(Path.GetTempPath(), "cp-pictures-" + Guid.NewGuid().ToString("N"));
	private readonly PictureService _pictures;

	public PictureServiceTests()
	{
		Directory.CreateDirectory(_root);
		_pictures = new PictureService(_db.Factory, new Env(_root), NullLogger<PictureService>.Instance);
	}

	public void Dispose()
	{
		_db.Dispose();
		Directory.Delete(_root, recursive: true);
	}

	private Guid NewGroup(string name) => _db.OrganizationFor(_db.AddSite(name).Id);

	private string PathOf(string url) => Path.Combine(_root, url.TrimStart('/').Replace('/', Path.DirectorySeparatorChar));

	[Fact]
	public async Task Uploading_the_same_picture_again_reuses_the_one_the_group_has()
	{
		var group = NewGroup("Bayside Middle");
		var photo = PictureCleanerTests.PhonePhoto();

		var first = await _pictures.AddForOrganizationAsync(group, photo, "Fall Festival", null);
		var again = await _pictures.AddForOrganizationAsync(group, photo.ToArray(), "Fall Festival copy", null);

		Assert.True(first.Success, first.Error);
		Assert.False(first.AlreadyHad);
		Assert.True(again.AlreadyHad);
		Assert.Equal(first.Picture!.Id, again.Picture!.Id);
		Assert.StartsWith("/uploads/pictures/", first.Picture.Url);
		Assert.True(File.Exists(PathOf(first.Picture.Url)));
		Assert.True(File.ReadAllBytes(PathOf(first.Picture.Url)).AsSpan().IndexOf("SecretPhone"u8) < 0);
		using var db = _db.CreateContext();
		Assert.Equal(1, db.PictureFiles.Count());
		Assert.Equal(1, db.Pictures.Count());
	}

	[Fact]
	public async Task Two_groups_uploading_the_same_picture_share_one_file()
	{
		var bayside = NewGroup("Bayside Middle");
		var luxford = NewGroup("Luxford Elementary");
		var logo = PictureCleanerTests.Picture(SKEncodedImageFormat.Png);

		var a = await _pictures.AddForOrganizationAsync(bayside, logo, "Logo", null);
		var b = await _pictures.AddForOrganizationAsync(luxford, logo, "Our logo", null);

		Assert.False(b.AlreadyHad);
		Assert.Equal(a.Picture!.Url, b.Picture!.Url);
		using var db = _db.CreateContext();
		Assert.Equal(1, db.PictureFiles.Count());
		Assert.Equal(2, db.Pictures.Count());
		var (baysideList, _) = await _pictures.ListForSiteAsync(db.Organizations.Single(o => o.Id == bayside).SiteId!.Value);
		Assert.Equal(["Logo"], baysideList.Select(p => p.Name));
	}

	[Fact]
	public async Task A_group_cant_go_over_its_total()
	{
		var group = NewGroup("Bayside Middle");
		using (var db = _db.CreateContext())
		{
			db.PictureLimits.Single(l => l.Id == PictureLimit.DefaultId).MaxTotalBytes = 100;
			db.SaveChanges();
		}

		var result = await _pictures.AddForOrganizationAsync(group, PictureCleanerTests.Picture(SKEncodedImageFormat.Png), "Logo", null);

		Assert.False(result.Success);
		Assert.Contains("over its 1 KB", result.Error);
	}

	[Fact]
	public async Task Earlier_uploads_go_to_the_groups_whose_pages_use_them_once()
	{
		var site = _db.AddSite("Bayside Middle");
		var group = _db.OrganizationFor(site.Id);
		var folder = Path.Combine(_root, "uploads", "page-images");
		Directory.CreateDirectory(folder);
		File.WriteAllBytes(Path.Combine(folder, "used.jpg"), PictureCleanerTests.PhonePhoto());
		File.WriteAllBytes(Path.Combine(folder, "unused.png"), PictureCleanerTests.Picture(SKEncodedImageFormat.Png));

		var menu = new SiteMenuService(_db.Factory, new SiteAddresses(new ToolRegistry([])));
		var section = (await menu.ListForEditingAsync(site.Id)).Single(s => s.Key == "GoodToKnow");
		var saved = await menu.SavePageAsync(site.Id, new SitePageEdit
		{
			SectionId = section.Id, Title = "Apps", Body = "![Logo](/uploads/page-images/used.jpg)", Visibility = SiteEngine.Enums.ContentVisibility.Public,
		}, null);
		Assert.True(saved.Success, saved.Error);

		await _pictures.ClaimEarlierUploadsAsync();
		await _pictures.ClaimEarlierUploadsAsync();

		using var db = _db.CreateContext();
		Assert.Equal(2, db.PictureFiles.Count());
		var picture = db.Pictures.Single();
		Assert.Equal(group, picture.OrganizationId);
		Assert.Equal("/uploads/page-images/used.jpg", db.PictureFiles.Single(f => f.Id == picture.PictureFileId).Url);
		// Cleaned where it is: the page's address still works, without the hidden details.
		Assert.True(File.ReadAllBytes(Path.Combine(folder, "used.jpg")).AsSpan().IndexOf("SecretPhone"u8) < 0);
	}

	private sealed class Env(string root) : IWebHostEnvironment
	{
		public string ContentRootPath { get; set; } = root;
		public string WebRootPath { get; set; } = root;
		public string EnvironmentName { get; set; } = "Test";
		public string ApplicationName { get; set; } = "Test";
		public IFileProvider WebRootFileProvider { get; set; } = new NullFileProvider();
		public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
	}
}
