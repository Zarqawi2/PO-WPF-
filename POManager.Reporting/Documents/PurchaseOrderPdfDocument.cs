using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;
using POManager.Core.Configuration;
using POManager.Core.Entities;

namespace POManager.Reporting.Documents;

public sealed class PurchaseOrderPdfDocument(
    PurchaseOrder order,
    CompanySettings settings,
    ReportingOptions reportingOptions) : IDocument
{
    private float PdfPageMargin => (float)Clamp(reportingOptions.PdfPageMargin, 8, 40);

    private float TitleFontSize => (float)Clamp(reportingOptions.TitleFontSize, 18, 34);

    private float ToValueWidth => (float)Clamp(reportingOptions.ToBoxWidth * 0.72, 180, 420);

    private float ItemBodyRowHeight => (float)Clamp(reportingOptions.ItemsRowHeight * 0.82, 18, 48);

    private float SignatureRowHeight => (float)Clamp(reportingOptions.SignatureRowHeight * 0.9, 24, 64);

    private float LogoScaleFactor => (float)(Clamp(reportingOptions.LogoScalePercent, 50, 180) / 100d);

    private float LogoWidth => 205f * LogoScaleFactor;

    private float LogoHeight => 72f * LogoScaleFactor;

    private float LogoSlotWidth => Math.Max(220f, LogoWidth + 6f);

    private string PaperBackgroundColor => ReportingColorDefaults.NormalizeHex(
        reportingOptions.PaperBackgroundColor,
        ReportingColorDefaults.PaperBackground);

    private string TitleTextColor => ReportingColorDefaults.NormalizeHex(
        reportingOptions.TitleTextColor,
        ReportingColorDefaults.TitleText);

    private string BodyTextColor => ReportingColorDefaults.NormalizeHex(
        reportingOptions.BodyTextColor,
        ReportingColorDefaults.BodyText);

    private string TableHeaderBackgroundColor => ReportingColorDefaults.NormalizeHex(
        reportingOptions.TableHeaderBackgroundColor,
        ReportingColorDefaults.TableHeaderBackground);

    private string TableHeaderTextColor => ReportingColorDefaults.NormalizeHex(
        reportingOptions.TableHeaderTextColor,
        ReportingColorDefaults.TableHeaderText);

    private string TableRowPrimaryColor => ReportingColorDefaults.NormalizeHex(
        reportingOptions.TableRowPrimaryColor,
        ReportingColorDefaults.TableRowPrimary);

    private string TableRowAlternateColor => ReportingColorDefaults.NormalizeHex(
        reportingOptions.TableRowAlternateColor,
        ReportingColorDefaults.TableRowAlternate);

    private string TableBorderColor => ReportingColorDefaults.NormalizeHex(
        reportingOptions.TableBorderColor,
        ReportingColorDefaults.TableBorder);

    private string SignatureBackgroundColor => ReportingColorDefaults.NormalizeHex(
        reportingOptions.SignatureBackgroundColor,
        ReportingColorDefaults.SignatureBackground);

    public DocumentMetadata GetMetadata() => DocumentMetadata.Default;

    public void Compose(IDocumentContainer container)
    {
        container.Page(page =>
        {
            page.Size(PageSizes.A4);
            page.Margin(PdfPageMargin);
            page.PageColor(PaperBackgroundColor);
            page.DefaultTextStyle(x => x.FontFamily("Times New Roman").FontSize(10).FontColor(BodyTextColor));

            page.Content().Column(column =>
            {
                column.Spacing(8);
                column.Item().Element(ComposeHeader);
                column.Item().Element(ComposeToAndIntro);
                column.Item().Element(ComposeItemsTable);
                column.Item().PaddingTop(8).Element(ComposeSignatureSection);
            });

            page.Footer().AlignCenter().Text(text =>
            {
                text.Span("Page ");
                text.CurrentPageNumber();
                text.Span("/");
                text.TotalPages();
            });
        });
    }

    private void ComposeHeader(IContainer container)
    {
        container.Column(column =>
        {
            column.Item()
                .AlignCenter()
                .Text("PURCHASING ORDER")
                .FontSize(TitleFontSize)
                .FontColor(TitleTextColor)
                .SemiBold();

            column.Item().Row(row =>
            {
                row.ConstantItem(LogoSlotWidth).AlignLeft().AlignTop().Element(ComposeLogo);
                row.RelativeItem();
            });

            column.Item().PaddingTop(8).Row(row =>
            {
                row.RelativeItem(2).Column(address =>
                {
                    address.Item().Text(order.CompanyName).SemiBold();
                    address.Item().Text(order.Address1).SemiBold();
                    address.Item().Text(order.Address2).SemiBold();
                    address.Item().Text(order.Address3).SemiBold();
                    address.Item().Text($"POSTAL CODE : {order.PostalCode}").SemiBold();
                });

                row.RelativeItem(1);
            });
        });
    }

    private void ComposeLogo(IContainer container)
    {
        var logoPath = ResolveLogoPath();
        if (logoPath is not null)
        {
            var bytes = File.ReadAllBytes(logoPath);
            container
                .Width(LogoWidth)
                .Height(LogoHeight)
                .AlignLeft()
                .AlignMiddle()
                .Image(bytes)
                .FitArea();
            return;
        }

        container.Width(LogoWidth).Height(LogoHeight);
    }

    private void ComposeToAndIntro(IContainer container)
    {
        container.Column(column =>
        {
            column.Item().Row(row =>
            {
                row.RelativeItem().Column(left =>
                {
                    left.Item()
                        .PaddingTop(2)
                        .AlignLeft()
                        .MaxWidth(ToValueWidth)
                        .Text(text =>
                        {
                            text.Span("To: ").SemiBold();
                            text.Span(order.ToName).SemiBold();
                        });
                });

                row.ConstantItem(220).Column(meta =>
                {
                    meta.Spacing(2);

                    meta.Item().AlignRight().Text(text =>
                    {
                        text.Span("form no.:").SemiBold();
                        text.Span(order.FormNo).SemiBold();
                    });

                    meta.Item().AlignRight().Text(text =>
                    {
                        text.Span("date:").SemiBold();
                        text.Span($"{order.PoDate:dd MMMM yyyy}").SemiBold();
                    });
                });
            });

            column.Item().PaddingTop(5).Text("Kindly present your offer for the following items:");
        });
    }

    private void ComposeItemsTable(IContainer container)
    {
        container.Table(table =>
        {
            table.ColumnsDefinition(columns =>
            {
                columns.ConstantColumn(28);
                columns.RelativeColumn(2.4f);
                columns.RelativeColumn(5.8f);
                columns.ConstantColumn(52);
                columns.ConstantColumn(52);
                columns.RelativeColumn(2);
            });

            table.Header(header =>
            {
                header.Cell().Element(HeaderCellStyle).AlignCenter().Text("#");
                header.Cell().Element(HeaderCellStyle).AlignCenter().Text("NO (MODEL)");
                header.Cell().Element(HeaderCellStyle).AlignCenter().Text("ITEM");
                header.Cell().Element(HeaderCellStyle).AlignCenter().Text("QTY");
                header.Cell().Element(HeaderCellStyle).AlignCenter().Text("UNIT");
                header.Cell().Element(HeaderCellStyle).AlignCenter().Text("PLAN NUMBER");
            });

            var items = order.Items.OrderBy(x => x.LineNo).ToList();

            if (items.Count == 0)
            {
                table.Cell().ColumnSpan(6).Element(EmptyRowCellStyle).AlignCenter().Text("No items yet");
                return;
            }

            for (var i = 0; i < items.Count; i++)
            {
                var item = items[i];
                var background = i % 2 == 0 ? TableRowPrimaryColor : TableRowAlternateColor;

                table.Cell().Element(c => BodyCellStyle(c, background)).AlignCenter().AlignMiddle().Text(item.LineNo.ToString());
                table.Cell().Element(c => BodyCellStyle(c, background)).AlignCenter().AlignMiddle().Text(item.ModelNo ?? string.Empty);
                table.Cell().Element(c => BodyCellStyle(c, background)).AlignCenter().AlignMiddle().Text(item.ItemName);
                table.Cell().Element(c => BodyCellStyle(c, background)).AlignCenter().AlignMiddle().Text(item.Qty.ToString());
                table.Cell().Element(c => BodyCellStyle(c, background)).AlignCenter().AlignMiddle().Text(item.Unit);
                table.Cell().Element(c => BodyCellStyle(c, background)).AlignCenter().AlignMiddle().Text(item.PlanNumber ?? string.Empty);
            }
        });
    }

    private void ComposeSignatureSection(IContainer container)
    {
        container.Table(table =>
        {
            table.ColumnsDefinition(columns =>
            {
                columns.RelativeColumn(1.4f);
                columns.RelativeColumn(1.6f);
            });

            table.Cell().Element(SignatureCellStyle).Text(text =>
            {
                text.Span("Form Creator: ");
                text.Span(order.FormCreator).SemiBold();
            });
            table.Cell().Element(SignatureCellStyle).Text(string.Empty);

            table.Cell().Element(SignatureCellStyle).Text(text =>
            {
                text.Span("Production Manager: ");
                text.Span(order.ProductionManager).SemiBold();
            });
            table.Cell().Element(SignatureCellStyle).Text(string.Empty);

            table.Cell().Element(SignatureCellStyle).Text(text =>
            {
                text.Span("Manager: ");
                text.Span(order.Manager).SemiBold();
            });
            table.Cell().Element(SignatureCellStyle).Text(string.Empty);
        });
    }

    private IContainer HeaderCellStyle(IContainer container)
    {
        return container
            .Background(TableHeaderBackgroundColor)
            .Border(1)
            .BorderColor(TableBorderColor)
            .PaddingVertical(4)
            .PaddingHorizontal(4)
            .DefaultTextStyle(x => x.FontColor(TableHeaderTextColor).SemiBold().FontSize(9));
    }

    private IContainer BodyCellStyle(IContainer container, string background)
    {
        return container
            .Background(background)
            .Border(1)
            .BorderColor(TableBorderColor)
            .MinHeight(ItemBodyRowHeight)
            .PaddingVertical(4)
            .PaddingHorizontal(4);
    }

    private IContainer EmptyRowCellStyle(IContainer container)
    {
        return container
            .Background(TableRowPrimaryColor)
            .Border(1)
            .BorderColor(TableBorderColor)
            .PaddingVertical(8)
            .PaddingHorizontal(4);
    }

    private IContainer SignatureCellStyle(IContainer container)
    {
        return container
            .Background(SignatureBackgroundColor)
            .Border(1)
            .BorderColor(TableBorderColor)
            .MinHeight(SignatureRowHeight)
            .PaddingVertical(8)
            .PaddingHorizontal(4);
    }

    private static double Clamp(double value, double min, double max)
    {
        if (double.IsNaN(value) || double.IsInfinity(value))
        {
            return min;
        }

        return Math.Max(min, Math.Min(max, value));
    }

    private string? ResolveLogoPath()
    {
        if (!string.IsNullOrWhiteSpace(settings.LogoPath) && File.Exists(settings.LogoPath))
        {
            return settings.LogoPath;
        }

        var assetDirectory = Path.Combine(AppContext.BaseDirectory, "Assets");
        var candidates = new[] { "default-logo.png", "default-logo.jpg", "default-logo.jpeg" };
        foreach (var fileName in candidates)
        {
            var defaultLogoPath = Path.Combine(assetDirectory, fileName);
            if (File.Exists(defaultLogoPath))
            {
                return defaultLogoPath;
            }
        }

        return null;
    }
}
