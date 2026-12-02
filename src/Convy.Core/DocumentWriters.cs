using System.IO.Compression;
using System.Net;
using System.Text;

namespace Convy.Core;

/// <summary>Schreibt aus extrahiertem PDF-Text bearbeitbare Dokumente (HTML, Word) und aus Bildern ein kleines PDF.</summary>
public static class DocumentWriters
{
    /// <summary>Zerlegt Rohtext in Absätze: Leerzeilen trennen, Zeilenumbrüche innerhalb eines Blocks werden zu Leerzeichen.</summary>
    public static IReadOnlyList<string> Paragraphs(string raw)
    {
        var result = new List<string>();
        var current = new StringBuilder();
        foreach (var line in raw.Replace("\r\n", "\n").Replace('\r', '\n').Replace("\f", "\n\n").Split('\n'))
        {
            var t = line.Trim();
            if (t.Length == 0)
            {
                Flush();
                continue;
            }
            if (current.Length > 0)
            {
                // Silbentrennung am Zeilenende zusammenführen, sonst mit Leerzeichen verbinden
                if (current[^1] == '-' && current.Length > 1 && char.IsLetter(current[^2]) && char.IsLower(t[0])) current.Length--;
                else current.Append(' ');
            }
            current.Append(t);
        }
        Flush();
        return result;

        void Flush()
        {
            if (current.Length == 0) return;
            result.Add(current.ToString());
            current.Clear();
        }
    }

    public static string ToHtml(string title, IReadOnlyList<string> paragraphs)
    {
        var sb = new StringBuilder();
        sb.AppendLine("<!DOCTYPE html>");
        sb.AppendLine("<html lang=\"de\"><head><meta charset=\"utf-8\">");
        sb.AppendLine("<title>" + Esc(title) + "</title>");
        sb.AppendLine("<style>body{font-family:Segoe UI,Arial,sans-serif;max-width:46rem;margin:2rem auto;padding:0 1rem;line-height:1.6;color:#1b1f23}p{margin:0 0 1em}</style>");
        sb.AppendLine("</head><body contenteditable=\"true\">");
        foreach (var p in paragraphs) sb.AppendLine("<p>" + Esc(p) + "</p>");
        sb.AppendLine("</body></html>");
        return sb.ToString();
    }

    public static void WriteDocx(string path, IReadOnlyList<string> paragraphs)
    {
        if (File.Exists(path)) File.Delete(path);
        using var zip = ZipFile.Open(path, ZipArchiveMode.Create);
        Add(zip, "[Content_Types].xml",
            "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?><Types xmlns=\"http://schemas.openxmlformats.org/package/2006/content-types\"><Default Extension=\"rels\" ContentType=\"application/vnd.openxmlformats-package.relationships+xml\"/><Default Extension=\"xml\" ContentType=\"application/xml\"/><Override PartName=\"/word/document.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.wordprocessingml.document.main+xml\"/></Types>");
        Add(zip, "_rels/.rels",
            "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?><Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\"><Relationship Id=\"rId1\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/officeDocument\" Target=\"word/document.xml\"/></Relationships>");
        var body = new StringBuilder();
        foreach (var p in paragraphs)
            body.Append("<w:p><w:r><w:t xml:space=\"preserve\">").Append(Esc(p)).Append("</w:t></w:r></w:p>");
        Add(zip, "word/document.xml",
            "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?><w:document xmlns:w=\"http://schemas.openxmlformats.org/wordprocessingml/2006/main\"><w:body>" + body + "</w:body></w:document>");
    }

    static string Esc(string t) => t.Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;").Replace("\"", "&quot;");

    static void Add(ZipArchive zip, string name, string content)
    {
        var entry = zip.CreateEntry(name, CompressionLevel.Optimal);
        using var stream = entry.Open();
        var bytes = new UTF8Encoding(false).GetBytes(content);
        stream.Write(bytes, 0, bytes.Length);
    }

    /// <summary>Liest Breite und Höhe aus einer JPEG-Datei (SOF-Marker).</summary>
    public static (int Width, int Height) JpegSize(byte[] data)
    {
        var i = 2;
        while (i + 9 < data.Length)
        {
            if (data[i] != 0xFF) { i++; continue; }
            var marker = data[i + 1];
            if (marker is 0xD8 or 0x01 || (marker >= 0xD0 && marker <= 0xD7)) { i += 2; continue; }
            var length = (data[i + 2] << 8) | data[i + 3];
            if (marker is >= 0xC0 and <= 0xCF and not 0xC4 and not 0xC8 and not 0xCC)
                return ((data[i + 7] << 8) | data[i + 8], (data[i + 5] << 8) | data[i + 6]);
            i += 2 + length;
        }
        throw new InvalidDataException("JPEG-Größe nicht lesbar.");
    }

    /// <summary>Baut ein PDF, dessen Seiten je ein JPEG-Bild sind.</summary>
    public static void WriteImagePdf(string path, IReadOnlyList<byte[]> jpegPages, int dpi)
    {
        using var fs = File.Create(path);
        var offsets = new List<long>();
        long Pos() => fs.Position;
        void Raw(string s) { var b = Encoding.ASCII.GetBytes(s); fs.Write(b, 0, b.Length); }
        void Obj(int id, Action body) { offsets.Add(Pos()); Raw($"{id} 0 obj\n"); body(); Raw("\nendobj\n"); }

        Raw("%PDF-1.4\n");
        var n = jpegPages.Count;
        // Objekte: 1 Katalog, 2 Seitenliste, dann je Seite: Seite, Inhalt, Bild
        Obj(1, () => Raw("<< /Type /Catalog /Pages 2 0 R >>"));
        var kids = string.Join(" ", Enumerable.Range(0, n).Select(i => $"{3 + i * 3} 0 R"));
        Obj(2, () => Raw($"<< /Type /Pages /Kids [{kids}] /Count {n} >>"));
        for (var i = 0; i < n; i++)
        {
            var (w, h) = JpegSize(jpegPages[i]);
            var pw = Math.Round(w * 72.0 / dpi, 2).ToString("0.##", System.Globalization.CultureInfo.InvariantCulture);
            var ph = Math.Round(h * 72.0 / dpi, 2).ToString("0.##", System.Globalization.CultureInfo.InvariantCulture);
            var pageId = 3 + i * 3;
            var content = $"q {pw} 0 0 {ph} 0 0 cm /Im0 Do Q";
            Obj(pageId, () => Raw($"<< /Type /Page /Parent 2 0 R /MediaBox [0 0 {pw} {ph}] /Resources << /XObject << /Im0 {pageId + 2} 0 R >> >> /Contents {pageId + 1} 0 R >>"));
            Obj(pageId + 1, () => Raw($"<< /Length {content.Length} >>\nstream\n{content}\nendstream"));
            Obj(pageId + 2, () =>
            {
                Raw($"<< /Type /XObject /Subtype /Image /Width {w} /Height {h} /ColorSpace /DeviceRGB /BitsPerComponent 8 /Filter /DCTDecode /Length {jpegPages[i].Length} >>\nstream\n");
                fs.Write(jpegPages[i], 0, jpegPages[i].Length);
                Raw("\nendstream");
            });
        }
        var xref = Pos();
        Raw($"xref\n0 {offsets.Count + 1}\n0000000000 65535 f \n");
        foreach (var o in offsets) Raw($"{o:D10} 00000 n \n");
        Raw($"trailer\n<< /Size {offsets.Count + 1} /Root 1 0 R >>\nstartxref\n{xref}\n%%EOF\n");
    }
}
