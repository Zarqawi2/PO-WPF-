using QuestPDF.Fluent;
using QuestPDF.Infrastructure;
using POManager.Core.Abstractions;
using POManager.Core.Configuration;
using POManager.Core.Entities;
using POManager.Core.Models;
using POManager.Reporting.Documents;

namespace POManager.Reporting.Services;

public sealed class PdfReportService(AppRuntimeConfiguration configuration) : IPdfReportService
{
    public byte[] Generate(PurchaseOrder order, CompanySettings companySettings)
    {
        QuestPDF.Settings.License = LicenseType.Community;

        var document = new PurchaseOrderPdfDocument(order, companySettings, configuration.Reporting);
        return document.GeneratePdf();
    }

    public async Task<OperationResult<string>> ExportToFileAsync(
        PurchaseOrder order,
        CompanySettings companySettings,
        string outputFilePath,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var directory = Path.GetDirectoryName(outputFilePath);
            if (string.IsNullOrWhiteSpace(directory))
            {
                return OperationResult<string>.Failure("Invalid export path.");
            }

            Directory.CreateDirectory(directory);

            var bytes = Generate(order, companySettings);
            await File.WriteAllBytesAsync(outputFilePath, bytes, cancellationToken);

            return OperationResult<string>.Success(outputFilePath, "PDF exported.");
        }
        catch (Exception exception)
        {
            return OperationResult<string>.Failure($"Export failed: {exception.Message}");
        }
    }

    public async Task<OperationResult<string>> ExportAsync(
        PurchaseOrder order,
        CompanySettings companySettings,
        string? outputDirectory,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var targetDirectory = ResolveOutputDirectory(outputDirectory);
            Directory.CreateDirectory(targetDirectory);

            var safeFormNo = string.Join(
                "_",
                order.FormNo.Split(Path.GetInvalidFileNameChars(), StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries));

            var fileName = $"PO_{safeFormNo}_{DateTime.Today:yyyy-MM-dd}.pdf";
            var path = Path.Combine(targetDirectory, fileName);
            return await ExportToFileAsync(order, companySettings, path, cancellationToken);
        }
        catch (Exception exception)
        {
            return OperationResult<string>.Failure($"Export failed: {exception.Message}");
        }
    }

    private string ResolveOutputDirectory(string? outputDirectory)
    {
        if (!string.IsNullOrWhiteSpace(outputDirectory))
        {
            return outputDirectory;
        }

        if (!string.IsNullOrWhiteSpace(configuration.Reporting.DefaultExportDirectory))
        {
            return configuration.Reporting.DefaultExportDirectory;
        }

        return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "PO Manager", "Exports");
    }
}
