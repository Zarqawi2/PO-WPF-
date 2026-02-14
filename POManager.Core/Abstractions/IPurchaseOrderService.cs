using POManager.Core.Entities;
using POManager.Core.Models;

namespace POManager.Core.Abstractions;

public interface IPurchaseOrderService
{
    Task<IReadOnlyList<PurchaseOrderListItem>> SearchAsync(string? query, CancellationToken cancellationToken = default);

    Task<PurchaseOrder?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);

    Task<OperationResult<PurchaseOrder>> SaveAsync(
        PurchaseOrder order,
        bool saveAsNew,
        CancellationToken cancellationToken = default);

    Task<OperationResult> DeleteAsync(Guid id, CancellationToken cancellationToken = default);
}
