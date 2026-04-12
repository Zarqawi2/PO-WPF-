using POManager.Core.Constants;

namespace POManager.Core.Entities;

public sealed class PurchaseOrder
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public string FormNo { get; set; } = string.Empty;

    public DateOnly PoDate { get; set; } = DateOnly.FromDateTime(DateTime.Today);

    public string ToName { get; set; } = string.Empty;

    public string CompanyName { get; set; } = string.Empty;

    public string Address1 { get; set; } = string.Empty;

    public string Address2 { get; set; } = string.Empty;

    public string Address3 { get; set; } = string.Empty;

    public string PostalCode { get; set; } = string.Empty;

    public string FormCreator { get; set; } = string.Empty;

    public string ProductionManager { get; set; } = string.Empty;

    public string SecondProductionManager { get; set; } = string.Empty;

    public string Manager { get; set; } = string.Empty;

    public string FormStatus { get; set; } = PurchaseOrderStatuses.InProgress;

    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;

    public DateTime UpdatedAtUtc { get; set; } = DateTime.UtcNow;

    public List<PurchaseOrderItem> Items { get; set; } = [];
}
