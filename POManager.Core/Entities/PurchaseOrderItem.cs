namespace POManager.Core.Entities;

public sealed class PurchaseOrderItem
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public Guid PurchaseOrderId { get; set; }

    public int LineNo { get; set; }

    public string? ModelNo { get; set; }

    public string ItemName { get; set; } = string.Empty;

    public int Qty { get; set; } = 1;

    public string Unit { get; set; } = "PCS";

    public string? PlanNumber { get; set; }

    public PurchaseOrder? PurchaseOrder { get; set; }
}
