using Microsoft.AspNetCore.Components.Forms;
using SkiaSharp;

namespace WebApp.Services;

// Backs every logo/branding upload field (PTA logo, district logo, school
// crest, partner logo). Files are saved under wwwroot/uploads/{subfolder}
// with a generated name — the caller never trusts the browser-supplied
// filename beyond its extension — and served back via UseStaticFiles.
public class FileUploadService(IWebHostEnvironment env)
{
	private const long MaxFileSizeBytes = 2 * 1024 * 1024;

	// Page pictures are often straight from a phone.
	private const long MaxPictureSizeBytes = 5 * 1024 * 1024;

	private static readonly HashSet<string> AllowedExtensions = new(StringComparer.OrdinalIgnoreCase)
	{
		".png", ".jpg", ".jpeg", ".gif", ".svg", ".webp",
	};

	private readonly IWebHostEnvironment _env = env;

	// Pictures in page text: PNG, JPG, GIF or WEBP only. No SVG, which can
	// carry script when opened on its own. Up to 5 MB.
	public Task<string> SavePictureAsync(IBrowserFile file, string subfolder, CancellationToken cancellationToken = default)
	{
		if (Path.GetExtension(file.Name).Equals(".svg", StringComparison.OrdinalIgnoreCase))
			throw new InvalidOperationException("Use a PNG, JPG, GIF or WEBP picture.");
		return SaveAsync(file, subfolder, MaxPictureSizeBytes, cancellationToken);
	}

	public Task<string> SaveImageAsync(IBrowserFile file, string subfolder, CancellationToken cancellationToken = default) =>
		SaveAsync(file, subfolder, MaxFileSizeBytes, cancellationToken);

	private async Task<string> SaveAsync(IBrowserFile file, string subfolder, long maxBytes, CancellationToken cancellationToken)
	{
		if (file.Size > maxBytes)
			throw new InvalidOperationException($"Image must be {maxBytes / (1024 * 1024)} MB or smaller.");

		var extension = Path.GetExtension(file.Name);
		if (string.IsNullOrEmpty(extension) || !AllowedExtensions.Contains(extension))
			throw new InvalidOperationException("Unsupported image type. Use PNG, JPG, GIF, SVG, or WEBP.");

		var uploadsRoot = Path.Combine(_env.WebRootPath, "uploads", subfolder);
		Directory.CreateDirectory(uploadsRoot);

		var fileName = $"{Guid.NewGuid():N}{extension.ToLowerInvariant()}";
		var fullPath = Path.Combine(uploadsRoot, fileName);

		await using var sourceStream = file.OpenReadStream(maxBytes, cancellationToken);
		await using var destinationStream = File.Create(fullPath);
		await sourceStream.CopyToAsync(destinationStream, cancellationToken);

		return $"/uploads/{subfolder}/{fileName}";
	}

	// Backs auto-filling the masthead logo Width/Height fields with an
	// uploaded image's own pixel size (see SiteDetail.razor's Branding edit
	// card) — a sensible starting point beats leaving them blank/defaulted.
	// Uses SKCodec (header-only) rather than decoding full pixel data — these
	// files are small, but no reason to pay for a full decode just to read
	// two numbers. Returns null for anything that isn't a raster format
	// SkiaSharp can read (SVG, most notably — allowed as an upload but has
	// no fixed pixel size to report), a missing file, or any decode failure;
	// callers should treat null as "couldn't determine it," not an error.
	public (int Width, int Height)? TryGetImageDimensions(string? relativeUrl)
	{
		if (string.IsNullOrWhiteSpace(relativeUrl))
			return null;

		var relativePath = relativeUrl.TrimStart('/').Replace('/', Path.DirectorySeparatorChar);
		var fullPath = Path.Combine(_env.WebRootPath, relativePath);
		if (!File.Exists(fullPath))
			return null;

		try
		{
			using var stream = File.OpenRead(fullPath);
			using var codec = SKCodec.Create(stream);
			return codec is null ? null : (codec.Info.Width, codec.Info.Height);
		}
		catch
		{
			return null;
		}
	}
}
