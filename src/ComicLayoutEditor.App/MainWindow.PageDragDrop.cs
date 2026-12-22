using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using ComicLayoutEditor.App.ViewModels;

namespace ComicLayoutEditor.App;

/// <summary>Reordenación de páginas arrastrando sus miniaturas.</summary>
public partial class MainWindow
{
    /// <summary>Formato propio para que ningún otro destino acepte el arrastre.</summary>
    private const string PageDragFormat = "ComicLayoutEditor.Page";

    private const double AutoScrollMargin = 40;
    private const double AutoScrollStep = 12;

    private Point _pageDragStart;
    private PageViewModel? _pageDragCandidate;

    private void PageList_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        // Solo sobre una miniatura: arrastrar la barra de desplazamiento no cuenta.
        var item = ItemsControl.ContainerFromElement(PageList, (DependencyObject)e.OriginalSource) as ListBoxItem;
        _pageDragCandidate = item?.DataContext as PageViewModel;
        _pageDragStart = e.GetPosition(PageList);
    }

    private void PageList_PreviewMouseMove(object sender, MouseEventArgs e)
    {
        if (_pageDragCandidate is not { } page)
        {
            return;
        }

        if (e.LeftButton != MouseButtonState.Pressed)
        {
            _pageDragCandidate = null;
            return;
        }

        var delta = e.GetPosition(PageList) - _pageDragStart;
        if (Math.Abs(delta.X) < SystemParameters.MinimumHorizontalDragDistance &&
            Math.Abs(delta.Y) < SystemParameters.MinimumVerticalDragDistance)
        {
            return;
        }

        _pageDragCandidate = null;
        DragDrop.DoDragDrop(PageList, new DataObject(PageDragFormat, page), DragDropEffects.Move);

        // Cubre también el arrastre cancelado (Escape o soltar fuera de la lista).
        PageDropIndicator.Visibility = Visibility.Collapsed;
    }

    private void PageList_DragOver(object sender, DragEventArgs e)
    {
        e.Handled = true;

        if (!e.Data.GetDataPresent(PageDragFormat))
        {
            e.Effects = DragDropEffects.None;
            return;
        }

        e.Effects = DragDropEffects.Move;

        var y = e.GetPosition(PageList).Y;
        AutoScrollPageList(y);

        var (_, lineY) = FindPageDropPosition(y);
        PageDropIndicator.Width = Math.Max(0, PageList.ActualWidth - 32);
        Canvas.SetTop(PageDropIndicator,
            Math.Clamp(lineY - PageDropIndicator.Height / 2, 0,
                Math.Max(0, PageList.ActualHeight - PageDropIndicator.Height)));
        PageDropIndicator.Visibility = Visibility.Visible;
    }

    private void PageList_DragLeave(object sender, DragEventArgs e)
    {
        // DragLeave salta también al pasar de un elemento hijo a otro.
        var position = e.GetPosition(PageList);
        if (position.X <= 0 || position.Y <= 0 ||
            position.X >= PageList.ActualWidth || position.Y >= PageList.ActualHeight)
        {
            PageDropIndicator.Visibility = Visibility.Collapsed;
        }
    }

    private void PageList_Drop(object sender, DragEventArgs e)
    {
        e.Handled = true;
        PageDropIndicator.Visibility = Visibility.Collapsed;

        if (DataContext is not MainWindowViewModel vm ||
            e.Data.GetData(PageDragFormat) is not PageViewModel page)
        {
            return;
        }

        var from = vm.Pages.IndexOf(page);
        var (insertAt, _) = FindPageDropPosition(e.GetPosition(PageList).Y);

        // insertAt es un hueco entre páginas; al sacar la página de delante, se corre uno.
        vm.MovePageTo(page, insertAt > from ? insertAt - 1 : insertAt);
    }

    /// <summary>
    /// Hueco de inserción (0..número de páginas) que corresponde a la altura
    /// <paramref name="y"/> de la lista, y la altura a la que dibujar su línea.
    /// </summary>
    private (int Index, double LineY) FindPageDropPosition(double y)
    {
        var result = (Index: 0, LineY: 0.0);

        for (var i = 0; i < PageList.Items.Count; i++)
        {
            // La lista está virtualizada: las miniaturas lejanas no tienen contenedor.
            if (PageList.ItemContainerGenerator.ContainerFromIndex(i) is not ListBoxItem item || !item.IsVisible)
            {
                continue;
            }

            var top = item.TranslatePoint(new Point(0, 0), PageList).Y;
            if (y < top + item.ActualHeight / 2)
            {
                return (i, top);
            }

            result = (i + 1, top + item.ActualHeight);
        }

        return result;
    }

    /// <summary>Desplaza la lista al arrastrar cerca de su borde superior o inferior.</summary>
    private void AutoScrollPageList(double y)
    {
        var step = y < AutoScrollMargin ? -AutoScrollStep
            : y > PageList.ActualHeight - AutoScrollMargin ? AutoScrollStep
            : 0;

        if (step != 0 && FindScrollViewer(PageList) is { } scroll)
        {
            scroll.ScrollToVerticalOffset(scroll.VerticalOffset + step);
            scroll.UpdateLayout();
        }
    }

    private static ScrollViewer? FindScrollViewer(DependencyObject parent)
    {
        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++)
        {
            var child = VisualTreeHelper.GetChild(parent, i);
            if ((child as ScrollViewer ?? FindScrollViewer(child)) is { } found)
            {
                return found;
            }
        }

        return null;
    }
}
