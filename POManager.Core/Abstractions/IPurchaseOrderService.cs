using POManager.Core.Entities;
using POManager.Core.Models;

namespace POManager.Core.Abstractions;

public interface IPurchaseOrderService
{
    Task<IReadOnlyList<PurchaseOrderListItem>> SearchAsync(string? query, CancellationToken cancellationToken = default);

    Task<string> GenerateNextFormNoAsync(DateOnly date, CancellationToken cancellationToken = default);

    Task<string?> GetMostRecentFormNoAsync(CancellationToken cancellationToken = default);

    Task<PurchaseOrder?> GetMostRecentAsync(CancellationToken cancellationToken = default);

    Task<PurchaseOrder?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);

    Task<PurchaseOrder?> GetByFormNoAsync(string formNo, CancellationToken cancellationToken = default);

    Task<OperationResult<PurchaseOrder>> SaveAsync(
        PurchaseOrder order,
        bool saveAsNew,
        CancellationToken cancellationToken = default);

    Task<OperationResult> UpdateFormStatusAsync(Guid id, string formStatus, CancellationToken cancellationToken = default);

    Task<OperationResult> DeleteAsync(Guid id, CancellationToken cancellationToken = default);
}
