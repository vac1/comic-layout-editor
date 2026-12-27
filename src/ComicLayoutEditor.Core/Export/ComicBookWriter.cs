using System.IO.Compression;
using System.Security;
using System.Text;

namespace ComicLayoutEditor.Core.Export;

/// <summary>Página ya rasterizada como JPEG, con sus dimensiones en píxeles.</summary>
public sealed record ComicPageImage(byte[] Jpeg, int Width, int Height);

/// <summary>
/// Empaqueta páginas rasterizadas como CBZ o como EPUB 2 (una imagen por
/// pantalla), el formato que entienden los lectores de tinta antiguos.
/// </summary>
public static class ComicBookWriter
{
    private const string PageCss = "@page { margin: 0; } html, body { margin: 0; padding: 0; height: 100%; }";

    public static void WriteCbz(Stream output, IReadOnlyList<ComicPageImage> pages)
    {
        using var zip = new ZipArchive(output, ZipArchiveMode.Create, leaveOpen: true);
        var digits = Math.Max(3, pages.Count.ToString().Length);
        for (var i = 0; i < pages.Count; i++)
        {
            var name = (i + 1).ToString().PadLeft(digits, '0') + ".jpg";
            AddBytes(zip, name, pages[i].Jpeg);
        }
    }

    public static void WriteEpub(Stream output, IReadOnlyList<ComicPageImage> pages, string title,
        string language = "es")
    {
        if (pages.Count == 0)
        {
            throw new ArgumentException("An EPUB needs at least one page.", nameof(pages));
        }

        using var zip = new ZipArchive(output, ZipArchiveMode.Create, leaveOpen: true);
        var id = $"urn:uuid:{Guid.NewGuid()}";
        var safeTitle = SecurityElement.Escape(title);

        // La especificación exige que "mimetype" sea la primera entrada y sin comprimir.
        AddText(zip, "mimetype", "application/epub+zip", CompressionLevel.NoCompression);
        AddText(zip, "META-INF/container.xml", """
            <?xml version="1.0" encoding="UTF-8"?>
            <container version="1.0" xmlns="urn:oasis:names:tc:opendocument:xmlns:container">
              <rootfiles>
                <rootfile full-path="OEBPS/content.opf" media-type="application/oebps-package+xml"/>
              </rootfiles>
            </container>
            """);

        var manifest = new StringBuilder();
        var spine = new StringBuilder();
        var navPoints = new StringBuilder();
        for (var i = 0; i < pages.Count; i++)
        {
            var n = i + 1;
            var page = pages[i];
            var cover = i == 0 ? "cover-image" : $"img{n}";

            manifest.AppendLine($"""    <item id="{cover}" href="images/page{n}.jpg" media-type="image/jpeg"/>""");
            manifest.AppendLine($"""    <item id="page{n}" href="page{n}.xhtml" media-type="application/xhtml+xml"/>""");
            spine.AppendLine($"""    <itemref idref="page{n}"/>""");
            navPoints.AppendLine($"""
                    <navPoint id="nav{n}" playOrder="{n}">
                      <navLabel><text>{n}</text></navLabel>
                      <content src="page{n}.xhtml"/>
                    </navPoint>
                """);

            AddBytes(zip, $"OEBPS/images/page{n}.jpg", page.Jpeg);
            // El envoltorio SVG escala la imagen a la pantalla conservando la proporción.
            AddText(zip, $"OEBPS/page{n}.xhtml", $"""
                <?xml version="1.0" encoding="UTF-8"?>
                <!DOCTYPE html PUBLIC "-//W3C//DTD XHTML 1.1//EN" "http://www.w3.org/TR/xhtml11/DTD/xhtml11.dtd">
                <html xmlns="http://www.w3.org/1999/xhtml">
                <head>
                  <title>{n}</title>
                  <style type="text/css">{PageCss}</style>
                </head>
                <body>
                  <div>
                    <svg xmlns="http://www.w3.org/2000/svg" xmlns:xlink="http://www.w3.org/1999/xlink" version="1.1"
                         width="100%" height="100%" viewBox="0 0 {page.Width} {page.Height}" preserveAspectRatio="xMidYMid meet">
                      <image width="{page.Width}" height="{page.Height}" xlink:href="images/page{n}.jpg"/>
                    </svg>
                  </div>
                </body>
                </html>
                """);
        }

        AddText(zip, "OEBPS/content.opf", $"""
            <?xml version="1.0" encoding="UTF-8"?>
            <package xmlns="http://www.idpf.org/2007/opf" version="2.0" unique-identifier="bookid">
              <metadata xmlns:dc="http://purl.org/dc/elements/1.1/">
                <dc:identifier id="bookid">{id}</dc:identifier>
                <dc:title>{safeTitle}</dc:title>
                <dc:language>{language}</dc:language>
                <meta name="cover" content="cover-image"/>
              </metadata>
              <manifest>
                <item id="ncx" href="toc.ncx" media-type="application/x-dtbncx+xml"/>
            {manifest}  </manifest>
              <spine toc="ncx">
            {spine}  </spine>
            </package>
            """);
        AddText(zip, "OEBPS/toc.ncx", $"""
            <?xml version="1.0" encoding="UTF-8"?>
            <ncx xmlns="http://www.daisy.org/z3986/2005/ncx/" version="2005-1">
              <head>
                <meta name="dtb:uid" content="{id}"/>
              </head>
              <docTitle><text>{safeTitle}</text></docTitle>
              <navMap>
            {navPoints}  </navMap>
            </ncx>
            """);
    }

    private static void AddText(ZipArchive zip, string name, string text,
        CompressionLevel level = CompressionLevel.Optimal)
    {
        var entry = zip.CreateEntry(name, level);
        using var stream = entry.Open();
        stream.Write(new UTF8Encoding(false).GetBytes(text));
    }

    // Los JPEG ya van comprimidos: volver a comprimirlos no ahorra casi nada.
    private static void AddBytes(ZipArchive zip, string name, byte[] data)
    {
        var entry = zip.CreateEntry(name, CompressionLevel.NoCompression);
        using var stream = entry.Open();
        stream.Write(data);
    }
}
