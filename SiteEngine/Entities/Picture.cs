namespace SiteEngine.Entities;

// Pictures for page text (md/LaunchLog.md, "A picture library for pages").
//
// A PictureFile is one stored file, kept once however many groups use it: it
// is named by a fingerprint of its bytes (SHA-256), so the same picture
// uploaded twice is one file. Uploads are cleaned first (PictureCleaner:
// hidden details such as where a photo was taken are removed, it's turned
// the right way up and very large ones are shrunk), and the fingerprint is
// taken after cleaning.
//
// A Picture is one owner's entry for a file: its name and who added it. The
// owner is Central Portal, an Organization Type (shared with every group of
// that type), or an Organization (its own; its child groups see a parent's
// pictures to use, not to change). An owner has each file at most once.
// Deleting a Picture leaves the file while another Picture uses it.
public enum PictureOwnerKind
{
	CentralPortal = 0,
	OrganizationType = 1,
	Organization = 2,
}

public class PictureFile
{
	public Guid Id { get; set; } = Guid.NewGuid();

	// SHA-256 of the cleaned bytes, lower-case hex. Files uploaded before
	// fingerprinting share it if they were identical (not unique for them).
	public string Hash { get; set; } = string.Empty;

	// Where it's served: /uploads/pictures/{hash}.jpg, or an older upload's
	// own address (/uploads/page-images/...), kept so pages using it still work.
	public string Url { get; set; } = string.Empty;

	public string ContentType { get; set; } = string.Empty;

	public long Bytes { get; set; }

	public int Width { get; set; }

	public int Height { get; set; }

	public DateTimeOffset CreatedAtUtc { get; set; } = DateTimeOffset.UtcNow;

	public List<Picture> Pictures { get; set; } = [];
}

public class Picture
{
	public Guid Id { get; set; } = Guid.NewGuid();

	public Guid PictureFileId { get; set; }

	public PictureFile File { get; set; } = null!;

	public PictureOwnerKind OwnerKind { get; set; }

	// Set when OwnerKind is OrganizationType.
	public int? OrganizationTypeId { get; set; }

	// Set when OwnerKind is Organization.
	public Guid? OrganizationId { get; set; }

	// What the uploader's file was called, without its extension ("Fall
	// Festival flyer"), so they can find it again.
	public string Name { get; set; } = string.Empty;

	public string? UploadedByIdentityUserId { get; set; }

	public DateTimeOffset CreatedAtUtc { get; set; } = DateTimeOffset.UtcNow;
}

// How big pictures may be. The row with no OrganizationId is the default for
// every group; a row for one Organization replaces it for that group.
// Changed in the database for now (Global Admin's Images tab later).
public class PictureLimit
{
	// The default row's Id (seeded by the migration).
	public static readonly Guid DefaultId = new("6d1f3c2a-9b7e-4c55-8a1e-2f4b6c8d0e11");

	public Guid Id { get; set; } = Guid.NewGuid();

	public Guid? OrganizationId { get; set; }

	// The largest file someone may upload, before cleaning (phones' photos
	// are often 3 to 8 MB).
	public long MaxUploadBytes { get; set; }

	// The longest side a stored picture may have; larger ones are shrunk.
	public int MaxLongSidePixels { get; set; }

	// All of a group's pictures together, as stored. Null: no limit.
	public long? MaxTotalBytes { get; set; }
}
