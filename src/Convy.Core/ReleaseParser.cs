using System.Text.Json;

namespace Convy.Core;

public sealed record ReleaseInfo(Version Version, string Tag, string AssetName, string DownloadUrl, long Size, string? Sha256Url, string PageUrl);

/// <summary>Liest die Antwort von „GET /repos/…/releases/latest“ und wählt die passende EXE.</summary>
public static class ReleaseParser
{
    public static Version? ParseVersion(string? tag)
    {
        if (string.IsNullOrWhiteSpace(tag)) return null;
        var t = tag.Trim().TrimStart('v', 'V');
        var cut = t.IndexOfAny(['-', '+', ' ']);
        if (cut > 0) t = t[..cut];
        if (!Version.TryParse(t, out var v)) return null;
        // 0.2 → 0.2.0, damit Vergleiche stabil sind
        return new Version(v.Major, v.Minor, Math.Max(v.Build, 0), Math.Max(v.Revision, 0));
    }

    public static bool IsNewer(Version candidate, Version current)
        => Normalize(candidate) > Normalize(current);

    static Version Normalize(Version v) => new(v.Major, v.Minor, Math.Max(v.Build, 0), Math.Max(v.Revision, 0));

    public static ReleaseInfo? Parse(string json)
    {
        try
        {
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;
            if (root.TryGetProperty("draft", out var draft) && draft.ValueKind == JsonValueKind.True) return null;
            if (root.TryGetProperty("prerelease", out var pre) && pre.ValueKind == JsonValueKind.True) return null;
            var tag = root.TryGetProperty("tag_name", out var t) ? t.GetString() : null;
            var version = ParseVersion(tag);
            if (version is null || tag is null) return null;
            var page = root.TryGetProperty("html_url", out var h) ? h.GetString() ?? "" : "";
            if (!root.TryGetProperty("assets", out var assets) || assets.ValueKind != JsonValueKind.Array) return null;

            string? exeName = null, exeUrl = null;
            long exeSize = 0;
            var bestRank = int.MaxValue;
            var hashUrls = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

            foreach (var a in assets.EnumerateArray())
            {
                var name = a.TryGetProperty("name", out var n) ? n.GetString() : null;
                var url = a.TryGetProperty("browser_download_url", out var u) ? u.GetString() : null;
                if (name is null || url is null) continue;
                if (name.EndsWith(".sha256", StringComparison.OrdinalIgnoreCase)) { hashUrls[name] = url; continue; }
                if (!name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) continue;
                var rank = name.Equals("Convy.exe", StringComparison.OrdinalIgnoreCase) ? 0
                    : name.StartsWith("Convy", StringComparison.OrdinalIgnoreCase) && !name.Contains("framework", StringComparison.OrdinalIgnoreCase) ? 1
                    : int.MaxValue;
                if (rank < bestRank)
                {
                    bestRank = rank;
                    exeName = name;
                    exeUrl = url;
                    exeSize = a.TryGetProperty("size", out var sz) && sz.TryGetInt64(out var l) ? l : 0;
                }
            }
            if (exeName is null || exeUrl is null) return null;
            hashUrls.TryGetValue(exeName + ".sha256", out var hashUrl);
            return new ReleaseInfo(version, tag, exeName, exeUrl, exeSize, hashUrl, page);
        }
        catch (JsonException) { return null; }
    }

    /// <summary>Erste 64 Hex-Zeichen aus einer .sha256-Datei („hash  dateiname“ oder nur der Hash).</summary>
    public static string? ParseSha256(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return null;
        var token = text.Trim().Split([' ', '\t', '\r', '\n', '*'], StringSplitOptions.RemoveEmptyEntries).FirstOrDefault();
        if (token is null || token.Length != 64) return null;
        return token.All(Uri.IsHexDigit) ? token.ToLowerInvariant() : null;
    }
}
