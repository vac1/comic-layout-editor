using System.IO.Compression;
using System.Text;
using System.Xml.Linq;
using ComicLayoutEditor.Core.Export;

namespace ComicLayoutEditor.Tests;

public class ComicBookWriterTests
{
    private static readonly ComicPageImage[] Pages =
    {
        new(new byte[] { 1, 2, 3 }, 533, 754),
        new(new byte[] { 4, 5, 6 }, 584, 413),
    };

    [Fact]
    public void Cbz_ContainsPagesInReadingOrder()
    {
        using var stream = new MemoryStream();
        ComicBookWriter.WriteCbz(stream, Pages);

        using var zip = new ZipArchive(stream, ZipArchiveMode.Read);
        Assert.Equal(new[] { "001.jpg", "002.jpg" }, zip.Entries.Select(e => e.FullName));
    }

    [Fact]
    public void Epub_StartsWithUncompressedMimetype()
    {
        using var stream = new MemoryStream();
        ComicBookWriter.WriteEpub(stream, Pages, "Prueba");
        var bytes = stream.ToArray();

        // Cabecera local ZIP: método en el byte 8, nombre en el 30 y datos a continuación.
        Assert.Equal(0, BitConverter.ToInt16(bytes, 8));
        Assert.Equal("mimetypeapplication/epub+zip", Encoding.ASCII.GetString(bytes, 30, 28));
    }

    [Fact]
    public void Epub_XmlIsWellFormedAndReferencesExist()
    {
        using var stream = new MemoryStream();
        ComicBookWriter.WriteEpub(stream, Pages, "Tom & <Jerry>");

        using var zip = new ZipArchive(stream, ZipArchiveMode.Read);
        foreach (var entry in zip.Entries.Where(e => e.Name != "mimetype" && !e.Name.EndsWith(".jpg")))
        {
            using var content = entry.Open();
            XDocument.Load(content);
        }

        using var opfStream = zip.GetEntry("OEBPS/content.opf")!.Open();
        var opf = XDocument.Load(opfStream);
        XNamespace ns = "http://www.idpf.org/2007/opf";
        foreach (var item in opf.Descendants(ns + "item"))
        {
            Assert.NotNull(zip.GetEntry("OEBPS/" + item.Attribute("href")!.Value));
        }
        Assert.Equal(2, opf.Descendants(ns + "itemref").Count());
        Assert.Equal("Tom & <Jerry>",
            opf.Descendants(XName.Get("title", "http://purl.org/dc/elements/1.1/")).Single().Value);
    }
}
