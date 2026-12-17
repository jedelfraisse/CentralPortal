using System.Security.Cryptography;
using SkiaSharp;

namespace WebApp.Services;

// What happens to a picture when it's uploaded, so it carries nothing
// hidden (the privacy page and the upload chooser say so):
// - Saved again from its pixels, which drops what phones and cameras write
//   into the file: where it was taken (GPS), when, the device, and the like.
// - Turned the right way up first, since that instruction is one of the
//   details dropped.
// - Shrunk if its longest side is over the limit (PictureLimit).
// The picture itself isn't changed otherwise. A PNG with nothing hidden in
// it is kept as it was, since saving it again can make it bigger; a GIF is
// kept as it was, so a moving GIF keeps moving (GIFs don't carry location).
public static class PictureCleaner
{
	public sealed record Cleaned(byte[] Bytes, string Extension, string ContentType, int Width, int Height, string Hash);

	private const int Quality = 85;

	public static Cleaned Clean(byte[] original, int maxLongSide)
	{
		using var codec = SKCodec.Create(new SKMemoryStream(original))
			?? throw new InvalidOperationException("That file isn't a picture we can read. Use a PNG, JPG, GIF or WEBP picture.");

		var format = codec.EncodedFormat;
		if (format == SKEncodedImageFormat.Gif)
			return Done(original, ".gif", "image/gif", codec.Info.Width, codec.Info.Height);
		if (format is not (SKEncodedImageFormat.Jpeg or SKEncodedImageFormat.Png or SKEncodedImageFormat.Webp))
			throw new InvalidOperationException("Use a PNG, JPG, GIF or WEBP picture.");

		var origin = codec.EncodedOrigin;
		var (width, height) = Upright(codec.Info.Width, codec.Info.Height, origin);
		var scale = Math.Min(1.0, (double)maxLongSide / Math.Max(width, height));
		var needsResize = scale < 1.0;

		if (format == SKEncodedImageFormat.Png && origin == SKEncodedOrigin.TopLeft && !needsResize && !PngHasHiddenText(original))
			return Done(original, ".png", "image/png", width, height);

		using var decoded = SKBitmap.Decode(codec)
			?? throw new InvalidOperationException("That picture couldn't be read. Try saving it again as a PNG or JPG.");
		using var upright = Orient(decoded, origin);
		SKBitmap final = upright;
		SKBitmap? resized = null;
		try
		{
			if (needsResize)
			{
				var info = new SKImageInfo(
					Math.Max(1, (int)Math.Round(width * scale)),
					Math.Max(1, (int)Math.Round(height * scale)),
					upright.ColorType, upright.AlphaType);
				resized = upright.Resize(info, new SKSamplingOptions(SKCubicResampler.Mitchell))
					?? throw new InvalidOperationException("That picture couldn't be made smaller. Try a smaller one.");
				final = resized;
			}

			using var image = SKImage.FromBitmap(final);
			var (skFormat, extension, contentType) = format switch
			{
				SKEncodedImageFormat.Png => (SKEncodedImageFormat.Png, ".png", "image/png"),
				SKEncodedImageFormat.Webp => (SKEncodedImageFormat.Webp, ".webp", "image/webp"),
				_ => (SKEncodedImageFormat.Jpeg, ".jpg", "image/jpeg"),
			};
			using var data = image.Encode(skFormat, Quality)
				?? throw new InvalidOperationException("That picture couldn't be saved. Try saving it again as a PNG or JPG.");
			return Done(data.ToArray(), extension, contentType, final.Width, final.Height);
		}
		finally
		{
			resized?.Dispose();
		}
	}

	public static string HashOf(byte[] bytes) => Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();

	private static Cleaned Done(byte[] bytes, string extension, string contentType, int width, int height) =>
		new(bytes, extension, contentType, width, height, HashOf(bytes));

	// The picture's size once it's turned the right way up.
	private static (int Width, int Height) Upright(int width, int height, SKEncodedOrigin origin) =>
		Swaps(origin) ? (height, width) : (width, height);

	private static bool Swaps(SKEncodedOrigin origin) =>
		origin is SKEncodedOrigin.LeftTop or SKEncodedOrigin.RightTop or SKEncodedOrigin.RightBottom or SKEncodedOrigin.LeftBottom;

	// Draws the pixels the way the camera said to show them (EXIF orientation).
	private static SKBitmap Orient(SKBitmap source, SKEncodedOrigin origin)
	{
		if (origin == SKEncodedOrigin.TopLeft)
			return source.Copy();

		var (w, h) = Upright(source.Width, source.Height, origin);
		var result = new SKBitmap(new SKImageInfo(w, h, source.ColorType, source.AlphaType));
		using var canvas = new SKCanvas(result);
		switch (origin)
		{
			case SKEncodedOrigin.TopRight:      // mirrored
				canvas.Translate(w, 0); canvas.Scale(-1, 1); break;
			case SKEncodedOrigin.BottomRight:   // upside down
				canvas.Translate(w, h); canvas.RotateDegrees(180); break;
			case SKEncodedOrigin.BottomLeft:    // mirrored upside down
				canvas.Translate(0, h); canvas.Scale(1, -1); break;
			case SKEncodedOrigin.LeftTop:       // mirrored, on its side
				canvas.RotateDegrees(90); canvas.Scale(1, -1); break;
			case SKEncodedOrigin.RightTop:      // on its side (a phone held upright)
				canvas.Translate(w, 0); canvas.RotateDegrees(90); break;
			case SKEncodedOrigin.RightBottom:   // mirrored, on its other side
				canvas.Translate(w, h); canvas.RotateDegrees(90); canvas.Scale(-1, 1); break;
			case SKEncodedOrigin.LeftBottom:    // on its other side
				canvas.Translate(0, h); canvas.RotateDegrees(270); break;
		}
		canvas.DrawBitmap(source, 0, 0);
		canvas.Flush();
		return result;
	}

	// PNG chunks that can carry camera details or text (eXIf, tEXt, iTXt,
	// zTXt, tIME). Found by their names, which sit right before their data.
	private static bool PngHasHiddenText(byte[] png)
	{
		ReadOnlySpan<byte> bytes = png;
		return bytes.IndexOf("eXIf"u8) >= 0 || bytes.IndexOf("tEXt"u8) >= 0 || bytes.IndexOf("iTXt"u8) >= 0
			|| bytes.IndexOf("zTXt"u8) >= 0 || bytes.IndexOf("tIME"u8) >= 0;
	}
}
