namespace ComicLayoutEditor.Core.Models;

/// <summary>
/// Documento completo de historieta: título y páginas.
/// Es la raíz que se serializa a <c>manifest.json</c> dentro del paquete <c>.comicproj</c>.
/// </summary>
public sealed class ComicDocument
{
    /// <summary>
    /// Versión del esquema del manifiesto, para permitir migraciones futuras.
    /// </summary>
    public int SchemaVersion { get; set; } = CurrentSchemaVersion;

    /// <summary>2 = los bocadillos pertenecen a la página, no a la viñeta.</summary>
    public const int CurrentSchemaVersion = 2;

    public string Title { get; set; } = "Untitled";

    public List<Page> Pages { get; set; } = new();

    /// <summary>Crea un documento nuevo con una página A4 vacía.</summary>
    public static ComicDocument CreateNew(string title = "Untitled")
    {
        var doc = new ComicDocument { Title = title };
        doc.Pages.Add(Page.CreateA4());
        return doc;
    }

    /// <summary>
    /// Convierte un documento de esquema 1: mueve los bocadillos de cada viñeta a su
    /// página, pasando sus coordenadas a relativas a la página para que no cambien de
    /// sitio. El orden de apilado respeta el que tenían (por viñeta y luego por lista).
    /// </summary>
    public void UpgradeSchema()
    {
        foreach (var page in Pages)
        {
            var z = page.Balloons.Count == 0 ? 0 : page.Balloons.Max(b => b.ZIndex) + 1;
            foreach (var panel in page.Panels.OrderBy(p => p.ZIndex))
            {
                var frame = panel.Bounds;
                foreach (var balloon in panel.LegacyBalloons ?? new List<Balloon>())
                {
                    // De coordenadas de la viñeta (marco unidad) a coordenadas de página.
                    balloon.FollowFrame(new RectD(0, 0, 1, 1), frame);
                    balloon.ZIndex = z++;
                    page.Balloons.Add(balloon);
                }
                panel.LegacyBalloons = null;
            }
        }
        SchemaVersion = CurrentSchemaVersion;
    }

    /// <summary>Enumera todas las imágenes referenciadas por el documento.</summary>
    public IEnumerable<ImageRef> EnumerateImageRefs()
    {
        foreach (var page in Pages)
        {
            foreach (var panel in page.Panels)
            {
                if (panel.Image is not null)
                {
                    yield return panel.Image;
                }
            }
        }
    }
}
