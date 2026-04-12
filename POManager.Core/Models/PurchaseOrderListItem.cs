namespace POManager.Core.Models;

public sealed record PurchaseOrderListItem(
    Guid Id,
    string FormNo,
    string FormStatus,
    string ToName,
    DateOnly Date,
    string Company,
    int ItemsCount,
    DateTime UpdatedAtUtc);
