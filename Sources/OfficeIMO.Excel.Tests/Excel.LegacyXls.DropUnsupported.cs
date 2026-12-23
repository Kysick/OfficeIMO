using OfficeIMO.Excel;
using Xunit;

namespace OfficeIMO.Tests {
    public partial class Excel {
        [Fact]
        public void LegacyXls_NativeSave_DropUnsupportedXlsContentKeepsTableCellsAndDropsTable() {
            using ExcelDocument source = ExcelDocument.Create();
            ExcelSheet sheet = source.AddSheet("Data");
            sheet.Cell(1, 1).Value("Region");
            sheet.Cell(1, 2).Value("Amount");
            sheet.Cell(2, 1).Value("North");
            sheet.Cell(2, 2).Value(12.5);
            sheet.Cell(3, 1).Value("South");
            sheet.Cell(3, 2).Value(7.5);
            sheet.AddTable("A1:B3", name: "Sales");
            sheet.AddChart(OfficeChartType.ColumnClustered, "A1:B3", new ExcelChartOptions {
                Row = 1,
                Column = 4,
                Width = OfficeLength.Pixels(200),
                Height = OfficeLength.Pixels(120),
                Title = "Sales"
            });

            using var output = new MemoryStream();
            source.Save(output, new ExcelSaveOptions {
                Format = ExcelFileFormat.Xls,
                DropUnsupportedXlsContent = true
            });
            output.Position = 0;
            using ExcelDocument reopened = ExcelDocument.Load(output);

            ExcelSheet roundTrip = Assert.Single(reopened.Sheets);
            Assert.Equal("Region", roundTrip.Cell(1, 1).GetValue<string>());
            Assert.Equal("North", roundTrip.Cell(2, 1).GetValue<string>());
            Assert.Equal(12.5, roundTrip.Cell(2, 2).GetValue<double>());
            Assert.Equal(7.5, roundTrip.Cell(3, 2).GetValue<double>());
            Assert.Empty(reopened.GetTables());
            Assert.Empty(roundTrip.Charts);
        }

        [Fact]
        public void LegacyXls_NativeSave_StillBlocksUnsupportedTableByDefault() {
            using ExcelDocument source = ExcelDocument.Create();
            ExcelSheet sheet = source.AddSheet("Data");
            sheet.Cell(1, 1).Value("Region");
            sheet.Cell(2, 1).Value("North");
            sheet.AddTable("A1:A2");

            NotSupportedException exception = Assert.Throws<NotSupportedException>(() => {
                using var output = new MemoryStream();
                source.Save(output, new ExcelSaveOptions { Format = ExcelFileFormat.Xls });
            });

            Assert.Contains("tables", exception.Message, StringComparison.OrdinalIgnoreCase);
        }
    }
}
