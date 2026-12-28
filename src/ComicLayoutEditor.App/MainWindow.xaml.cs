using System.ComponentModel;
using System.Windows;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using ComicLayoutEditor.App.Infrastructure;
using ComicLayoutEditor.App.ViewModels;

namespace ComicLayoutEditor.App;

/// <summary>
/// Interaction logic for MainWindow.xaml
/// </summary>
public partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();
        RestoreSession();
    }

    // ---- Persistencia de la sesión (ventana + ajustes de editor) --------------

    private void RestoreSession()
    {
        var settings = UserSettings.Load();

        if (DataContext is MainWindowViewModel vm)
        {
            vm.ApplyEditorSettings(settings);
        }

        ApplyWindowPlacement(settings);
    }

    private void ApplyWindowPlacement(UserSettings s)
    {
        if (s.WindowLeft is { } left && s.WindowTop is { } top &&
            s.WindowWidth is > 0 && s.WindowHeight is > 0 &&
            IsOnScreen(left, top, s.WindowWidth.Value, s.WindowHeight.Value))
        {
            WindowStartupLocation = WindowStartupLocation.Manual;
            Left = left;
            Top = top;
            Width = s.WindowWidth.Value;
            Height = s.WindowHeight.Value;
        }

        if (s.WindowMaximized)
        {
            WindowState = WindowState.Maximized;
        }
    }

    /// <summary>Comprueba que el rectángulo guardado sigue siendo visible en algún monitor.</summary>
    private static bool IsOnScreen(double left, double top, double width, double height)
    {
        var virtualScreen = new Rect(
            SystemParameters.VirtualScreenLeft,
            SystemParameters.VirtualScreenTop,
            SystemParameters.VirtualScreenWidth,
            SystemParameters.VirtualScreenHeight);

        var window = new Rect(left, top, width, height);
        window.Intersect(virtualScreen);

        // Exige una zona visible mínima para no restaurar la ventana casi fuera de pantalla
        // (p. ej. si se desconectó el monitor donde estaba).
        return window.Width >= 100 && window.Height >= 100;
    }

    private void SaveSession()
    {
        // Se recargan las preferencias para preservar cualquier clave que no gestione la ventana.
        var settings = UserSettings.Load();

        settings.WindowMaximized = WindowState == WindowState.Maximized;

        // Si está maximizada/minimizada, RestoreBounds da el tamaño "normal" a restaurar.
        var bounds = WindowState == WindowState.Normal
            ? new Rect(Left, Top, Width, Height)
            : RestoreBounds;
        settings.WindowLeft = bounds.Left;
        settings.WindowTop = bounds.Top;
        settings.WindowWidth = bounds.Width;
        settings.WindowHeight = bounds.Height;

        if (DataContext is MainWindowViewModel vm)
        {
            vm.CaptureEditorSettings(settings);
        }

        settings.Save();
    }

    private void Window_Closing(object sender, CancelEventArgs e)
    {
        if (DataContext is MainWindowViewModel vm && !vm.ConfirmDiscardChanges())
        {
            e.Cancel = true;
            return;
        }

        SaveSession();
    }

    /// <summary>
    /// La tecla Supr elimina el elemento seleccionado (misma acción que el botón
    /// «Delete»). Se maneja en el túnel a nivel de ventana para que funcione con
    /// independencia de dónde esté el foco tras seleccionar en el lienzo, salvo
    /// mientras se edita texto, donde Supr debe borrar caracteres.
    /// </summary>
    private void Window_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Delete)
        {
            return;
        }

        // Un texto de solo lectura no cuenta: el de un bocadillo conserva el foco
        // después de editarlo.
        if (Keyboard.FocusedElement is TextBoxBase { IsReadOnly: false })
        {
            return;
        }

        if (DataContext is MainWindowViewModel vm
            && vm.SelectedBalloon?.IsEditing != true // p. ej. foco en la barra de formato
            && vm.DeleteSelectedCommand.CanExecute(null))
        {
            vm.DeleteSelectedCommand.Execute(null);
            e.Handled = true;
        }
    }

    // Un arrastre del deslizador de tamaño cuenta como un solo paso de deshacer.
    private void FontSizeSlider_DragStarted(object sender, DragStartedEventArgs e)
        => (DataContext as MainWindowViewModel)?.BeginFontSizeChange();

    private void FontSizeSlider_DragCompleted(object sender, DragCompletedEventArgs e)
        => (DataContext as MainWindowViewModel)?.EndFontSizeChange();

    private void RotationSlider_DragStarted(object sender, DragStartedEventArgs e)
        => (DataContext as MainWindowViewModel)?.BeginRotationChange();

    private void RotationSlider_DragCompleted(object sender, DragCompletedEventArgs e)
        => (DataContext as MainWindowViewModel)?.EndRotationChange();

    private void Exit_Click(object sender, RoutedEventArgs e) => Close();

    private void About_Click(object sender, RoutedEventArgs e)
    {
        var about = new AboutWindow { Owner = this };
        about.ShowDialog();
    }
}
