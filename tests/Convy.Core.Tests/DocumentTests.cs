using System.IO.Compression;

namespace Convy.Core.Tests;

public class DocumentTests
{
    [Fact]
    public void Pdf_wird_erkannt_und_hat_bild_und_dokument()
    {
        Assert.Equal(MediaFamily.Pdf, FileClassifier.Classify("C:\\x\\Rechnung.PDF"));
        Assert.Equal([CategoryKind.Image, CategoryKind.Document], FileClassifier.CategoriesFor(MediaFamily.Pdf));
    }

    [Fact]
    public void Pdf_formate_vollstaendig()
    {
        Assert.Equal(["png", "jpg"], ConversionCatalog.FormatsFor(MediaFamily.Pdf, CategoryKind.Image).Select(f => f.Id));
        Assert.Equal(["pdf", "docx", "html", "txt"], ConversionCatalog.FormatsFor(MediaFamily.Pdf, CategoryKind.Document).Select(f => f.Id));
    }

    [Fact]
    public void Absaetze_werden_zusammengefuehrt()
    {
        var p = DocumentWriters.Paragraphs("Erste Zeile\nzweite Zeile\n\nNeuer Ab-\nsatz\n");
        Assert.Equal(["Erste Zeile zweite Zeile", "Neuer Absatz"], p);
    }

    [Fact]
    public void Html_maskiert_Sonderzeichen()
    {
        var html = DocumentWriters.ToHtml("A & B", ["<b>x</b>"]);
        Assert.Contains("A &amp; B", html);
        Assert.Contains("&lt;b&gt;x&lt;/b&gt;", html);
        Assert.Contains("contenteditable", html);
    }

    [Fact]
    public void Docx_ist_gueltiges_zip_mit_text()
    {
        var path = Path.Combine(Path.GetTempPath(), "convy-test-" + Guid.NewGuid().ToString("N") + ".docx");
        try
        {
            DocumentWriters.WriteDocx(path, ["Grüße & mehr"]);
            using var zip = ZipFile.OpenRead(path);
            var entry = zip.GetEntry("word/document.xml");
            Assert.NotNull(entry);
            using var r = new StreamReader(entry!.Open());
            var xml = r.ReadToEnd();
            Assert.Contains("Grüße &amp; mehr", xml);
            System.Xml.Linq.XDocument.Parse(xml);
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void Jpeg_groesse_wird_gelesen()
    {
        // minimales JPEG-Gerüst: SOI, SOF0 (8 Bit, 30 hoch, 40 breit, 1 Komponente)
        byte[] jpg = [0xFF, 0xD8, 0xFF, 0xC0, 0x00, 0x0B, 0x08, 0x00, 0x1E, 0x00, 0x28, 0x01, 0x01, 0x11, 0x00, 0xFF, 0xD9];
        Assert.Equal((40, 30), DocumentWriters.JpegSize(jpg));
    }

    [Fact]
    public void Bild_pdf_hat_pdf_struktur()
    {
        byte[] jpg = [0xFF, 0xD8, 0xFF, 0xC0, 0x00, 0x0B, 0x08, 0x00, 0x1E, 0x00, 0x28, 0x01, 0x01, 0x11, 0x00, 0xFF, 0xD9];
        var path = Path.Combine(Path.GetTempPath(), "convy-test-" + Guid.NewGuid().ToString("N") + ".pdf");
        try
        {
            DocumentWriters.WriteImagePdf(path, [jpg, jpg], 72);
            var text = System.Text.Encoding.Latin1.GetString(File.ReadAllBytes(path));
            Assert.StartsWith("%PDF-1.4", text);
            Assert.Contains("/Count 2", text);
            Assert.EndsWith("%%EOF\n", text);
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void Pdf_hat_keine_Groessenschaetzung()
    {
        var f = ConversionCatalog.FormatsFor(MediaFamily.Pdf, CategoryKind.Image)[0];
        Assert.Null(SizeEstimator.Estimate(f, f.Profiles[0], MediaFamily.Pdf, new MediaInfo { FileSize = 1000 }));
    }
}
