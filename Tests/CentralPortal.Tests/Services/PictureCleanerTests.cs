using SkiaSharp;
using WebApp.Services;

namespace CentralPortal.Tests.Services;

// What an upload goes through (the privacy page's "Pictures you upload"):
// hidden details removed, turned upright, shrunk when very large, and
// otherwise left as it was.
public class PictureCleanerTests
{
	// A 40×20 picture, red on the left half and blue on the right.
	internal static byte[] Picture(SKEncodedImageFormat format, int width = 40, int height = 20)
	{
		using var bitmap = new SKBitmap(width, height);
		using (var canvas = new SKCanvas(bitmap))
		{
			canvas.DrawRect(0, 0, width / 2f, height, new SKPaint { Color = SKColors.Red });
			canvas.DrawRect(width / 2f, 0, width / 2f, height, new SKPaint { Color = SKColors.Blue });
		}
		using var image = SKImage.FromBitmap(bitmap);
		return image.Encode(format, 95).ToArray();
	}

	// The JPEG with what a phone writes into it: the device's name and
	// "show this turned a quarter to the right" (EXIF orientation 6).
	internal static byte[] PhonePhoto()
	{
		var jpeg = Picture(SKEncodedImageFormat.Jpeg);
		byte[] tiff =
		[
			(byte)'I', (byte)'I', 0x2A, 0x00, 0x08, 0x00, 0x00, 0x00,       // little-endian TIFF, IFD at 8
			0x02, 0x00,                                                     // 2 entries
			0x0F, 0x01, 0x02, 0x00, 0x0C, 0x00, 0x00, 0x00, 0x26, 0x00, 0x00, 0x00, // Make: 12 chars at 38
			0x12, 0x01, 0x03, 0x00, 0x01, 0x00, 0x00, 0x00, 0x06, 0x00, 0x00, 0x00, // Orientation: 6
			0x00, 0x00, 0x00, 0x00,                                         // no next IFD
			.. "SecretPhone\0"u8.ToArray(),
		];
		byte[] header = [.. "Exif\0\0"u8.ToArray()];
		var length = 2 + header.Length + tiff.Length;
		byte[] app1 = [0xFF, 0xE1, (byte)(length >> 8), (byte)length, .. header, .. tiff];
		return [jpeg[0], jpeg[1], .. app1, .. jpeg[2..]];
	}

	private static SKColor PixelOf(byte[] bytes, int x, int y)
	{
		using var bitmap = SKBitmap.Decode(bytes);
		return bitmap.GetPixel(x, y);
	}

	[Fact]
	public void A_phone_photo_loses_its_hidden_details_and_is_turned_upright()
	{
		var photo = PhonePhoto();
		Assert.True(photo.AsSpan().IndexOf("SecretPhone"u8) >= 0);

		var cleaned = PictureCleaner.Clean(photo, maxLongSide: 2000);

		Assert.True(cleaned.Bytes.AsSpan().IndexOf("SecretPhone"u8) < 0);
		Assert.True(cleaned.Bytes.AsSpan().IndexOf("Exif"u8) < 0);
		Assert.Equal((20, 40), (cleaned.Width, cleaned.Height));
		Assert.Equal(".jpg", cleaned.Extension);
		// A quarter turn right: what was on the left is now at the top.
		var top = PixelOf(cleaned.Bytes, 10, 3);
		var bottom = PixelOf(cleaned.Bytes, 10, 36);
		Assert.True(top.Red > 200 && top.Blue < 60, $"top was {top}");
		Assert.True(bottom.Blue > 200 && bottom.Red < 60, $"bottom was {bottom}");
	}

	[Fact]
	public void A_very_large_picture_is_shrunk_to_the_longest_side_allowed()
	{
		var cleaned = PictureCleaner.Clean(Picture(SKEncodedImageFormat.Png, 3000, 1500), maxLongSide: 2000);

		Assert.Equal((2000, 1000), (cleaned.Width, cleaned.Height));
	}

	[Fact]
	public void A_plain_png_and_a_gif_are_kept_as_they_were()
	{
		var png = Picture(SKEncodedImageFormat.Png);
		Assert.Equal(png, PictureCleaner.Clean(png, 2000).Bytes);

		byte[] gif = [.. "GIF89a"u8.ToArray(), 0x01, 0x00, 0x01, 0x00, 0x80, 0x00, 0x00, 0xFF, 0xFF, 0xFF, 0x00, 0x00, 0x00,
			0x21, 0xF9, 0x04, 0x01, 0x00, 0x00, 0x00, 0x00, 0x2C, 0x00, 0x00, 0x00, 0x00, 0x01, 0x00, 0x01, 0x00, 0x00,
			0x02, 0x02, 0x44, 0x01, 0x00, 0x3B];
		var cleanedGif = PictureCleaner.Clean(gif, 2000);
		Assert.Equal(gif, cleanedGif.Bytes);
		Assert.Equal("image/gif", cleanedGif.ContentType);
	}

	[Fact]
	public void The_same_picture_cleans_to_the_same_fingerprint()
	{
		var photo = PhonePhoto();

		Assert.Equal(PictureCleaner.Clean(photo, 2000).Hash, PictureCleaner.Clean(photo.ToArray(), 2000).Hash);
		Assert.Equal(64, PictureCleaner.Clean(photo, 2000).Hash.Length);
	}

	[Fact]
	public void A_file_that_isnt_a_picture_is_refused()
	{
		var ex = Assert.Throws<InvalidOperationException>(() => PictureCleaner.Clean("<svg onload=alert(1)>"u8.ToArray(), 2000));
		Assert.Contains("PNG, JPG, GIF or WEBP", ex.Message);
	}
}
