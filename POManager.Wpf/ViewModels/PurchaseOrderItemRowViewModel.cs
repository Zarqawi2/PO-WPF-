using CommunityToolkit.Mvvm.ComponentModel;
using POManager.Core.Entities;

namespace POManager.Wpf.ViewModels;

public partial class PurchaseOrderItemRowViewModel : ObservableObject
{
    public Guid Id { get; set; }

    [ObservableProperty]
    private int lineNo;

    [ObservableProperty]
    private string? modelNo;

    [ObservableProperty]
    private string itemName = string.Empty;

    [ObservableProperty]
    private int qty = 1;

    [ObservableProperty]
    private string unit = string.Empty;

    [ObservableProperty]
    private string? planNumber;

    [ObservableProperty]
    private bool isDragging;

    [ObservableProperty]
    private bool isDragHolding;

    [ObservableProperty]
    private bool isDropTarget;

    [ObservableProperty]
    private bool hasValidationError;

    partial void OnModelNoChanged(string? value)
    {
        HasValidationError = false;
    }

    partial void OnItemNameChanged(string value)
    {
        HasValidationError = false;
    }

    partial void OnQtyChanged(int value)
    {
        if (value < 1)
        {
            Qty = 1;
        }

        HasValidationError = false;
    }

    partial void OnUnitChanged(string value)
    {
        HasValidationError = false;
    }

    partial void OnPlanNumberChanged(string? value)
    {
        HasValidationError = false;
    }

    public PurchaseOrderItem ToEntity(Guid purchaseOrderId)
    {
        return new PurchaseOrderItem
        {
            Id = Id == Guid.Empty ? Guid.NewGuid() : Id,
            PurchaseOrderId = purchaseOrderId,
            LineNo = LineNo,
            ModelNo = string.IsNullOrWhiteSpace(ModelNo) ? null : ModelNo.Trim(),
            ItemName = ItemName.Trim(),
            Qty = Qty,
            Unit = Unit.Trim(),
            PlanNumber = string.IsNullOrWhiteSpace(PlanNumber) ? null : PlanNumber.Trim()
        };
    }

    public static PurchaseOrderItemRowViewModel FromEntity(PurchaseOrderItem item)
    {
        return new PurchaseOrderItemRowViewModel
        {
            Id = item.Id,
            LineNo = item.LineNo,
            ModelNo = item.ModelNo,
            ItemName = item.ItemName,
            Qty = item.Qty,
            Unit = item.Unit,
            PlanNumber = item.PlanNumber
        };
    }
}
