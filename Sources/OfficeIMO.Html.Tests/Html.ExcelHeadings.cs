using OfficeIMO.Excel;
using OfficeIMO.Excel.Html;
using OfficeIMO.Html;
using System.Text;
using Xunit;

namespace OfficeIMO.Tests;

public class HtmlExcelHeadings {
    [Fact]
    public void ExcelHtml_HeadingOptionsRemoveWorkbookAndWorksheetHeadings() {
        using ExcelDocument workbook = ExcelDocument.Create(new MemoryStream());
        ExcelSheet sheet = workbook.AddSheet("Sales");
        sheet.Cell(1, 1).Value("Region");
        sheet.Cell(1, 2).Value("Amount");
        sheet.Cell(2, 1).Value("North");
        sheet.Cell(2, 2).Value(123.45);

        string defaults = workbook.ToHtml(new ExcelHtmlExportOptions { Title = "Quarterly report" });
        Assert.Contains("<h1>Quarterly report</h1>", defaults, StringComparison.Ordinal);
        Assert.Contains("<h2>Sales</h2>", defaults, StringComparison.Ordinal);

        string withoutWorkbookHeading = workbook.ToHtml(new ExcelHtmlExportOptions {
            Title = "Quarterly report",
            IncludeHeading = false
        });
        Assert.DoesNotContain("<h1", withoutWorkbookHeading, StringComparison.Ordinal);
        Assert.Contains("<h2>Sales</h2>", withoutWorkbookHeading, StringComparison.Ordinal);

        string withoutSheetHeadings = workbook.ToHtml(new ExcelHtmlExportOptions {
            Title = "Quarterly report",
            IncludeSheetHeadings = false
        });
        Assert.Contains("<h1>Quarterly report</h1>", withoutSheetHeadings, StringComparison.Ordinal);
        Assert.DoesNotContain("<h2", withoutSheetHeadings, StringComparison.Ordinal);

        string gridOnly = workbook.ToHtml(new ExcelHtmlExportOptions {
            Title = "Quarterly report",
            IncludeHeading = false,
            IncludeSheetHeadings = false
        });
        Assert.DoesNotContain("<h1", gridOnly, StringComparison.Ordinal);
        Assert.DoesNotContain("<h2", gridOnly, StringComparison.Ordinal);
        Assert.Contains("data-officeimo-sheet=\"Sales\"", gridOnly, StringComparison.Ordinal);
        Assert.Contains(">North</td>", gridOnly, StringComparison.Ordinal);
    }

    [Fact]
    public void ExcelHtml_WorksheetExportHonorsSheetHeadingOption() {
        using ExcelDocument workbook = ExcelDocument.Create(new MemoryStream());
        ExcelSheet sheet = workbook.AddSheet("Sales");
        sheet.Cell(1, 1).Value("Region");

        string defaults = sheet.ToHtml();
        string withoutHeading = sheet.ToHtml(new ExcelHtmlExportOptions { IncludeSheetHeadings = false });

        Assert.Contains("<h2>Sales</h2>", defaults, StringComparison.Ordinal);
        Assert.DoesNotContain("<h2", withoutHeading, StringComparison.Ordinal);
        Assert.Contains(">Region</td>", withoutHeading, StringComparison.Ordinal);
    }

    [Fact]
    public void ExcelHtml_VisualReviewHeadingOptionsKeepTheRenderedWorksheet() {
        using ExcelDocument workbook = ExcelDocument.Create(new MemoryStream());
        workbook.AddSheet("Sales").Cell(1, 1).Value("Region");

        string html = workbook.ToHtml(new ExcelHtmlExportOptions {
            ExportProfile = ExcelHtmlExportProfile.VisualReview,
            IncludeHeading = false,
            IncludeSheetHeadings = false
        });

        Assert.DoesNotContain("<h1", html, StringComparison.Ordinal);
        Assert.DoesNotContain("<h2", html, StringComparison.Ordinal);
        Assert.Contains("officeimo-visual-page", html, StringComparison.Ordinal);
        Assert.Contains("<svg", html, StringComparison.Ordinal);
    }

    [Fact]
    public void ExcelHtml_SaveAsHtmlHonorsHeadingOptionsForLoadedWorkbooks() {
        using ExcelDocument source = ExcelDocument.Create(new MemoryStream());
        source.AddSheet("Sales").Cell(1, 1).Value("Region");

        using var workbookStream = new MemoryStream(source.ToBytes());
        using ExcelDocument loaded = ExcelDocument.Load(workbookStream);
        using var htmlStream = new MemoryStream();
        loaded.SaveAsHtml(htmlStream, new ExcelHtmlExportOptions {
            IncludeHeading = false,
            IncludeSheetHeadings = false
        });

        string html = Encoding.UTF8.GetString(htmlStream.ToArray());
        Assert.DoesNotContain("<h1", html, StringComparison.Ordinal);
        Assert.DoesNotContain("<h2", html, StringComparison.Ordinal);
        Assert.Contains(">Region</td>", html, StringComparison.Ordinal);
    }

    [Fact]
    public void ExcelHtml_GridOnlyOutputStillImportsCellValues() {
        using ExcelDocument workbook = ExcelDocument.Create(new MemoryStream());
        ExcelSheet sheet = workbook.AddSheet("Sales");
        sheet.Cell(1, 1).Value("Region");
        sheet.Cell(1, 2).Value(12.5);

        string html = workbook.ToHtml(new ExcelHtmlExportOptions {
            IncludeHeading = false,
            IncludeSheetHeadings = false
        });
        HtmlToExcelResult result = HtmlConversionDocument.Parse(html).ConvertToExcelWithEvidence();
        using ExcelDocument imported = result.RequireValue();

        ExcelSheet importedSheet = Assert.Single(imported.Sheets);
        Assert.Equal("Sales", importedSheet.Name);
        Assert.Equal("Region", importedSheet.Cell(1, 1).GetValue<string>());
        Assert.Equal(12.5, importedSheet.Cell(1, 2).GetValue<double>());
    }
}
