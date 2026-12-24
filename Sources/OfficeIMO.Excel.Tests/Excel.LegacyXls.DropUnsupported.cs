using OfficeIMO.Excel;
using System.IO.Compression;
using System.Xml.Linq;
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
        public void LegacyXls_NativeSave_DropUnsupportedXlsContentIgnoresUnsupportedFontMetadata() {
            string sourcePath = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N") + ".xlsx");
            try {
                using (ExcelDocument source = ExcelDocument.Create(sourcePath)) {
                    ExcelSheet sheet = source.AddSheet("Data");
                    sheet.Cell(1, 1).Value("Region");
                    sheet.Cell(2, 1).Value("North");
                    sheet.Cell(2, 1).Bold();
                    source.Save();
                }

                AddThemeFontSchemeToStyles(sourcePath);

                using ExcelDocument loaded = ExcelDocument.Load(sourcePath);
                using var output = new MemoryStream();
                loaded.Save(output, new ExcelSaveOptions {
                    Format = ExcelFileFormat.Xls,
                    DropUnsupportedXlsContent = true
                });
                output.Position = 0;
                using ExcelDocument reopened = ExcelDocument.Load(output);

                ExcelSheet roundTrip = Assert.Single(reopened.Sheets);
                Assert.Equal("Region", roundTrip.Cell(1, 1).GetValue<string>());
                Assert.Equal("North", roundTrip.Cell(2, 1).GetValue<string>());
                Assert.True(roundTrip.Cell(2, 1).GetStyle().Bold);
            } finally {
                File.Delete(sourcePath);
            }
        }

        [Fact]
        public void LegacyXls_NativeSave_StillBlocksUnsupportedFontMetadataByDefault() {
            string sourcePath = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N") + ".xlsx");
            try {
                using (ExcelDocument source = ExcelDocument.Create(sourcePath)) {
                    ExcelSheet sheet = source.AddSheet("Data");
                    sheet.Cell(1, 1).Value("Region");
                    sheet.Cell(2, 1).Value("North");
                    sheet.Cell(2, 1).Bold();
                    source.Save();
                }

                AddThemeFontSchemeToStyles(sourcePath);

                using ExcelDocument loaded = ExcelDocument.Load(sourcePath);
                NotSupportedException exception = Assert.Throws<NotSupportedException>(() => {
                    using var output = new MemoryStream();
                    loaded.Save(output, new ExcelSaveOptions { Format = ExcelFileFormat.Xls });
                });

                Assert.Contains("font properties", exception.Message, StringComparison.OrdinalIgnoreCase);
            } finally {
                File.Delete(sourcePath);
            }
        }

        private static void AddThemeFontSchemeToStyles(string xlsxPath) {
            using ZipArchive archive = ZipFile.Open(xlsxPath, ZipArchiveMode.Update);
            ZipArchiveEntry entry = archive.GetEntry("xl/styles.xml")
                ?? throw new InvalidDataException("The workbook has no styles part.");
            XDocument styles;
            using (Stream stream = entry.Open()) {
                styles = XDocument.Load(stream);
            }
            XNamespace ns = styles.Root!.Name.Namespace;
            foreach (XElement font in styles.Descendants(ns + "font").ToList()) {
                font.Add(new XElement(ns + "scheme", new XAttribute("val", "minor")));
            }
            using (Stream stream = entry.Open()) {
                stream.SetLength(0);
                styles.Save(stream);
            }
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
