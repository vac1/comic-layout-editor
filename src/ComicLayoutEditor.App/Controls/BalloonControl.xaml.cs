using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using ComicLayoutEditor.App.Infrastructure;
using ComicLayoutEditor.App.ViewModels;
using ComicLayoutEditor.Core.Models;

namespace ComicLayoutEditor.App.Controls;

/// <summary>
/// Control visual de un bocadillo: forma con piquito, edición de texto con formato
/// (negrita/cursiva/subrayado, fuente, tamaño y color por fragmento) y tiradores
/// para mover y redimensionar (el tirador del piquito está en
/// <see cref="PageCanvasControl"/>).
/// </summary>
public partial class BalloonControl : UserControl
{
    private const double MinBalloonSize = 20;

    private static readonly double[] FontSizes =
        { 8, 9, 10, 11, 12, 14, 16, 18, 20, 24, 28, 32, 36, 48, 72 };

    private static readonly SolidColorBrush[] ColorSwatches =
    {
        Brushes.Black,
        (SolidColorBrush)new BrushConverter().ConvertFromString("#E53935")!, // rojo
        (SolidColorBrush)new BrushConverter().ConvertFromString("#1E88E5")!, // azul
        (SolidColorBrush)new BrushConverter().ConvertFromString("#43A047")!, // verde
        (SolidColorBrush)new BrushConverter().ConvertFromString("#FB8C00")!, // naranja
        (SolidColorBrush)new BrushConverter().ConvertFromString("#8E24AA")!, // morado
        Brushes.White
    };

    private List<TextRun> _editStartRuns = new();
    private BalloonViewModel? _hooked;
    private bool _syncingToolbar;

    // Contenedores cuyo Z se ha elevado durante la edición (para restaurarlos al
    // terminar). Un valor muy alto asegura que quede por encima de los demás bocadillos.
    private readonly List<UIElement> _raisedForEditing = new();
    private const int EditingZIndex = 100_000;

    /// <summary>
    /// VM al que estamos suscritos para confirmar la edición antes de guardar
    /// (solo mientras este bocadillo está en edición). Ver <see cref="BeginEdit"/>.
    /// </summary>
    private MainWindowViewModel? _commitHookedEditor;

    /// <summary>
    /// <c>true</c> entre <see cref="BeginEdit"/> y el volcado al modelo. Permite
    /// que <see cref="CommitEdit"/> vuelque una sola vez por sesión y solo si de
    /// verdad se inició una edición en este control.
    /// </summary>
    private bool _editSessionActive;

    public BalloonControl()
    {
        InitializeComponent();
        SizeCombo.ItemsSource = FontSizes;
        ColorCombo.ItemsSource = ColorSwatches;

        Loaded += (_, _) => { HookViewModel(); RebuildDocument(); };
        DataContextChanged += (_, _) => { HookViewModel(); RebuildDocument(); };
        Unloaded += (_, _) => { UnhookViewModel(); DetachCommitHook(); RestoreZOrderAfterEditing(); };
    }

    private BalloonViewModel? Balloon => DataContext as BalloonViewModel;

    private MainWindowViewModel? Editor =>
        Window.GetWindow(this)?.DataContext as MainWindowViewModel;

    // ---- Sincronización del documento con el modelo ---------------------------

    private void HookViewModel()
    {
        if (ReferenceEquals(_hooked, Balloon))
        {
            return;
        }
        UnhookViewModel();
        _hooked = Balloon;
        if (_hooked is not null)
        {
            _hooked.PropertyChanged += OnBalloonPropertyChanged;
        }
    }

    private void UnhookViewModel()
    {
        if (_hooked is not null)
        {
            _hooked.PropertyChanged -= OnBalloonPropertyChanged;
            _hooked = null;
        }
    }

    private void OnBalloonPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(BalloonViewModel.IsEditing))
        {
            if (Balloon is { IsEditing: true })
            {
                // Al entrar en edición, elevar este bocadillo sobre los demás para
                // que no tapen su barra de formato.
                RaiseAboveSiblingsForEditing();
                if (Balloon.IsOnomatopoeia)
                {
                    // Solo texto: la barra de formato por fragmentos no le aplica.
                    FormatBar.Visibility = Visibility.Collapsed;
                    WordEditor.Visibility = Visibility.Visible;
                }
                else
                {
                    FormatBar.Visibility = Visibility.Visible;
                    PlaceFormatBar();
                }
            }
            else
            {
                // La edición puede terminar por muchas vías: Enter/Escape, perder el
                // foco, guardar, o —clave— un cambio de selección en el VM
                // (SelectBalloon/ClearBalloonSelection ponen IsEditing=false
                // directamente). En TODAS hay que volcar el texto vivo al modelo.
                RestoreZOrderAfterEditing();
                CommitEdit();
            }
            return;
        }

        if (e.PropertyName is nameof(BalloonViewModel.Runs)
            or nameof(BalloonViewModel.FontFamily)
            or nameof(BalloonViewModel.FontFamilyValue)
            or nameof(BalloonViewModel.FontSize)
            or nameof(BalloonViewModel.TextAlign)
            or nameof(BalloonViewModel.TextAlignmentValue))
        {
            RebuildDocument();
        }
    }

    /// <summary>Reconstruye el documento del editor desde los fragmentos del bocadillo.</summary>
    private void RebuildDocument()
    {
        if (Balloon is null || TextEditor is null || Balloon.IsEditing)
        {
            return; // durante la edición manda el documento en vivo
        }
        TextEditor.Document = RichTextIo.ToDocument(
            Balloon.Runs, Balloon.Model.FontFamily, Balloon.Model.FontSize, Balloon.TextAlignmentValue);
    }

    // ---- Selección y edición --------------------------------------------------

    private void BalloonControl_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (Balloon is null || Editor is null || Balloon.IsEditing)
        {
            return;
        }

        Editor.SelectBalloon(Balloon);

        if (e.ClickCount == 2)
        {
            BeginEdit();
            e.Handled = true;
        }
    }

    private void BeginEdit()
    {
        if (Balloon is null)
        {
            return;
        }

        _editStartRuns = Balloon.Runs.Select(r => r.Clone()).ToList();
        _editSessionActive = true;

        // Mientras se edita, escuchar la petición de "volcar edición pendiente"
        // que lanza el VM justo antes de guardar. Cubre el caso de un Ctrl+S en
        // mitad de la edición sin haber cambiado la selección (IsEditing seguiría
        // en true, así que la transición no lo dispararía por sí sola).
        _commitHookedEditor = Editor;
        if (_commitHookedEditor is not null)
        {
            _commitHookedEditor.CommitPendingEditsRequested += OnCommitPendingEditsRequested;
        }

        var isWord = Balloon.IsOnomatopoeia;
        if (isWord)
        {
            WordEditor.Text = Balloon.Text;
        }
        Balloon.IsEditing = true;

        Dispatcher.BeginInvoke(DispatcherPriority.Input, new Action(() =>
        {
            if (isWord)
            {
                WordEditor.Focus();
                WordEditor.SelectAll();
            }
            else
            {
                TextEditor.Focus();
                TextEditor.SelectAll();
            }
        }));
    }

    private void OnCommitPendingEditsRequested(object? sender, EventArgs e) => EndEdit();

    private void DetachCommitHook()
    {
        if (_commitHookedEditor is not null)
        {
            _commitHookedEditor.CommitPendingEditsRequested -= OnCommitPendingEditsRequested;
            _commitHookedEditor = null;
        }
    }

    /// <summary>
    /// Solicita terminar la edición. Solo baja <see cref="BalloonViewModel.IsEditing"/>;
    /// el volcado real ocurre en <see cref="CommitEdit"/> al observar la transición
    /// a <c>false</c> (así un único camino sirve para teclado, foco, guardado y
    /// cambios de selección hechos desde el VM).
    /// </summary>
    private void EndEdit()
    {
        if (Balloon is { IsEditing: true })
        {
            Balloon.IsEditing = false;
        }
    }

    /// <summary>
    /// Vuelca el documento vivo del editor al modelo del bocadillo. Idempotente:
    /// actúa una sola vez por sesión de edición (guardado por <see cref="_editSessionActive"/>).
    /// </summary>
    private void CommitEdit()
    {
        if (!_editSessionActive || Balloon is null || TextEditor is null)
        {
            return;
        }
        _editSessionActive = false;
        DetachCommitHook();

        var runs = Balloon.IsOnomatopoeia
            ? new List<TextRun> { new() { Text = WordEditor.Text } }
            : RichTextIo.FromDocument(TextEditor.Document, Balloon.Model.FontFamily, Balloon.Model.FontSize);
        WordEditor.Visibility = Visibility.Collapsed;
        Balloon.SetRichText(runs); // dispara RebuildDocument vía PropertyChanged(Runs)
        Editor?.CommitBalloonRichText(Balloon, _editStartRuns);
    }

    private void TextBox_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape || (e.Key == Key.Enter && (Keyboard.Modifiers & (ModifierKeys.Shift | ModifierKeys.Control)) == 0))
        {
            EndEdit();
            Keyboard.ClearFocus();
            e.Handled = true;
        }
    }

    private void TextBox_LostKeyboardFocus(object sender, KeyboardFocusChangedEventArgs e)
    {
        // No terminar la edición si el foco pasa a la barra de formato de este bocadillo.
        if (e.NewFocus is DependencyObject next && IsInThisControl(next))
        {
            return;
        }
        EndEdit();
    }

    private bool IsInThisControl(DependencyObject node)
    {
        for (DependencyObject? cur = node; cur is not null; cur = VisualTreeHelper.GetParent(cur))
        {
            if (ReferenceEquals(cur, this))
            {
                return true;
            }
        }
        return false;
    }

    // ---- Elevación de Z durante la edición ------------------------------------

    /// <summary>
    /// Eleva el contenedor de este bocadillo sobre los demás de la página, para que
    /// la barra de formato, que sobresale de su caja, no quede tapada. Se restaura en
    /// <see cref="RestoreZOrderAfterEditing"/>.
    /// </summary>
    private void RaiseAboveSiblingsForEditing()
    {
        RestoreZOrderAfterEditing(); // idempotente: parte de un estado limpio

        if (FindAncestor<ContentPresenter>(VisualTreeHelper.GetParent(this)) is { } host)
        {
            // Un valor local vence al Setter de estilo (Panel.ZIndex="{Binding ZIndex}").
            host.SetValue(System.Windows.Controls.Panel.ZIndexProperty, EditingZIndex);
            _raisedForEditing.Add(host);
        }
    }

    /// <summary>Devuelve los contenedores elevados a su Z normal (el del binding).</summary>
    private void RestoreZOrderAfterEditing()
    {
        foreach (var element in _raisedForEditing)
        {
            // Quitar el valor local deja actuar de nuevo al Setter de estilo.
            element.ClearValue(System.Windows.Controls.Panel.ZIndexProperty);
        }
        _raisedForEditing.Clear();
    }

    private static T? FindAncestor<T>(DependencyObject? start) where T : DependencyObject
    {
        for (DependencyObject? cur = start; cur is not null; cur = VisualTreeHelper.GetParent(cur))
        {
            if (cur is T match)
            {
                return match;
            }
        }
        return null;
    }

    // ---- Barra de formato -----------------------------------------------------

    /// <summary>
    /// Coloca la barra de formato encima del bocadillo o, si ahí no cabe, debajo, sin
    /// que se salga de la página (que recorta todo lo que sobresale).
    /// </summary>
    private void PlaceFormatBar()
    {
        if (Balloon is not { } balloon)
        {
            return;
        }

        const double gap = 4;
        FormatBar.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        var bar = FormatBar.DesiredSize;
        var page = balloon.Page;

        var top = -(bar.Height + gap);
        if (balloon.Top + top < 0)
        {
            var below = balloon.Height + gap;
            // Si tampoco cabe debajo (bocadillo casi tan alto como la página), dentro.
            top = balloon.Top + below + bar.Height <= page.PageHeightPx ? below : gap - balloon.Top;
        }

        var left = Math.Max(-balloon.Left, Math.Min(0, page.PageWidthPx - balloon.Left - bar.Width));

        Canvas.SetTop(FormatBar, top);
        Canvas.SetLeft(FormatBar, left);
    }

    private void TextEditor_SelectionChanged(object sender, RoutedEventArgs e)
    {
        if (Balloon is null || !Balloon.IsEditing || _syncingToolbar)
        {
            return;
        }

        _syncingToolbar = true;
        try
        {
            var sel = TextEditor.Selection;

            BoldBtn.IsChecked = sel.GetPropertyValue(TextElement.FontWeightProperty) is FontWeight fw
                                && fw.ToOpenTypeWeight() >= FontWeights.Bold.ToOpenTypeWeight();
            ItalicBtn.IsChecked = sel.GetPropertyValue(TextElement.FontStyleProperty) is FontStyle fs
                                  && fs == FontStyles.Italic;
            UnderlineBtn.IsChecked = sel.GetPropertyValue(Inline.TextDecorationsProperty) is TextDecorationCollection dec
                                     && dec.Any(d => d.Location == TextDecorationLocation.Underline);

            FontCombo.SelectedItem = sel.GetPropertyValue(TextElement.FontFamilyProperty) is FontFamily ff
                ? ff.Source
                : null;
            SizeCombo.SelectedItem = sel.GetPropertyValue(TextElement.FontSizeProperty) is double sz
                ? FontSizes.FirstOrDefault(s => Math.Abs(s - sz) < 0.01)
                : null;
            ColorCombo.SelectedItem = sel.GetPropertyValue(TextElement.ForegroundProperty) is SolidColorBrush b
                ? ColorSwatches.FirstOrDefault(sw => sw.Color == b.Color)
                : null;
        }
        finally
        {
            _syncingToolbar = false;
        }
    }

    private void FontCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_syncingToolbar || Balloon is null || !Balloon.IsEditing)
        {
            return;
        }
        if (FontCombo.SelectedItem is string family)
        {
            ApplyToSelection(TextElement.FontFamilyProperty, new FontFamily(family));
            if (Editor is not null)
            {
                Editor.LastFontFamily = family;
            }
        }
    }

    private void SizeCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_syncingToolbar || Balloon is null || !Balloon.IsEditing)
        {
            return;
        }
        if (SizeCombo.SelectedItem is double size)
        {
            ApplyToSelection(TextElement.FontSizeProperty, size);
            if (Editor is not null)
            {
                Editor.LastFontSize = size;
            }
        }
    }

    private void ColorCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_syncingToolbar || Balloon is null || !Balloon.IsEditing)
        {
            return;
        }
        if (ColorCombo.SelectedItem is SolidColorBrush brush)
        {
            ApplyToSelection(TextElement.ForegroundProperty, brush);
        }
    }

    private void ApplyToSelection(DependencyProperty property, object value)
    {
        TextEditor.Selection.ApplyPropertyValue(property, value);
        TextEditor.Focus();
    }

    // ---- Mover ----------------------------------------------------------------

    private void MoveThumb_DragStarted(object sender, DragStartedEventArgs e)
    {
        if (Balloon is not null)
        {
            Editor?.SelectBalloon(Balloon);
            Editor?.BeginBalloonChange(Balloon);
        }
    }

    private void MoveThumb_DragDelta(object sender, DragDeltaEventArgs e)
    {
        if (Balloon is not null)
        {
            Editor?.MoveBalloonBy(Balloon, e.HorizontalChange, e.VerticalChange, snap: true);
        }
    }

    private void Thumb_DragCompleted(object sender, DragCompletedEventArgs e)
        => Editor?.EndBalloonChange();

    // ---- Redimensionar --------------------------------------------------------

    private void ResizeThumb_DragStarted(object sender, DragStartedEventArgs e)
    {
        if (Balloon is not null)
        {
            Editor?.BeginBalloonChange(Balloon);
        }
    }

    private void ResizeThumb_DragDelta(object sender, DragDeltaEventArgs e)
    {
        if (Balloon is null || sender is not Thumb { Tag: string handle })
        {
            return;
        }

        double left = Balloon.Left;
        double top = Balloon.Top;
        double right = Balloon.Left + Balloon.Width;
        double bottom = Balloon.Top + Balloon.Height;

        if (handle.Contains('W')) left += e.HorizontalChange;
        if (handle.Contains('E')) right += e.HorizontalChange;
        if (handle.Contains('N')) top += e.VerticalChange;
        if (handle.Contains('S')) bottom += e.VerticalChange;

        // Las cartelas ajustan a la rejilla los lados que se mueven, como las viñetas.
        if (Balloon.Shape == BalloonShape.Caption && Editor is { } editor)
        {
            if (handle.Contains('W')) left = editor.Snap(left);
            if (handle.Contains('E')) right = editor.Snap(right);
            if (handle.Contains('N')) top = editor.Snap(top);
            if (handle.Contains('S')) bottom = editor.Snap(bottom);
        }

        if (right - left < MinBalloonSize)
        {
            if (handle.Contains('W')) left = right - MinBalloonSize;
            else right = left + MinBalloonSize;
        }
        if (bottom - top < MinBalloonSize)
        {
            if (handle.Contains('N')) top = bottom - MinBalloonSize;
            else bottom = top + MinBalloonSize;
        }

        // No salirse de la página.
        left = Math.Max(0, left);
        top = Math.Max(0, top);
        right = Math.Min(Balloon.Page.PageWidthPx, right);
        bottom = Math.Min(Balloon.Page.PageHeightPx, bottom);

        Balloon.Left = left;
        Balloon.Top = top;
        Balloon.Width = Math.Max(MinBalloonSize, right - left);
        Balloon.Height = Math.Max(MinBalloonSize, bottom - top);
    }
}
