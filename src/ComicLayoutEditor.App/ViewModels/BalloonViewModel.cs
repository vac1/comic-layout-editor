using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using ComicLayoutEditor.App.Infrastructure;
using ComicLayoutEditor.Core.Models;

namespace ComicLayoutEditor.App.ViewModels;

/// <summary>
/// ViewModel de un bocadillo. Posición/tamaño en píxeles de la página (escala base);
/// sincroniza al modelo como fracciones normalizadas [0,1] de la página.
/// </summary>
public partial class BalloonViewModel : ObservableObject
{
    private readonly Balloon _model;
    private readonly PageViewModel _page;
    private bool _suppressSync;

    public BalloonViewModel(Balloon model, PageViewModel page)
    {
        _model = model;
        _page = page;
        _zIndex = model.ZIndex;
        RecomputeFromModel();
    }

    public Balloon Model => _model;
    public PageViewModel Page => _page;
    public Guid Id => _model.Id;

    [ObservableProperty]
    private double _left;

    [ObservableProperty]
    private double _top;

    [ObservableProperty]
    private double _width;

    [ObservableProperty]
    private double _height;

    [ObservableProperty]
    private int _zIndex;

    partial void OnZIndexChanged(int value) => _model.ZIndex = value;

    [ObservableProperty]
    private bool _isSelected;

    partial void OnIsSelectedChanged(bool value) => OnPropertyChanged(nameof(ShowTailHandle));

    [ObservableProperty]
    private bool _isEditing;

    partial void OnIsEditingChanged(bool value) => OnPropertyChanged(nameof(ShowTailHandle));

    partial void OnLeftChanged(double value) { SyncBounds(); RaiseGeometry(); }
    partial void OnTopChanged(double value) { SyncBounds(); RaiseGeometry(); }
    partial void OnWidthChanged(double value) { SyncBounds(); RaiseGeometry(); }
    partial void OnHeightChanged(double value) { SyncBounds(); RaiseGeometry(); }

    // ---- Texto y estilo -------------------------------------------------------

    public string Text
    {
        get => _model.Text;
        set { if (_model.Text != value) { _model.Text = value; OnPropertyChanged(); } }
    }

    /// <summary>
    /// Fragmentos de texto con formato. Si el modelo no tiene formato enriquecido,
    /// devuelve un único fragmento sin formato con el texto plano.
    /// </summary>
    public IReadOnlyList<TextRun> Runs =>
        _model.RichText is { Count: > 0 } rich
            ? rich
            : new List<TextRun> { new() { Text = _model.Text } };

    /// <summary>Sustituye el contenido con formato y actualiza el texto plano derivado.</summary>
    public void SetRichText(IReadOnlyList<TextRun> runs)
    {
        var list = runs.Select(r => r.Clone()).ToList();
        _model.RichText = list.Count > 0 ? list : null;
        _model.Text = RichTextIo.ToPlainText(list);
        OnPropertyChanged(nameof(Runs));
        OnPropertyChanged(nameof(Text));
        RaiseArt();
    }

    public BalloonShape Shape
    {
        get => _model.Shape;
        set { if (_model.Shape != value) { _model.Shape = value; OnPropertyChanged(); OnPropertyChanged(nameof(SupportsTail)); OnPropertyChanged(nameof(IsCaption)); OnPropertyChanged(nameof(BorderWidth)); OnPropertyChanged(nameof(IsOnomatopoeia)); OnPropertyChanged(nameof(IsSpeech)); RaiseGeometry(); } }
    }

    public bool IsCaption => _model.Shape == BalloonShape.Caption;

    /// <summary>Grosor del borde que se dibuja; solo las cartelas pueden cambiarlo.</summary>
    public double BorderWidth
    {
        get => IsCaption ? _model.BorderWidth : Balloon.DefaultBorderWidth;
        set { if (IsCaption && _model.BorderWidth != value) { _model.BorderWidth = value; OnPropertyChanged(); } }
    }

    // ---- Onomatopeya ----------------------------------------------------------

    public bool IsOnomatopoeia => _model.Shape == BalloonShape.Onomatopoeia;

    /// <summary>Bocadillo o cartela: texto normal dentro de una silueta.</summary>
    public bool IsSpeech => !IsOnomatopoeia;

    public double Rotation
    {
        get => _model.Rotation;
        set { if (_model.Rotation != value) { _model.Rotation = value; OnPropertyChanged(); } }
    }

    public string FillColor
    {
        get => _model.FillColor;
        set { if (_model.FillColor != value) { _model.FillColor = value; OnPropertyChanged(); } }
    }

    public string OutlineColor
    {
        get => _model.OutlineColor;
        set { if (_model.OutlineColor != value) { _model.OutlineColor = value; OnPropertyChanged(); } }
    }

    public double OutlineWidth
    {
        get => _model.OutlineWidth;
        set { if (_model.OutlineWidth != value) { _model.OutlineWidth = value; OnPropertyChanged(); OnPropertyChanged(nameof(OutlineStroke)); } }
    }

    /// <summary>El trazo va centrado y las letras tapan la mitad interior: el doble del visible.</summary>
    public double OutlineStroke => _model.OutlineWidth * 2;

    public OnomatopoeiaBackdrop Backdrop
    {
        get => _model.Backdrop;
        set { if (_model.Backdrop != value) { _model.Backdrop = value; OnPropertyChanged(); RaiseArt(); } }
    }

    public LetterEffect Effect
    {
        get => _model.Effect;
        set { if (_model.Effect != value) { _model.Effect = value; OnPropertyChanged(); RaiseArt(); } }
    }

    public bool HasShadow
    {
        get => _model.HasShadow;
        set { if (_model.HasShadow != value) { _model.HasShadow = value; OnPropertyChanged(); RaiseArt(); } }
    }

    public string BurstColor
    {
        get => _model.BurstColor;
        set { if (_model.BurstColor != value) { _model.BurstColor = value; OnPropertyChanged(); } }
    }

    public Geometry WordGeometry => IsOnomatopoeia
        ? BalloonGeometry.BuildWord(_model.Text, _model.FontFamily, Width, Height, _model.Backdrop, _model.Effect)
        : Geometry.Empty;

    public Geometry ShadowGeometry => IsOnomatopoeia && _model.HasShadow
        ? BalloonGeometry.BuildShadow(WordGeometry, Width, Height)
        : Geometry.Empty;

    public Geometry BackdropGeometry => IsOnomatopoeia
        ? BalloonGeometry.BuildBackdrop(_model.Backdrop, Width, Height)
        : Geometry.Empty;

    /// <summary>Aplica el aspecto de otro bocadillo (estilos preparados y su deshacer).</summary>
    public void CopyArtStyle(Balloon source)
    {
        FontFamily = source.FontFamily;
        FillColor = source.FillColor;
        OutlineColor = source.OutlineColor;
        OutlineWidth = source.OutlineWidth;
        Backdrop = source.Backdrop;
        BurstColor = source.BurstColor;
        Effect = source.Effect;
        HasShadow = source.HasShadow;
        Rotation = source.Rotation;
    }

    private void RaiseArt()
    {
        OnPropertyChanged(nameof(WordGeometry));
        OnPropertyChanged(nameof(ShadowGeometry));
        OnPropertyChanged(nameof(BackdropGeometry));
    }

    public string FontFamily
    {
        get => _model.FontFamily;
        set
        {
            if (!string.IsNullOrWhiteSpace(value) && _model.FontFamily != value)
            {
                _model.FontFamily = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(FontFamilyValue));
                RaiseArt();
            }
        }
    }

    public double FontSize
    {
        get => _model.FontSize;
        set { if (Math.Abs(_model.FontSize - value) > 0.01) { _model.FontSize = value; OnPropertyChanged(); } }
    }

    public TextAlign TextAlign
    {
        get => _model.TextAlign;
        set { if (_model.TextAlign != value) { _model.TextAlign = value; OnPropertyChanged(); OnPropertyChanged(nameof(TextAlignmentValue)); } }
    }

    public FontFamily FontFamilyValue => new(_model.FontFamily);

    public TextAlignment TextAlignmentValue => _model.TextAlign switch
    {
        Core.Models.TextAlign.Left => TextAlignment.Left,
        Core.Models.TextAlign.Right => TextAlignment.Right,
        Core.Models.TextAlign.Justify => TextAlignment.Justify,
        _ => TextAlignment.Center
    };

    // ---- Piquito --------------------------------------------------------------

    /// <summary>Formas que admiten piquito (todas salvo cartela, grito y onomatopeya).</summary>
    public bool SupportsTail => _model.Shape is not (BalloonShape.Caption or BalloonShape.Shout or BalloonShape.Onomatopoeia);

    /// <summary>El tirador del piquito solo aparece si hay un piquito que mover.</summary>
    public bool ShowTailHandle => IsSelected && !IsEditing && SupportsTail && HasTail;

    /// <summary>
    /// Indica si el bocadillo tiene piquito. Al activarlo se coloca uno por defecto
    /// bajo el centro inferior; al desactivarlo se elimina.
    /// </summary>
    public bool HasTail
    {
        get => _model.TailPoint.HasValue;
        set
        {
            if (value == HasTail)
            {
                return;
            }
            if (value)
            {
                SetTailLocal(new Point(Width / 2, Height + 24));
            }
            else
            {
                SetTail(null);
            }
        }
    }

    /// <summary>Punto del piquito en coordenadas locales del bocadillo (px), o <c>null</c>.</summary>
    public Point? TailLocal => _model.TailPoint is { } t
        ? new Point(t.X * _page.PageWidthPx - Left, t.Y * _page.PageHeightPx - Top)
        : null;

    /// <summary>
    /// Posición del tirador en píxeles de página: la punta del piquito, retenida dentro
    /// de la página para que siempre se pueda agarrar.
    /// </summary>
    public double TailHandleX => ClampToPage(Left + (TailLocal?.X ?? Width / 2), _page.PageWidthPx);
    public double TailHandleY => ClampToPage(Top + (TailLocal?.Y ?? Height + 20), _page.PageHeightPx);

    private static double ClampToPage(double value, double size) => Math.Clamp(value, 6, Math.Max(6, size - 6));

    /// <summary>Fija el piquito a partir de un punto en coordenadas locales del bocadillo.</summary>
    public void SetTailLocal(Point local)
    {
        var pageX = (local.X + Left) / _page.PageWidthPx;
        var pageY = (local.Y + Top) / _page.PageHeightPx;
        _model.TailPoint = new PointD(pageX, pageY);
        RaiseTail();
    }

    public void SetTail(PointD? tail)
    {
        _model.TailPoint = tail;
        RaiseTail();
    }

    // ---- Geometría ------------------------------------------------------------

    /// <summary>Cuerpo puro (sin piquito), usado como área de arrastre para mover.</summary>
    public Geometry BodyGeometry => BalloonGeometry.BuildBody(_model.Shape, Width, Height);

    /// <summary>Silueta visible: cuerpo con el piquito fundido en un solo contorno.</summary>
    public Geometry OutlineGeometry => BalloonGeometry.BuildOutline(_model.Shape, Width, Height, TailLocal);

    /// <summary>Globos del bocadillo de pensamiento (figuras aparte), o <c>null</c>.</summary>
    public Geometry? ThoughtBubblesGeometry => BalloonGeometry.BuildThoughtBubbles(_model.Shape, Width, Height, TailLocal);

    // ---- Conversión px <-> normalizado ---------------------------------------

    public RectD PixelRect => new(Left, Top, Width, Height);

    public void SetPixelRect(RectD rect)
    {
        Left = rect.X;
        Top = rect.Y;
        Width = rect.Width;
        Height = rect.Height;
    }

    /// <summary>Recalcula los píxeles desde el modelo (p. ej. al cambiar el tamaño de la página).</summary>
    public void RecomputeFromModel()
    {
        _suppressSync = true;
        Left = _model.Bounds.X * _page.PageWidthPx;
        Top = _model.Bounds.Y * _page.PageHeightPx;
        Width = _model.Bounds.Width * _page.PageWidthPx;
        Height = _model.Bounds.Height * _page.PageHeightPx;
        _suppressSync = false;
        RaiseGeometry();
    }

    private void SyncBounds()
    {
        if (_suppressSync)
        {
            return;
        }
        _model.Bounds = new RectD(
            Left / _page.PageWidthPx,
            Top / _page.PageHeightPx,
            Width / _page.PageWidthPx,
            Height / _page.PageHeightPx);
    }

    private void RaiseGeometry()
    {
        OnPropertyChanged(nameof(BodyGeometry));
        RaiseArt();
        RaiseTail();
    }

    private void RaiseTail()
    {
        OnPropertyChanged(nameof(HasTail));
        OnPropertyChanged(nameof(ShowTailHandle));
        OnPropertyChanged(nameof(TailLocal));
        OnPropertyChanged(nameof(OutlineGeometry));
        OnPropertyChanged(nameof(ThoughtBubblesGeometry));
        OnPropertyChanged(nameof(TailHandleX));
        OnPropertyChanged(nameof(TailHandleY));
    }
}
