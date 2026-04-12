using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using POManager.Wpf.ViewModels;

namespace POManager.Wpf;

public partial class MainWindow : Window
{
    private const double DragEdgeScrollThreshold = 42;
    private readonly MainWindowViewModel viewModel;
    private Point? dragStartPoint;
    private PurchaseOrderItemRowViewModel? pendingDragItem;
    private DataGridRow? pendingDragRow;
    private PurchaseOrderItemRowViewModel? draggingItem;
    private PurchaseOrderItemRowViewModel? dropTargetItem;
    private int? dragInsertIndex;
    private Point lastDragPositionInGrid;
    private bool hasLastDragPositionInGrid;
    private readonly DispatcherTimer edgeScrollTimer = new() { Interval = TimeSpan.FromMilliseconds(110) };

    public MainWindow(MainWindowViewModel viewModel)
    {
        InitializeComponent();
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        WindowState = WindowState.Maximized;
        ResizeMode = ResizeMode.CanResize;

        DataContext = viewModel;
        this.viewModel = viewModel;
        edgeScrollTimer.Tick += EdgeScrollTimer_Tick;
    }

    private async void Window_Loaded(object sender, RoutedEventArgs e)
    {
        await viewModel.InitializeAsync();
    }

    private async void FormNoTextBox_LostFocus(object sender, RoutedEventArgs e)
    {
        await viewModel.CheckFormNoConflictAsync();
    }

    private void AddRowButton_Click(object sender, RoutedEventArgs e)
    {
        Dispatcher.BeginInvoke(
            DispatcherPriority.Background,
            new Action(FocusNewlyAddedRow));
    }

    private void Window_PreviewMouseWheel(object sender, MouseWheelEventArgs e)
    {
        if (draggingItem is null || e.Delta == 0)
        {
            return;
        }

        var scrollViewer = GetDataGridScrollViewer(ItemsGrid);
        if (scrollViewer is null || scrollViewer.ScrollableHeight <= 0)
        {
            return;
        }

        var wheelSteps = Math.Max(1, Math.Abs(e.Delta / 120));
        var delta = (e.Delta > 0 ? -1 : 1) * wheelSteps * 3;
        var target = Math.Max(0, Math.Min(scrollViewer.ScrollableHeight, scrollViewer.VerticalOffset + delta));
        if (Math.Abs(target - scrollViewer.VerticalOffset) > 0.01d)
        {
            scrollViewer.ScrollToVerticalOffset(target);
        }

        e.Handled = true;
    }

    private void ItemsGrid_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (pendingDragItem is not null)
        {
            pendingDragItem.IsDragHolding = false;
        }

        dragStartPoint = e.GetPosition(null);
        pendingDragRow = FindAncestor<DataGridRow>(e.OriginalSource as DependencyObject);
        pendingDragItem = pendingDragRow?.Item as PurchaseOrderItemRowViewModel;
        if (pendingDragItem is not null)
        {
            pendingDragItem.IsDragHolding = true;
        }
    }

    private void ItemsGrid_PreviewMouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        if (pendingDragItem is not null)
        {
            pendingDragItem.IsDragHolding = false;
        }

        dragStartPoint = null;
        pendingDragItem = null;
        pendingDragRow = null;
    }

    private void ItemsGrid_PreviewMouseMove(object sender, MouseEventArgs e)
    {
        if (e.LeftButton != MouseButtonState.Pressed || dragStartPoint is null)
        {
            return;
        }

        var currentPosition = e.GetPosition(null);
        if (Math.Abs(currentPosition.X - dragStartPoint.Value.X) < SystemParameters.MinimumHorizontalDragDistance &&
            Math.Abs(currentPosition.Y - dragStartPoint.Value.Y) < SystemParameters.MinimumVerticalDragDistance)
        {
            return;
        }

        if (pendingDragItem is null)
        {
            return;
        }

        var row = pendingDragRow;
        if (row is null && sender is DataGrid grid)
        {
            row = grid.ItemContainerGenerator.ContainerFromItem(pendingDragItem) as DataGridRow;
        }

        var draggedItem = pendingDragItem;
        draggingItem = draggedItem;
        draggingItem.IsDragHolding = false;
        draggingItem.IsDragging = true;
        dragInsertIndex = null;
        hasLastDragPositionInGrid = false;
        if (!edgeScrollTimer.IsEnabled)
        {
            edgeScrollTimer.Start();
        }

        try
        {
            DragDrop.DoDragDrop(
                row ?? sender as DependencyObject ?? this,
                new DataObject(typeof(PurchaseOrderItemRowViewModel), draggedItem),
                DragDropEffects.Move);
        }
        finally
        {
            StopEdgeAutoScroll();
            ClearDragVisualState();
            dragStartPoint = null;
            pendingDragItem = null;
            pendingDragRow = null;
        }
    }

    private void ItemsGrid_DragOver(object sender, DragEventArgs e)
    {
        if (!e.Data.GetDataPresent(typeof(PurchaseOrderItemRowViewModel)))
        {
            e.Effects = DragDropEffects.None;
            SetDropTarget(null);
            e.Handled = true;
            return;
        }

        if (sender is DataGrid grid && DataContext is MainWindowViewModel vm)
        {
            if (!edgeScrollTimer.IsEnabled)
            {
                edgeScrollTimer.Start();
            }

            var position = e.GetPosition(grid);
            lastDragPositionInGrid = position;
            hasLastDragPositionInGrid = true;
            UpdateDragTargetForPosition(grid, position, vm);
            e.Effects = DragDropEffects.Move;
            e.Handled = true;
            return;
        }

        e.Effects = DragDropEffects.Move;
        e.Handled = true;
    }

    private void ItemsGrid_DragLeave(object sender, DragEventArgs e)
    {
        if (sender is DataGrid grid)
        {
            var position = e.GetPosition(grid);
            if (position.X >= 0 &&
                position.Y >= 0 &&
                position.X <= grid.ActualWidth &&
                position.Y <= grid.ActualHeight)
            {
                return;
            }

            if (draggingItem is not null && DataContext is MainWindowViewModel vm)
            {
                if (!edgeScrollTimer.IsEnabled)
                {
                    edgeScrollTimer.Start();
                }

                lastDragPositionInGrid = position;
                hasLastDragPositionInGrid = true;
                UpdateDragTargetForPosition(grid, position, vm);
                return;
            }
        }

        SetDropTarget(null);
        dragInsertIndex = null;
        hasLastDragPositionInGrid = false;
        StopEdgeAutoScroll();
    }

    private void ItemsGrid_Drop(object sender, DragEventArgs e)
    {
        if (!e.Data.GetDataPresent(typeof(PurchaseOrderItemRowViewModel)) ||
            DataContext is not MainWindowViewModel vm)
        {
            return;
        }

        var sourceItem = e.Data.GetData(typeof(PurchaseOrderItemRowViewModel)) as PurchaseOrderItemRowViewModel;
        if (sourceItem is null)
        {
            return;
        }

        var insertIndex = dragInsertIndex ?? ResolveDropInsertIndex(sender as DataGrid, e, vm, sourceItem);

        vm.MoveRow(sourceItem, insertIndex);
        ItemsGrid.SelectedItem = sourceItem;
        ItemsGrid.ScrollIntoView(sourceItem);
        StopEdgeAutoScroll();
        ClearDragVisualState();
        e.Handled = true;
    }

    private void SetDropTarget(PurchaseOrderItemRowViewModel? target)
    {
        if (ReferenceEquals(dropTargetItem, target))
        {
            return;
        }

        if (dropTargetItem is not null)
        {
            dropTargetItem.IsDropTarget = false;
        }

        dropTargetItem = target;
        if (dropTargetItem is not null)
        {
            dropTargetItem.IsDropTarget = true;
        }
    }

    private void ClearDragVisualState()
    {
        if (draggingItem is not null)
        {
            draggingItem.IsDragging = false;
            draggingItem = null;
        }

        if (pendingDragItem is not null)
        {
            pendingDragItem.IsDragHolding = false;
        }

        pendingDragItem = null;
        pendingDragRow = null;
        dragInsertIndex = null;
        hasLastDragPositionInGrid = false;
        SetDropTarget(null);
        StopEdgeAutoScroll();
    }

    private int ResolveDropInsertIndex(
        DataGrid? grid,
        DragEventArgs e,
        MainWindowViewModel vm,
        PurchaseOrderItemRowViewModel sourceItem)
    {
        var sourceIndex = vm.Items.IndexOf(sourceItem);
        if (grid is null || vm.Items.Count == 0)
        {
            return sourceIndex >= 0 ? sourceIndex : vm.Items.Count;
        }

        var position = e.GetPosition(grid);

        if (position.Y <= 0)
        {
            return 0;
        }

        if (position.Y >= grid.ActualHeight)
        {
            return vm.Items.Count;
        }

        var targetRow = GetRowAtPosition(grid, position) ?? GetNearestVisibleRow(grid, position.Y);
        if (targetRow?.Item is PurchaseOrderItemRowViewModel targetItem)
        {
            if (ReferenceEquals(targetItem, sourceItem))
            {
                return sourceIndex >= 0 ? sourceIndex : vm.Items.Count;
            }

            var targetIndex = vm.Items.IndexOf(targetItem);
            if (targetIndex >= 0)
            {
                var rowOriginInGrid = targetRow.TranslatePoint(new Point(0, 0), grid);
                var rowMidpointInGrid = rowOriginInGrid.Y + (targetRow.ActualHeight / 2);
                var insertAfter = position.Y >= rowMidpointInGrid;
                return targetIndex + (insertAfter ? 1 : 0);
            }
        }

        return sourceIndex >= 0 ? sourceIndex : vm.Items.Count;
    }

    private void UpdateDragTargetForPosition(DataGrid grid, Point position, MainWindowViewModel vm)
    {
        if (grid.ActualWidth <= 1 || grid.ActualHeight <= 1)
        {
            dragInsertIndex = null;
            SetDropTarget(null);
            return;
        }

        var effectiveX = Math.Max(1, Math.Min(grid.ActualWidth - 1, position.X));
        var effectiveY = Math.Max(1, Math.Min(grid.ActualHeight - 1, position.Y));
        var effectivePosition = new Point(effectiveX, effectiveY);

        var targetRow = GetRowAtPosition(grid, effectivePosition) ?? GetNearestVisibleRow(grid, effectivePosition.Y);
        var targetItem = targetRow?.Item as PurchaseOrderItemRowViewModel;
        dragInsertIndex = null;

        if (targetRow is not null && targetItem is not null && !ReferenceEquals(targetItem, draggingItem))
        {
            var targetIndex = vm.Items.IndexOf(targetItem);
            if (targetIndex >= 0)
            {
                var rowOriginInGrid = targetRow.TranslatePoint(new Point(0, 0), grid);
                var rowMidpointInGrid = rowOriginInGrid.Y + (targetRow.ActualHeight / 2);
                var insertAfter = effectivePosition.Y >= rowMidpointInGrid;
                dragInsertIndex = targetIndex + (insertAfter ? 1 : 0);
            }
        }

        SetDropTarget(targetItem is not null && !ReferenceEquals(targetItem, draggingItem) ? targetItem : null);
    }

    private void EdgeScrollTimer_Tick(object? sender, EventArgs e)
    {
        if (draggingItem is null || DataContext is not MainWindowViewModel vm)
        {
            StopEdgeAutoScroll();
            return;
        }

        var grid = ItemsGrid;
        var pointer = hasLastDragPositionInGrid
            ? lastDragPositionInGrid
            : Mouse.GetPosition(grid);

        var direction = ResolveEdgeScrollDirection(grid, pointer);
        if (direction == 0)
        {
            return;
        }

        var scrollViewer = GetDataGridScrollViewer(grid);
        if (scrollViewer is null || scrollViewer.ScrollableHeight <= 0)
        {
            return;
        }

        var beforeOffset = scrollViewer.VerticalOffset;
        if (direction < 0)
        {
            scrollViewer.LineUp();
        }
        else
        {
            scrollViewer.LineDown();
        }

        if (Math.Abs(scrollViewer.VerticalOffset - beforeOffset) < 0.01d)
        {
            return;
        }

        var refreshedPointer = hasLastDragPositionInGrid
            ? lastDragPositionInGrid
            : Mouse.GetPosition(grid);
        UpdateDragTargetForPosition(grid, refreshedPointer, vm);
    }

    private static int ResolveEdgeScrollDirection(DataGrid grid, Point pointer)
    {
        if (pointer.Y < 0)
        {
            return -1;
        }

        if (pointer.Y > grid.ActualHeight)
        {
            return 1;
        }

        if (pointer.Y <= DragEdgeScrollThreshold)
        {
            return -1;
        }

        if (pointer.Y >= grid.ActualHeight - DragEdgeScrollThreshold)
        {
            return 1;
        }

        return 0;
    }

    private void StopEdgeAutoScroll()
    {
        if (edgeScrollTimer.IsEnabled)
        {
            edgeScrollTimer.Stop();
        }
    }

    private void FocusNewlyAddedRow()
    {
        if (DataContext is not MainWindowViewModel vm || vm.SelectedItem is null)
        {
            return;
        }

        var selectedItem = vm.SelectedItem;
        ItemsGrid.UpdateLayout();
        ItemsGrid.SelectedItem = selectedItem;
        ItemsGrid.ScrollIntoView(selectedItem);

        var targetColumn = ResolvePreferredEditColumn();
        if (targetColumn is null)
        {
            ItemsGrid.Focus();
            return;
        }

        ItemsGrid.CurrentCell = new DataGridCellInfo(selectedItem, targetColumn);
        ItemsGrid.Focus();
        ItemsGrid.BeginEdit();
    }

    private DataGridColumn? ResolvePreferredEditColumn()
    {
        if (ItemsGrid.Columns.Count == 0)
        {
            return null;
        }

        if (ItemsGrid.Columns.Count > 2 && !ItemsGrid.Columns[2].IsReadOnly)
        {
            return ItemsGrid.Columns[2];
        }

        foreach (var column in ItemsGrid.Columns)
        {
            if (!column.IsReadOnly)
            {
                return column;
            }
        }

        return ItemsGrid.Columns[0];
    }

    private static T? FindAncestor<T>(DependencyObject? source) where T : DependencyObject
    {
        var current = source;
        while (current is not null)
        {
            if (current is T match)
            {
                return match;
            }

            current = VisualTreeHelper.GetParent(current);
        }

        return null;
    }

    private static T? FindDescendant<T>(DependencyObject? source) where T : DependencyObject
    {
        if (source is null)
        {
            return null;
        }

        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(source); i++)
        {
            var child = VisualTreeHelper.GetChild(source, i);
            if (child is T typedChild)
            {
                return typedChild;
            }

            var nested = FindDescendant<T>(child);
            if (nested is not null)
            {
                return nested;
            }
        }

        return null;
    }

    private static IEnumerable<T> FindDescendants<T>(DependencyObject? source) where T : DependencyObject
    {
        if (source is null)
        {
            yield break;
        }

        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(source); i++)
        {
            var child = VisualTreeHelper.GetChild(source, i);
            if (child is T typedChild)
            {
                yield return typedChild;
            }

            foreach (var nested in FindDescendants<T>(child))
            {
                yield return nested;
            }
        }
    }

    private static ScrollViewer? GetDataGridScrollViewer(DataGrid grid)
    {
        ScrollViewer? best = null;
        var bestScrollableHeight = double.MinValue;

        foreach (var viewer in FindDescendants<ScrollViewer>(grid))
        {
            if (viewer.ScrollableHeight > bestScrollableHeight)
            {
                bestScrollableHeight = viewer.ScrollableHeight;
                best = viewer;
            }
        }

        return best;
    }

    private static DataGridRow? GetRowAtPosition(DataGrid grid, Point positionInGrid)
    {
        var hit = grid.InputHitTest(positionInGrid) as DependencyObject;
        return FindAncestor<DataGridRow>(hit);
    }

    private static DataGridRow? GetNearestVisibleRow(DataGrid grid, double pointerY)
    {
        DataGridRow? nearest = null;
        var nearestDistance = double.MaxValue;

        foreach (var row in FindDescendants<DataGridRow>(grid))
        {
            var topLeft = row.TranslatePoint(new Point(0, 0), grid);
            var centerY = topLeft.Y + (row.ActualHeight / 2);
            var distance = Math.Abs(pointerY - centerY);
            if (distance < nearestDistance)
            {
                nearestDistance = distance;
                nearest = row;
            }
        }

        return nearest;
    }

}
