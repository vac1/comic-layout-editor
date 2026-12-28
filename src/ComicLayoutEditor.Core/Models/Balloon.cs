using System.Text.Json.Serialization;

namespace ComicLayoutEditor.Core.Models;

/// <summary>
/// Bocadillo de texto (o cartela) de una página. Es independiente de las viñetas.
/// </summary>
public sealed class Balloon
{
    public Guid Id { get; set; } = Guid.NewGuid();

    /// <summary>
    /// Posición/tamaño del bocadillo como fracciones normalizadas [0,1]
    /// relativas a la página.
    /// </summary>
    public RectD Bounds { get; set; }

    /// <summary>
    /// Orden de apilado entre bocadillos; mayor valor se dibuja por encima.
    /// Todos los bocadillos se dibujan sobre las viñetas.
    /// </summary>
    public int ZIndex { get; set; }

    /// <summary>
    /// Viñeta a la que está anclado: la acompaña al moverla o redimensionarla.
    /// <c>null</c> = libre. El anclaje no afecta al orden de apilado.
    /// </summary>
    public Guid? AnchorPanelId { get; set; }

    public BalloonShape Shape { get; set; } = BalloonShape.Oval;

    public const double DefaultBorderWidth = 1.5;

    /// <summary>
    /// Grosor del borde de una cartela, en píxeles de página; 0 = sin borde.
    /// Las demás formas lo ignoran y usan <see cref="DefaultBorderWidth"/>.
    /// </summary>
    public double BorderWidth { get; set; } = DefaultBorderWidth;

    // ---- Solo onomatopeyas ----------------------------------------------------

    /// <summary>Giro del dibujo en grados (sentido horario). La caja no gira.</summary>
    public double Rotation { get; set; }

    /// <summary>Color de las letras, en formato <c>#RRGGBB</c>.</summary>
    public string FillColor { get; set; } = "#FFD600";

    /// <summary>Color del contorno de las letras, en formato <c>#RRGGBB</c>.</summary>
    public string OutlineColor { get; set; } = "#000000";

    /// <summary>Grosor visible del contorno de las letras, en píxeles de página; 0 = sin contorno.</summary>
    public double OutlineWidth { get; set; } = 4;

    public OnomatopoeiaBackdrop Backdrop { get; set; } = OnomatopoeiaBackdrop.Burst;

    /// <summary>Color del fondo, en formato <c>#RRGGBB</c>.</summary>
    public string BurstColor { get; set; } = "#E53935";

    public LetterEffect Effect { get; set; }

    /// <summary>Relieve 3D bajo las letras, del color del contorno.</summary>
    public bool HasShadow { get; set; }

    /// <summary>Solo lectura de archivos antiguos, que tenían el estallido como sí/no.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public bool? HasBurst
    {
        get => null;
        set
        {
            if (value == false)
            {
                Backdrop = OnomatopoeiaBackdrop.None;
            }
        }
    }

    /// <summary>
    /// Texto plano del bocadillo. Se mantiene como proyección/plano de respaldo de
    /// <see cref="RichText"/> (concatenación de sus fragmentos) y para compatibilidad
    /// con archivos que no tienen formato enriquecido.
    /// </summary>
    public string Text { get; set; } = string.Empty;

    /// <summary>
    /// Texto con formato por fragmentos. <c>null</c> = sin formato (usar <see cref="Text"/>).
    /// Al guardar un bocadillo con formato se escriben ambos: <see cref="Text"/> (plano)
    /// y <see cref="RichText"/>.
    /// </summary>
    public List<TextRun>? RichText { get; set; }

    public string FontFamily { get; set; } = "Segoe UI";

    public double FontSize { get; set; } = 12;

    public TextAlign TextAlign { get; set; } = TextAlign.Center;

    /// <summary>
    /// Punto del "piquito" que apunta hacia el personaje, en fracciones
    /// normalizadas [0,1] relativas a la página. <c>null</c> si el bocadillo no tiene piquito.
    /// </summary>
    public PointD? TailPoint { get; set; }

    /// <summary>
    /// Traslada y escala el bocadillo (y su piquito) como si estuviera dibujado dentro
    /// de un marco que pasa de <paramref name="from"/> a <paramref name="to"/>.
    /// </summary>
    public void FollowFrame(RectD from, RectD to)
    {
        var sx = from.Width > 0 ? to.Width / from.Width : 1;
        var sy = from.Height > 0 ? to.Height / from.Height : 1;
        var b = Bounds;
        Bounds = new RectD(
            to.X + (b.X - from.X) * sx,
            to.Y + (b.Y - from.Y) * sy,
            b.Width * sx,
            b.Height * sy);
        if (TailPoint is { } tail)
        {
            TailPoint = new PointD(to.X + (tail.X - from.X) * sx, to.Y + (tail.Y - from.Y) * sy);
        }
    }

    /// <summary>Copia profunda del bocadillo con un <see cref="Id"/> nuevo.</summary>
    public Balloon Clone() => new()
    {
        Bounds = Bounds,
        ZIndex = ZIndex,
        AnchorPanelId = AnchorPanelId,
        Shape = Shape,
        BorderWidth = BorderWidth,
        Rotation = Rotation,
        FillColor = FillColor,
        OutlineColor = OutlineColor,
        OutlineWidth = OutlineWidth,
        Backdrop = Backdrop,
        Effect = Effect,
        HasShadow = HasShadow,
        BurstColor = BurstColor,
        Text = Text,
        RichText = RichText?.Select(r => r.Clone()).ToList(),
        FontFamily = FontFamily,
        FontSize = FontSize,
        TextAlign = TextAlign,
        TailPoint = TailPoint
    };
}
