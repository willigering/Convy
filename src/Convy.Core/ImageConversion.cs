using SixLabors.ImageSharp;
using SixLabors.ImageSharp.Formats.Bmp;
using SixLabors.ImageSharp.Formats.Gif;
using SixLabors.ImageSharp.Formats.Jpeg;
using SixLabors.ImageSharp.Formats.Png;
using SixLabors.ImageSharp.Formats.Tiff;
using SixLabors.ImageSharp.Formats.Webp;
using SixLabors.ImageSharp.PixelFormats;
using SixLabors.ImageSharp.Processing;

namespace Convy.Core;

/// <summary>Bildumwandlung mit ImageSharp – ohne externe Werkzeuge.</summary>
public static class ImageConversion
{
    public static MediaInfo Probe(string path)
    {
        using var image = Image.Load(path);
        return new MediaInfo
        {
            Width = image.Width,
            Height = image.Height,
            FileSize = new FileInfo(path).Length,
            HasVideo = false,
            HasAudio = false
        };
    }

    public static void Convert(string inputPath, string outputPath, ConversionProfile profile, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var ext = FileClassifier.ExtensionOf(outputPath).TrimStart('.');
        using var image = Image.Load(inputPath);
        image.Mutate(c => c.AutoOrient());
        ApplyResize(image, profile.Settings.MaxImageEdge, profile.Settings.IcoSizes);
        cancellationToken.ThrowIfCancellationRequested();

        var dir = Path.GetDirectoryName(outputPath);
        if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);

        switch (ext)
        {
            case "jpg":
            case "jpeg":
                image.Save(outputPath, new JpegEncoder { Quality = profile.Settings.ImageQuality ?? 90 });
                break;
            case "png":
                image.Save(outputPath, new PngEncoder { CompressionLevel = ToPngLevel(profile.Settings.PngCompression) });
                break;
            case "webp":
                image.Save(outputPath, new WebpEncoder { Quality = profile.Settings.ImageQuality ?? 90 });
                break;
            case "bmp":
                image.Save(outputPath, new BmpEncoder());
                break;
            case "gif":
                image.Save(outputPath, new GifEncoder());
                break;
            case "tif":
            case "tiff":
                image.Save(outputPath, new TiffEncoder());
                break;
            case "ico":
                WriteIco(image, outputPath, profile.Settings.IcoSizes ?? [16, 32, 48, 256]);
                break;
            default:
                throw new NotSupportedException("Dieses Bildformat wird nicht unterstützt: " + ext);
        }
    }

    static void ApplyResize(Image image, int? maxEdge, int[]? icoSizes)
    {
        if (icoSizes is { Length: > 0 }) return; // ICO skaliert je Größe selbst
        if (maxEdge is null or <= 0) return;
        if (image.Width <= maxEdge && image.Height <= maxEdge) return;
        var longest = Math.Max(image.Width, image.Height);
        var scale = maxEdge.Value / (double)longest;
        var w = Math.Max(1, (int)Math.Round(image.Width * scale));
        var h = Math.Max(1, (int)Math.Round(image.Height * scale));
        image.Mutate(c => c.Resize(w, h));
    }

    static PngCompressionLevel ToPngLevel(int? value)
    {
        var v = Math.Clamp(value ?? 6, 0, 9);
        return (PngCompressionLevel)v;
    }

    static void WriteIco(Image source, string outputPath, int[] sizes)
    {
        var images = new List<(int Width, byte[] Png)>(sizes.Length);
        foreach (var size in sizes.Distinct().OrderBy(s => s))
        {
            if (size <= 0) continue;
            using var frame = source.CloneAs<Rgba32>();
            frame.Mutate(c => c.Resize(new ResizeOptions
            {
                Size = new Size(size, size),
                Mode = ResizeMode.Pad,
                PadColor = Color.Transparent,
                Sampler = KnownResamplers.Lanczos3
            }));
            using var ms = new MemoryStream();
            frame.Save(ms, new PngEncoder());
            images.Add((size, ms.ToArray()));
        }
        IcoWriter.Write(outputPath, images);
    }
}
