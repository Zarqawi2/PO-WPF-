using POManager.Core.Configuration;
using POManager.Core.Entities;
using System.IO;

namespace POManager.Wpf.Models;

public sealed class ReportPreviewSnapshot
{
    public required string FormNo { get; init; }

    public DateTime PoDate { get; init; }

    public required string ToName { get; init; }

    public required string CompanyName { get; init; }

    public required string Address1 { get; init; }

    public required string Address2 { get; init; }

    public required string Address3 { get; init; }

    public required string PostalCode { get; init; }

    public required string FormCreator { get; init; }

    public required string ProductionManager { get; init; }

    public required string SecondProductionManager { get; init; }

    public required string Manager { get; init; }

    public required string ResolvedLogoPath { get; init; }

    public required IReadOnlyList<PurchaseOrderItem> Items { get; init; }

    public double PreviewTitleFontSize { get; init; }

    public double PreviewLogoWidth { get; init; }

    public double PreviewLogoHeight { get; init; }

    public double PreviewToBoxWidth { get; init; }

    public double PreviewItemsRowHeight { get; init; }

    public double PreviewSignatureRowHeight { get; init; }

    public double PreviewScaleFactor { get; init; }

    public required string PreviewPaperBackgroundColor { get; init; }

    public required string PreviewTitleTextColor { get; init; }

    public required string PreviewBodyTextColor { get; init; }

    public required string PreviewTableHeaderBackgroundColor { get; init; }

    public required string PreviewTableHeaderTextColor { get; init; }

    public required string PreviewTableRowPrimaryColor { get; init; }

    public required string PreviewTableRowAlternateColor { get; init; }

    public required string PreviewTableBorderColor { get; init; }

    public required string PreviewSignatureBackgroundColor { get; init; }

    public static ReportPreviewSnapshot From(
        PurchaseOrder order,
        CompanySettings companySettings,
        AppRuntimeConfiguration configuration,
        BootstrappedEnvironment environment)
    {
        var logoPath = !string.IsNullOrWhiteSpace(companySettings.LogoPath) && File.Exists(companySettings.LogoPath)
            ? companySettings.LogoPath
            : environment.DefaultLogoPath;

        var logoScalePercent = Clamp(configuration.Reporting.LogoScalePercent, 50, 180);
        var logoScaleFactor = logoScalePercent / 100d;

        return new ReportPreviewSnapshot
        {
            FormNo = order.FormNo,
            PoDate = order.PoDate.ToDateTime(TimeOnly.MinValue),
            ToName = order.ToName,
            CompanyName = order.CompanyName,
            Address1 = order.Address1,
            Address2 = order.Address2,
            Address3 = order.Address3,
            PostalCode = order.PostalCode,
            FormCreator = order.FormCreator,
            ProductionManager = order.ProductionManager,
            SecondProductionManager = string.IsNullOrWhiteSpace(order.SecondProductionManager)
                ? order.ProductionManager
                : order.SecondProductionManager,
            Manager = order.Manager,
            ResolvedLogoPath = logoPath,
            Items = order.Items.OrderBy(x => x.LineNo).ToList(),
            PreviewTitleFontSize = Clamp(configuration.Reporting.TitleFontSize, 18, 34),
            PreviewLogoWidth = 200d * logoScaleFactor,
            PreviewLogoHeight = 72d * logoScaleFactor,
            PreviewToBoxWidth = Clamp(configuration.Reporting.ToBoxWidth, 300, 600),
            PreviewItemsRowHeight = Clamp(configuration.Reporting.ItemsRowHeight, 24, 52),
            PreviewSignatureRowHeight = Clamp(configuration.Reporting.SignatureRowHeight, 28, 70),
            PreviewScaleFactor = Clamp(configuration.Reporting.PreviewScalePercent, 70, 140) / 100d,
            PreviewPaperBackgroundColor = ReportingColorDefaults.NormalizeHex(
                configuration.Reporting.PaperBackgroundColor,
                ReportingColorDefaults.PaperBackground),
            PreviewTitleTextColor = ReportingColorDefaults.NormalizeHex(
                configuration.Reporting.TitleTextColor,
                ReportingColorDefaults.TitleText),
            PreviewBodyTextColor = ReportingColorDefaults.NormalizeHex(
                configuration.Reporting.BodyTextColor,
                ReportingColorDefaults.BodyText),
            PreviewTableHeaderBackgroundColor = ReportingColorDefaults.NormalizeHex(
                configuration.Reporting.TableHeaderBackgroundColor,
                ReportingColorDefaults.TableHeaderBackground),
            PreviewTableHeaderTextColor = ReportingColorDefaults.NormalizeHex(
                configuration.Reporting.TableHeaderTextColor,
                ReportingColorDefaults.TableHeaderText),
            PreviewTableRowPrimaryColor = ReportingColorDefaults.NormalizeHex(
                configuration.Reporting.TableRowPrimaryColor,
                ReportingColorDefaults.TableRowPrimary),
            PreviewTableRowAlternateColor = ReportingColorDefaults.NormalizeHex(
                configuration.Reporting.TableRowAlternateColor,
                ReportingColorDefaults.TableRowAlternate),
            PreviewTableBorderColor = ReportingColorDefaults.NormalizeHex(
                configuration.Reporting.TableBorderColor,
                ReportingColorDefaults.TableBorder),
            PreviewSignatureBackgroundColor = ReportingColorDefaults.NormalizeHex(
                configuration.Reporting.SignatureBackgroundColor,
                ReportingColorDefaults.SignatureBackground)
        };
    }

    private static double Clamp(double value, double min, double max)
    {
        if (double.IsNaN(value) || double.IsInfinity(value))
        {
            return min;
        }

        return Math.Max(min, Math.Min(max, value));
    }
}
