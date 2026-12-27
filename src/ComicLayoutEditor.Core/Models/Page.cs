namespace ComicLayoutEditor.Core.Models;

/// <summary>
/// Página del documento. Por defecto A4 en milímetros.
/// </summary>
public sealed class Page
{
    /// <summary>Ancho A4 en milímetros.</summary>
    public const double A4WidthMm = 210;

    /// <summary>Alto A4 en milímetros.</summary>
    public const double A4HeightMm = 297;

    /// <summary>
    /// Ancho en mm del formato para lector de tinta de 6". Tiene la proporción de la
    /// pantalla útil, así que la letra por defecto sigue siendo legible.
    /// </summary>
    public const double EReaderWidthMm = 115;

    /// <summary>Alto en mm del formato para lector de tinta.</summary>
    public const double EReaderHeightMm = 149;

    public static SizeD A4Size => new(A4WidthMm, A4HeightMm);

    public static SizeD EReaderSize => new(EReaderWidthMm, EReaderHeightMm);

    /// <summary>Devuelve el formato vertical <paramref name="portrait"/> con la orientación pedida.</summary>
    public static SizeD Oriented(SizeD portrait, bool landscape)
        => landscape ? new SizeD(portrait.Height, portrait.Width) : portrait;

    public Guid Id { get; set; } = Guid.NewGuid();

    /// <summary>Tamaño de la página en milímetros (por defecto A4 vertical).</summary>
    public SizeD SizeMm { get; set; } = new(A4WidthMm, A4HeightMm);

    public List<Panel> Panels { get; set; } = new();

    /// <summary>Bocadillos y cartelas de la página.</summary>
    public List<Balloon> Balloons { get; set; } = new();

    /// <summary>Crea una página A4 vacía. <paramref name="landscape"/> la pone horizontal.</summary>
    public static Page CreateA4(bool landscape = false) => new()
    {
        SizeMm = landscape ? new SizeD(A4HeightMm, A4WidthMm) : new SizeD(A4WidthMm, A4HeightMm)
    };

    /// <summary>
    /// Viñeta sobre la que está <paramref name="area"/>: la superior que contiene su
    /// centro o, si ninguna lo contiene, la que más solapa. <c>null</c> si no toca ninguna.
    /// </summary>
    public Panel? PanelUnder(RectD area)
    {
        var x = area.X + area.Width / 2;
        var y = area.Y + area.Height / 2;
        var topFirst = Panels.OrderByDescending(p => p.ZIndex).ToList();

        return topFirst.FirstOrDefault(p => x >= p.Bounds.X && x <= p.Bounds.Right
                                            && y >= p.Bounds.Y && y <= p.Bounds.Bottom)
               ?? topFirst.Where(p => Overlap(p.Bounds, area) > 0)
                   .OrderByDescending(p => Overlap(p.Bounds, area))
                   .FirstOrDefault();
    }

    /// <summary>Viñeta a la que anclar: la de debajo o, si no toca ninguna, la más cercana.</summary>
    public Panel? PanelToAnchor(RectD area)
    {
        var x = area.X + area.Width / 2;
        var y = area.Y + area.Height / 2;
        return PanelUnder(area) ?? Panels.OrderBy(p => Distance(p.Bounds, x, y)).FirstOrDefault();
    }

    private static double Overlap(RectD a, RectD b)
        => Math.Max(0, Math.Min(a.Right, b.Right) - Math.Max(a.X, b.X))
           * Math.Max(0, Math.Min(a.Bottom, b.Bottom) - Math.Max(a.Y, b.Y));

    /// <summary>Distancia en mm del punto (fracciones de página) al rectángulo.</summary>
    private double Distance(RectD r, double x, double y)
    {
        var dx = Math.Max(0, Math.Max(r.X - x, x - r.Right)) * SizeMm.Width;
        var dy = Math.Max(0, Math.Max(r.Y - y, y - r.Bottom)) * SizeMm.Height;
        return Math.Sqrt(dx * dx + dy * dy);
    }

    /// <summary>Copia profunda de la página (viñetas y bocadillos incluidos) con un <see cref="Id"/> nuevo.</summary>
    public Page Clone()
    {
        var copy = new Page { SizeMm = SizeMm };
        var newIds = new Dictionary<Guid, Guid>();
        foreach (var panel in Panels)
        {
            var clone = panel.Clone();
            newIds[panel.Id] = clone.Id;
            copy.Panels.Add(clone);
        }
        foreach (var balloon in Balloons)
        {
            var clone = balloon.Clone();
            // El anclaje debe apuntar a la viñeta copiada, no a la original.
            clone.AnchorPanelId = balloon.AnchorPanelId is { } id && newIds.TryGetValue(id, out var newId)
                ? newId
                : null;
            copy.Balloons.Add(clone);
        }
        return copy;
    }
}
