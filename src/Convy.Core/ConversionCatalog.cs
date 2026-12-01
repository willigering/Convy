namespace Convy.Core;

/// <summary>Liefert nur sinnvolle Zielformate und Qualitätsprofile je Dateityp und Kategorie.</summary>
public static class ConversionCatalog
{
    public static IReadOnlyList<OutputFormat> FormatsFor(MediaFamily family, CategoryKind category)
    {
        if (family == MediaFamily.Unknown) return [];
        return (family, category) switch
        {
            (MediaFamily.Video, CategoryKind.Video) => VideoFormats(),
            (MediaFamily.Video, CategoryKind.Audio) => AudioFormats(),
            (MediaFamily.Video, CategoryKind.Image) => FrameFormats(),
            (MediaFamily.Audio, CategoryKind.Audio) => AudioFormats(),
            (MediaFamily.Image, CategoryKind.Image) => ImageFormats(),
            _ => []
        };
    }

    public static OutputFormat? FindFormat(MediaFamily family, CategoryKind category, string formatId)
        => FormatsFor(family, category).FirstOrDefault(f => string.Equals(f.Id, formatId, StringComparison.OrdinalIgnoreCase));

    public static ConversionProfile? FindProfile(OutputFormat format, string profileId)
        => format.Profiles.FirstOrDefault(p => string.Equals(p.Id, profileId, StringComparison.OrdinalIgnoreCase));

    static IReadOnlyList<OutputFormat> AudioFormats() =>
    [
        new("mp3", "MP3", ".mp3", CategoryKind.Audio,
        [
            P("high", "Hohe Qualität", null, false, new EncoderSettings { AudioBitrateKbps = 320, AudioCodec = "libmp3lame" }),
            P("balanced", "Ausgewogen", "192 kbit/s", true, new EncoderSettings { AudioBitrateKbps = 192, AudioCodec = "libmp3lame" }),
            P("small", "Kleine Datei", "128 kbit/s", true, new EncoderSettings { AudioBitrateKbps = 128, AudioCodec = "libmp3lame" }),
        ]),
        new("wav", "WAV", ".wav", CategoryKind.Audio,
        [
            P("high", "Hohe Qualität", "48 kHz / 24 bit", false, new EncoderSettings { SampleRate = 48000, AudioBits = 24, AudioChannels = 2 }),
            P("small", "Kleine Datei", "44,1 kHz / 16 bit", true, new EncoderSettings { SampleRate = 44100, AudioBits = 16, AudioChannels = 2 }),
        ]),
        new("flac", "FLAC", ".flac", CategoryKind.Audio,
        [
            P("high", "Hohe Qualität", null, false, new EncoderSettings { FlacCompression = 4, SampleRate = 48000, AudioBits = 24 }),
            P("small", "Kleine Datei", "hohe Kompression", true, new EncoderSettings { FlacCompression = 8 }),
        ]),
    ];

    static IReadOnlyList<OutputFormat> VideoFormats() =>
    [
        new("mp4", "MP4", ".mp4", CategoryKind.Video,
        [
            P("high", "Hohe Qualität", null, false, new EncoderSettings { VideoCodec = "libx264", Crf = 18, Preset = "medium", AudioCodec = "aac", VideoAudioBitrateKbps = 192 }),
            P("balanced", "Ausgewogen", null, false, new EncoderSettings { VideoCodec = "libx264", Crf = 23, Preset = "medium", AudioCodec = "aac", VideoAudioBitrateKbps = 160 }),
            P("small", "Kleine Datei", "720p", true, new EncoderSettings { VideoCodec = "libx264", Crf = 28, Preset = "medium", MaxHeight = 720, AudioCodec = "aac", VideoAudioBitrateKbps = 96 }),
        ]),
        new("webm", "WebM", ".webm", CategoryKind.Video,
        [
            P("high", "Hohe Qualität", null, false, new EncoderSettings { VideoCodec = "libvpx-vp9", Crf = 30, AudioCodec = "libopus", VideoAudioBitrateKbps = 160 }),
            P("small", "Kleine Datei", "720p", true, new EncoderSettings { VideoCodec = "libvpx-vp9", Crf = 40, MaxHeight = 720, AudioCodec = "libopus", VideoAudioBitrateKbps = 96 }),
        ]),
        new("mkv", "MKV", ".mkv", CategoryKind.Video,
        [
            P("high", "Hohe Qualität", null, false, new EncoderSettings { VideoCodec = "libx264", Crf = 18, Preset = "medium", AudioCodec = "aac", VideoAudioBitrateKbps = 192 }),
            P("small", "Kleine Datei", "720p", true, new EncoderSettings { VideoCodec = "libx264", Crf = 28, Preset = "medium", MaxHeight = 720, AudioCodec = "aac", VideoAudioBitrateKbps = 96 }),
        ]),
        new("gif", "GIF", ".gif", CategoryKind.Video,
        [
            P("high", "Hohe Qualität", "15 fps", true, new EncoderSettings { Fps = 15, MaxHeight = 720 }),
            P("small", "Kleine Datei", "480p / 10 fps", true, new EncoderSettings { Fps = 10, MaxHeight = 480 }),
        ]),
    ];

    static IReadOnlyList<OutputFormat> FrameFormats() =>
    [
        new("png", "PNG", ".png", CategoryKind.Image,
        [
            P("high", "Hohe Qualität", null, false, new EncoderSettings { ExportFrame = true, FrameAtSeconds = 1, PngCompression = 2 }),
            P("small", "Kleine Datei", "max. 1280 px", true, new EncoderSettings { ExportFrame = true, FrameAtSeconds = 1, MaxImageEdge = 1280, PngCompression = 8 }),
        ]),
        new("jpg", "JPG", ".jpg", CategoryKind.Image,
        [
            P("high", "Hohe Qualität", null, false, new EncoderSettings { ExportFrame = true, FrameAtSeconds = 1, ImageQuality = 95 }),
            P("small", "Kleine Datei", "1280 px / 80 %", true, new EncoderSettings { ExportFrame = true, FrameAtSeconds = 1, ImageQuality = 80, MaxImageEdge = 1280 }),
        ]),
        new("webp", "WebP", ".webp", CategoryKind.Image,
        [
            P("high", "Hohe Qualität", null, false, new EncoderSettings { ExportFrame = true, FrameAtSeconds = 1, ImageQuality = 95 }),
            P("small", "Kleine Datei", "1280 px / 75 %", true, new EncoderSettings { ExportFrame = true, FrameAtSeconds = 1, ImageQuality = 75, MaxImageEdge = 1280 }),
        ]),
        new("bmp", "BMP", ".bmp", CategoryKind.Image,
        [
            P("high", "Hohe Qualität", null, false, new EncoderSettings { ExportFrame = true, FrameAtSeconds = 1 }),
            P("small", "Kleine Datei", "max. 1280 px", true, new EncoderSettings { ExportFrame = true, FrameAtSeconds = 1, MaxImageEdge = 1280 }),
        ]),
    ];

    static IReadOnlyList<OutputFormat> ImageFormats() =>
    [
        new("png", "PNG", ".png", CategoryKind.Image,
        [
            P("high", "Hohe Qualität", null, false, new EncoderSettings { PngCompression = 2 }),
            P("small", "Kleine Datei", "max. 1600 px", true, new EncoderSettings { PngCompression = 9, MaxImageEdge = 1600, SmartShrink = true }),
        ]),
        new("jpg", "JPG", ".jpg", CategoryKind.Image,
        [
            P("high", "Hohe Qualität", null, false, new EncoderSettings { ImageQuality = 95 }),
            P("balanced", "Ausgewogen", "85 % Qualität", true, new EncoderSettings { ImageQuality = 85, MaxImageEdge = 2560, SmartShrink = true }),
            P("small", "Kleine Datei", "max. 1600 px", true, new EncoderSettings { ImageQuality = 70, MaxImageEdge = 1600, SmartShrink = true }),
        ]),
        new("webp", "WebP", ".webp", CategoryKind.Image,
        [
            P("high", "Hohe Qualität", null, false, new EncoderSettings { ImageQuality = 95 }),
            P("small", "Kleine Datei", "max. 1600 px", true, new EncoderSettings { ImageQuality = 70, MaxImageEdge = 1600, SmartShrink = true }),
        ]),
        new("bmp", "BMP", ".bmp", CategoryKind.Image,
        [
            P("high", "Hohe Qualität", null, false, new EncoderSettings()),
            P("small", "Kleine Datei", "max. 1920 px", true, new EncoderSettings { MaxImageEdge = 1920 }),
        ]),
        new("ico", "ICO", ".ico", CategoryKind.Image,
        [
            P("high", "Hohe Qualität", "16–256 px", false, new EncoderSettings { IcoSizes = [16, 32, 48, 256] }),
            P("small", "Kleine Datei", "16–48 px", true, new EncoderSettings { IcoSizes = [16, 32, 48] }),
        ]),
        new("gif", "GIF", ".gif", CategoryKind.Image,
        [
            P("high", "Hohe Qualität", null, false, new EncoderSettings()),
            P("small", "Kleine Datei", "max. 1280 px", true, new EncoderSettings { MaxImageEdge = 1280 }),
        ]),
        new("tiff", "TIFF", ".tiff", CategoryKind.Image,
        [
            P("high", "Hohe Qualität", null, false, new EncoderSettings()),
            P("small", "Kleine Datei", "max. 1920 px", true, new EncoderSettings { MaxImageEdge = 1920 }),
        ]),
    ];

    static ConversionProfile P(string id, string title, string? tag, bool reduced, EncoderSettings settings)
        => new(id, title, tag, reduced, settings);
}
