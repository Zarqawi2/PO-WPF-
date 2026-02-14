using POManager.Core.Entities;
using POManager.Core.Models;

namespace POManager.Core.Abstractions;

public interface IPdfReportService
{
    byte[] Generate(PurchaseOrder order, CompanySettings companySettings);

    Task<OperationResult<string>> ExportToFileAsync(
        PurchaseOrder order,
        CompanySettings companySettings,
        string outputFilePath,
        CancellationToken cancellationToken = default);

    Task<OperationResult<string>> ExportAsync(
        PurchaseOrder order,
        CompanySettings companySettings,
        string? outputDirectory,
        CancellationToken cancellationToken = default);
}
