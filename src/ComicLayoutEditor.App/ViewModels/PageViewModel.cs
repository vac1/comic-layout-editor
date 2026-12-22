using System;
using System.Collections.ObjectModel;
using System.Linq;
using CommunityToolkit.Mvvm.ComponentModel;
using ComicLayoutEditor.App.Infrastructure;
using ComicLayoutEditor.Core.Models;

namespace ComicLayoutEditor.App.ViewModels;

/// <summary>
/// ViewModel de una página. Traduce el tamaño en milímetros a píxeles de escala
/// base para el lienzo y mantiene las colecciones observables de viñetas y bocadillos.
/// </summary>
public sealed class PageViewModel : ObservableObject
{
    /// <summary>Píxeles por milímetro a escala base (96 dpi). El zoom se aplica aparte.</summary>
    public const double BasePxPerMm = 96.0 / 25.4;

    private readonly Page _model;

    public PageViewModel(Page model, AssetStore assets)
    {
        _model = model;
        Assets = assets;
        foreach (var panel in model.Panels)
        {
            Panels.Add(new PanelViewModel(panel, this));
        }
        foreach (var balloon in model.Balloons)
        {
            Balloons.Add(new BalloonViewModel(balloon, this));
        }
    }

    public Page Model => _model;

    private int _number;

    /// <summary>Posición de la página en el documento, empezando en 1.</summary>
    public int Number
    {
        get => _number;
        set => SetProperty(ref _number, value);
    }

    /// <summary>Almacén de imágenes del proyecto, compartido por las viñetas.</summary>
    public AssetStore Assets { get; }

    public double PageWidthPx => _model.SizeMm.Width * BasePxPerMm;
    public double PageHeightPx => _model.SizeMm.Height * BasePxPerMm;

    public SizeD SizeMm => _model.SizeMm;

    /// <summary><c>true</c> si la página es más ancha que alta (horizontal).</summary>
    public bool IsLandscape => _model.SizeMm.Width > _model.SizeMm.Height;

    /// <summary>Cambia el tamaño de la página y reajusta la geometría de su contenido.</summary>
    public void SetSizeMm(SizeD size)
    {
        _model.SizeMm = size;
        RefreshGeometry();
    }

    /// <summary>Notifica el cambio de dimensiones y recalcula viñetas y bocadillos.</summary>
    public void RefreshGeometry()
    {
        OnPropertyChanged(nameof(PageWidthPx));
        OnPropertyChanged(nameof(PageHeightPx));
        OnPropertyChanged(nameof(SizeMm));
        OnPropertyChanged(nameof(IsLandscape));
        foreach (var panel in Panels)
        {
            panel.RefreshFromModel();
        }
        foreach (var balloon in Balloons)
        {
            balloon.RecomputeFromModel();
        }
    }

    public ObservableCollection<PanelViewModel> Panels { get; } = new();

    /// <summary>Añade la viñeta a la colección de la VM y al modelo subyacente.</summary>
    public void AddPanel(PanelViewModel panel)
    {
        if (!Panels.Contains(panel))
        {
            Panels.Add(panel);
        }
        if (!_model.Panels.Contains(panel.Model))
        {
            _model.Panels.Add(panel.Model);
        }
    }

    public void RemovePanel(PanelViewModel panel)
    {
        Panels.Remove(panel);
        _model.Panels.Remove(panel.Model);
    }

    public ObservableCollection<BalloonViewModel> Balloons { get; } = new();

    public void AddBalloon(BalloonViewModel balloon)
    {
        if (!Balloons.Contains(balloon))
        {
            Balloons.Add(balloon);
        }
        if (!_model.Balloons.Contains(balloon.Model))
        {
            _model.Balloons.Add(balloon.Model);
        }
    }

    /// <summary>Hace que los bocadillos anclados a una viñeta la sigan.</summary>
    public void MoveAnchoredBalloons(Guid panelId, RectD from, RectD to)
    {
        foreach (var balloon in Balloons.Where(b => b.Model.AnchorPanelId == panelId))
        {
            balloon.Model.FollowFrame(from, to);
            balloon.RecomputeFromModel();
        }
    }

    /// <summary><c>true</c> si el bocadillo está anclado a una viñeta que sigue en la página.</summary>
    public bool IsAnchored(Balloon balloon) => _model.Panels.Any(p => p.Id == balloon.AnchorPanelId);

    public void RemoveBalloon(BalloonViewModel balloon)
    {
        Balloons.Remove(balloon);
        _model.Balloons.Remove(balloon.Model);
    }
}
