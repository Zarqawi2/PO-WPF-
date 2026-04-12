using System.Windows;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using POManager.Wpf.ViewModels;

namespace POManager.Wpf.Views;

public partial class ImportPreviewWindow : Window
{
    private readonly ObservableCollection<ImportPreviewRow> previewRows = [];
    private bool isSyncingSelectAll;
    private bool suppressSelectionNotifications;
    private bool isViewReady;

    private sealed class ImportPreviewRow : INotifyPropertyChanged
    {
        private bool isSelected = true;

        public bool IsSelected
        {
            get => isSelected;
            set
            {
                if (isSelected == value)
                {
                    return;
                }

                isSelected = value;
                OnPropertyChanged();
            }
        }

        public int LineNo { get; init; }

        public string? ModelNo { get; init; }

        public string ItemName { get; init; } = string.Empty;

        public int Qty { get; init; }

        public string Unit { get; init; } = string.Empty;

        public string? PlanNumber { get; init; }

        public event PropertyChangedEventHandler? PropertyChanged;

        private void OnPropertyChanged([CallerMemberName] string? propertyName = null)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        }

        public PurchaseOrderItemRowViewModel ToItemRow()
        {
            return new PurchaseOrderItemRowViewModel
            {
                Id = Guid.NewGuid(),
                LineNo = LineNo,
                ModelNo = ModelNo,
                ItemName = ItemName,
                Qty = Qty,
                Unit = Unit,
                PlanNumber = PlanNumber
            };
        }
    }

    public IReadOnlyList<PurchaseOrderItemRowViewModel> SelectedRows { get; private set; } = [];

    public ImportPreviewWindow(IReadOnlyList<PurchaseOrderItemRowViewModel> rows, string summaryText)
    {
        isViewReady = false;
        InitializeComponent();
        var mappedRows = rows
            .Select(x => new ImportPreviewRow
            {
                LineNo = x.LineNo,
                ModelNo = x.ModelNo,
                ItemName = x.ItemName,
                Qty = x.Qty,
                Unit = x.Unit,
                PlanNumber = x.PlanNumber
            })
            .ToList();

        foreach (var row in mappedRows)
        {
            row.PropertyChanged += PreviewRow_PropertyChanged;
            previewRows.Add(row);
        }

        PreviewGrid.ItemsSource = previewRows;
        SummaryTextBlock.Text = summaryText;
        isViewReady = true;
        UpdateSelectionIndicators();
    }

    private void CancelButton_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = false;
        Close();
    }

    private void ImportButton_Click(object sender, RoutedEventArgs e)
    {
        var selectedRows = previewRows
            .Where(x => x.IsSelected)
            .Select(x => x.ToItemRow())
            .ToList();

        if (selectedRows.Count == 0)
        {
            return;
        }

        SelectedRows = selectedRows;
        DialogResult = true;
        Close();
    }

    private void SelectAllCheckBox_Checked(object sender, RoutedEventArgs e)
    {
        if (!isViewReady || isSyncingSelectAll)
        {
            return;
        }

        SetAllSelections(true);
    }

    private void SelectAllCheckBox_Unchecked(object sender, RoutedEventArgs e)
    {
        if (!isViewReady || isSyncingSelectAll)
        {
            return;
        }

        SetAllSelections(false);
    }

    private void RowSelectionCheckBox_Click(object sender, RoutedEventArgs e)
    {
        UpdateSelectionIndicators();
    }

    private void SetAllSelections(bool isSelected)
    {
        suppressSelectionNotifications = true;
        foreach (var row in previewRows)
        {
            row.IsSelected = isSelected;
        }
        suppressSelectionNotifications = false;
        UpdateSelectionIndicators();
    }

    private void PreviewRow_PropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (suppressSelectionNotifications)
        {
            return;
        }

        if (e.PropertyName != nameof(ImportPreviewRow.IsSelected))
        {
            return;
        }

        UpdateSelectionIndicators();
    }

    private void UpdateSelectionIndicators()
    {
        if (SelectedCountTextBlock is null || ImportButton is null || SelectAllCheckBox is null)
        {
            return;
        }

        var selectedCount = previewRows.Count(x => x.IsSelected);
        SelectedCountTextBlock.Text = $"Selected: {selectedCount}/{previewRows.Count}";
        ImportButton.IsEnabled = selectedCount > 0;

        isSyncingSelectAll = true;
        SelectAllCheckBox.IsChecked = previewRows.Count > 0 && selectedCount == previewRows.Count;
        isSyncingSelectAll = false;
    }
}
