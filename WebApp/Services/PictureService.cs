using Microsoft.AspNetCore.Components.Forms;
using Microsoft.EntityFrameworkCore;
using SiteEngine.Data;
using SiteEngine.Entities;

namespace WebApp.Services;

// One of a group's pictures, as the chooser lists it.
public sealed record PictureItem(Guid Id, string Name, string Url, long Bytes, int Width, int Height, DateTimeOffset AddedAtUtc);

// An upload's outcome: the picture, whether the group already had it, or what went wrong.
public sealed record PictureUploadResult(PictureItem? Picture, bool AlreadyHad, string? Error)
{
	public bool Success => Picture is not null;
}

// A group's pictures (Picture, PictureFile; see Picture.cs): upload, which
// cleans the picture (PictureCleaner) and keeps one file per fingerprint,
// and the list the page editor's Picture chooser shows. For now only the
// group's own; Central Portal's, the type's and the parent group's come
// with the Images tabs.
public class PictureService(IDbContextFactory<AppDbContext> dbFactory, IWebHostEnvironment env, ILogger<PictureService> logger)
{
	public const string Folder = "pictures";

	// A website's group, or null (the Portal has none).
	private static async Task<Guid?> OrganizationOfAsync(AppDbContext db, Guid siteId, CancellationToken ct) =>
		await db.Organizations.Where(o => o.SiteId == siteId).Select(o => (Guid?)o.Id).FirstOrDefaultAsync(ct);

	public async Task<PictureLimit> LimitForSiteAsync(Guid siteId, CancellationToken ct = default)
	{
		await using var db = await dbFactory.CreateDbContextAsync(ct);
		return await LimitAsync(db, await OrganizationOfAsync(db, siteId, ct), ct);
	}

	private static async Task<PictureLimit> LimitAsync(AppDbContext db, Guid? organizationId, CancellationToken ct) =>
		(organizationId is { } id ? await db.PictureLimits.AsNoTracking().FirstOrDefaultAsync(l => l.OrganizationId == id, ct) : null)
		?? await db.PictureLimits.AsNoTracking().FirstOrDefaultAsync(l => l.OrganizationId == null, ct)
		?? new PictureLimit { MaxUploadBytes = 10L * 1024 * 1024, MaxLongSidePixels = 2000, MaxTotalBytes = 200L * 1024 * 1024 };

	// The group's own pictures, newest first, and how much room they take.
	public async Task<(List<PictureItem> Pictures, long TotalBytes)> ListForSiteAsync(Guid siteId, CancellationToken ct = default)
	{
		await using var db = await dbFactory.CreateDbContextAsync(ct);
		if (await OrganizationOfAsync(db, siteId, ct) is not { } organizationId)
			return ([], 0);
		var pictures = await db.Pictures.AsNoTracking()
			.Where(p => p.OwnerKind == PictureOwnerKind.Organization && p.OrganizationId == organizationId)
			.Select(p => new PictureItem(p.Id, p.Name, p.File.Url, p.File.Bytes, p.File.Width, p.File.Height, p.CreatedAtUtc))
			.ToListAsync(ct);
		pictures = [.. pictures.OrderByDescending(p => p.AddedAtUtc)];
		return (pictures, pictures.Sum(p => p.Bytes));
	}

	public async Task<PictureUploadResult> UploadForSiteAsync(Guid siteId, IBrowserFile file, string? identityUserId, CancellationToken ct = default)
	{
		await using var db = await dbFactory.CreateDbContextAsync(ct);
		if (await OrganizationOfAsync(db, siteId, ct) is not { } organizationId)
			return new(null, false, "This website has no group to keep pictures for.");
		var limit = await LimitAsync(db, organizationId, ct);
		if (file.Size > limit.MaxUploadBytes)
			return new(null, false, $"That picture is {Megabytes(file.Size)}. Pictures can be up to {Megabytes(limit.MaxUploadBytes)}.");

		byte[] original;
		using (var buffer = new MemoryStream())
		{
			await using var stream = file.OpenReadStream(limit.MaxUploadBytes, ct);
			await stream.CopyToAsync(buffer, ct);
			original = buffer.ToArray();
		}
		return await AddAsync(db, organizationId, limit, original, NameOf(file.Name), identityUserId, ct);
	}

	// Cleans and stores the bytes as one of the group's pictures. Separate
	// from the browser's file so tests can call it.
	public async Task<PictureUploadResult> AddForOrganizationAsync(Guid organizationId, byte[] original, string name, string? identityUserId, CancellationToken ct = default)
	{
		await using var db = await dbFactory.CreateDbContextAsync(ct);
		var limit = await LimitAsync(db, organizationId, ct);
		if (original.LongLength > limit.MaxUploadBytes)
			return new(null, false, $"That picture is {Megabytes(original.LongLength)}. Pictures can be up to {Megabytes(limit.MaxUploadBytes)}.");
		return await AddAsync(db, organizationId, limit, original, name, identityUserId, ct);
	}

	private async Task<PictureUploadResult> AddAsync(
		AppDbContext db, Guid organizationId, PictureLimit limit, byte[] original, string name, string? identityUserId, CancellationToken ct)
	{
		PictureCleaner.Cleaned cleaned;
		try
		{
			cleaned = PictureCleaner.Clean(original, limit.MaxLongSidePixels);
		}
		catch (InvalidOperationException ex)
		{
			return new(null, false, ex.Message);
		}

		var stored = await db.PictureFiles.FirstOrDefaultAsync(f => f.Hash == cleaned.Hash, ct);
		if (stored is not null)
		{
			var had = await db.Pictures.AsNoTracking()
				.Where(p => p.OwnerKind == PictureOwnerKind.Organization && p.OrganizationId == organizationId && p.PictureFileId == stored.Id)
				.Select(p => new PictureItem(p.Id, p.Name, stored.Url, stored.Bytes, stored.Width, stored.Height, p.CreatedAtUtc))
				.FirstOrDefaultAsync(ct);
			if (had is not null)
				return new(had, true, null);
		}

		if (limit.MaxTotalBytes is { } max)
		{
			var used = await db.Pictures
				.Where(p => p.OwnerKind == PictureOwnerKind.Organization && p.OrganizationId == organizationId)
				.SumAsync(p => (long?)p.File.Bytes, ct) ?? 0;
			var adding = stored?.Bytes ?? cleaned.Bytes.LongLength;
			if (used + adding > max)
				return new(null, false, $"Your group's pictures would take {Megabytes(used + adding)}, over its {Megabytes(max)}. Remove some it no longer uses, or ask Central Portal for more room.");
		}

		if (stored is null)
		{
			var url = $"/uploads/{Folder}/{cleaned.Hash}{cleaned.Extension}";
			var path = PathOf(url);
			Directory.CreateDirectory(Path.GetDirectoryName(path)!);
			if (!File.Exists(path))
				await File.WriteAllBytesAsync(path, cleaned.Bytes, ct);
			stored = new PictureFile
			{
				Hash = cleaned.Hash,
				Url = url,
				ContentType = cleaned.ContentType,
				Bytes = cleaned.Bytes.LongLength,
				Width = cleaned.Width,
				Height = cleaned.Height,
			};
			db.PictureFiles.Add(stored);
		}

		var picture = new Picture
		{
			File = stored,
			OwnerKind = PictureOwnerKind.Organization,
			OrganizationId = organizationId,
			Name = name,
			UploadedByIdentityUserId = identityUserId,
		};
		db.Pictures.Add(picture);
		await db.SaveChangesAsync(ct);
		return new(new PictureItem(picture.Id, picture.Name, stored.Url, stored.Bytes, stored.Width, stored.Height, picture.CreatedAtUtc), false, null);
	}

	// Pictures uploaded before this library (wwwroot/uploads/page-images/*):
	// each is cleaned where it is (same address, so pages keep working),
	// fingerprinted, and given to the groups whose pages use it. One no page
	// uses gets a file record with no owner (Global Admin can clear those
	// later). Runs at startup; does nothing for a file it already knows.
	public async Task ClaimEarlierUploadsAsync(CancellationToken ct = default)
	{
		var folder = Path.Combine(env.WebRootPath, "uploads", "page-images");
		if (!Directory.Exists(folder))
			return;

		await using var db = await dbFactory.CreateDbContextAsync(ct);
		var known = (await db.PictureFiles.Select(f => f.Url).ToListAsync(ct)).ToHashSet(StringComparer.OrdinalIgnoreCase);
		var files = Directory.GetFiles(folder)
			.Select(path => (Path: path, Url: $"/uploads/page-images/{Path.GetFileName(path)}"))
			.Where(f => !known.Contains(f.Url))
			.ToList();
		if (files.Count == 0)
			return;

		var pages = await db.SitePages.AsNoTracking()
			.Where(p => p.Body.Contains("/uploads/page-images/"))
			.Select(p => new { p.SiteId, p.Body })
			.ToListAsync(ct);
		var organizations = await db.Organizations.AsNoTracking()
			.Where(o => o.SiteId != null)
			.Select(o => new { o.Id, SiteId = o.SiteId!.Value })
			.ToDictionaryAsync(o => o.SiteId, o => o.Id, ct);
		var limit = await LimitAsync(db, null, ct);

		foreach (var (path, url) in files)
		{
			try
			{
				var original = await File.ReadAllBytesAsync(path, ct);
				var cleaned = PictureCleaner.Clean(original, limit.MaxLongSidePixels);
				// Cleaned in place when it's the same kind of file, so its address
				// still fits; otherwise (a misnamed file) it's recorded as it is.
				var cleanedHere = SameKind(Path.GetExtension(path), cleaned.Extension);
				if (cleanedHere && !cleaned.Bytes.AsSpan().SequenceEqual(original))
					await File.WriteAllBytesAsync(path, cleaned.Bytes, ct);
				var bytes = cleanedHere ? cleaned.Bytes : original;

				var stored = new PictureFile
				{
					Hash = PictureCleaner.HashOf(bytes),
					Url = url,
					ContentType = cleaned.ContentType,
					Bytes = bytes.LongLength,
					Width = cleaned.Width,
					Height = cleaned.Height,
					CreatedAtUtc = new DateTimeOffset(File.GetCreationTimeUtc(path), TimeSpan.Zero),
				};
				db.PictureFiles.Add(stored);

				var owners = pages
					.Where(p => p.Body.Contains(url, StringComparison.OrdinalIgnoreCase))
					.Select(p => organizations.TryGetValue(p.SiteId, out var org) ? org : (Guid?)null)
					.OfType<Guid>()
					.Distinct();
				foreach (var owner in owners)
					db.Pictures.Add(new Picture
					{
						File = stored,
						OwnerKind = PictureOwnerKind.Organization,
						OrganizationId = owner,
						Name = "Picture added " + stored.CreatedAtUtc.ToString("MMMM d, yyyy"),
						CreatedAtUtc = stored.CreatedAtUtc,
					});
				await db.SaveChangesAsync(ct);
			}
			catch (Exception ex) when (ex is InvalidOperationException or IOException or DbUpdateException)
			{
				logger.LogWarning(ex, "Couldn't add the earlier upload {Url} to the picture library.", url);
				db.ChangeTracker.Clear();
			}
		}
	}

	private static bool SameKind(string extension, string cleanedExtension) =>
		string.Equals(extension, cleanedExtension, StringComparison.OrdinalIgnoreCase)
		|| (cleanedExtension == ".jpg" && extension.Equals(".jpeg", StringComparison.OrdinalIgnoreCase));

	private string PathOf(string url) =>
		Path.Combine(env.WebRootPath, url.TrimStart('/').Replace('/', Path.DirectorySeparatorChar));

	// "IMG_2041.HEIC.jpg" → "IMG_2041.HEIC"; kept short.
	private static string NameOf(string fileName)
	{
		var name = Path.GetFileNameWithoutExtension(fileName).Trim();
		if (name.Length == 0)
			name = "Picture";
		return name.Length > 200 ? name[..200] : name;
	}

	public static string Megabytes(long bytes) =>
		bytes >= 1024 * 1024 ? $"{bytes / (1024.0 * 1024):0.#} MB"
		: bytes == 0 ? "0 KB"
		: $"{Math.Max(1, bytes / 1024)} KB";
}
