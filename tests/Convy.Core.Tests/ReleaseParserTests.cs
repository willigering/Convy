namespace Convy.Core.Tests;

public class ReleaseParserTests
{
    const string Json = """
    {
      "tag_name": "v0.2.0", "html_url": "https://github.com/willigering/Convy/releases/tag/v0.2.0",
      "draft": false, "prerelease": false,
      "assets": [
        { "name": "Convy-0.2.0-portable.zip", "browser_download_url": "https://x/zip", "size": 10 },
        { "name": "Convy.exe", "browser_download_url": "https://x/Convy.exe", "size": 123456 },
        { "name": "Convy.exe.sha256", "browser_download_url": "https://x/Convy.exe.sha256", "size": 90 }
      ]
    }
    """;

    [Fact]
    public void Waehlt_die_EXE_und_den_Hash()
    {
        var info = ReleaseParser.Parse(Json);
        Assert.NotNull(info);
        Assert.Equal(new Version(0, 2, 0, 0), info!.Version);
        Assert.Equal("Convy.exe", info.AssetName);
        Assert.Equal("https://x/Convy.exe", info.DownloadUrl);
        Assert.Equal(123456, info.Size);
        Assert.Equal("https://x/Convy.exe.sha256", info.Sha256Url);
    }

    [Fact]
    public void Entwuerfe_und_Vorabversionen_werden_ignoriert()
    {
        Assert.Null(ReleaseParser.Parse(Json.Replace("\"prerelease\": false", "\"prerelease\": true")));
        Assert.Null(ReleaseParser.Parse(Json.Replace("\"draft\": false", "\"draft\": true")));
    }

    [Fact]
    public void Ohne_EXE_gibt_es_kein_Update() 
        => Assert.Null(ReleaseParser.Parse("""{ "tag_name": "v1.0.0", "assets": [ { "name": "a.zip", "browser_download_url": "u" } ] }"""));

    [Theory]
    [InlineData("v0.2.0", "0.1.0", true)]
    [InlineData("0.1.0", "0.1.0", false)]
    [InlineData("v0.10.0", "0.9.5", true)]
    [InlineData("v0.1", "0.1.0", false)]
    [InlineData("v0.0.9", "0.1.0", false)]
    public void Versionsvergleich(string tag, string current, bool newer)
        => Assert.Equal(newer, ReleaseParser.IsNewer(ReleaseParser.ParseVersion(tag)!, ReleaseParser.ParseVersion(current)!));

    [Fact]
    public void Sha256_wird_gelesen()
    {
        var h = new string('a', 64);
        Assert.Equal(h, ReleaseParser.ParseSha256(h.ToUpperInvariant() + "  Convy.exe\n"));
        Assert.Null(ReleaseParser.ParseSha256("kein hash"));
    }
}
