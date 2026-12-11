using DoItNow.Models;
using DoItNow.Services.Conversion;
using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Xunit;
using S = DocumentFormat.OpenXml.Spreadsheet;
using W = DocumentFormat.OpenXml.Wordprocessing;

namespace DoItNow.Tests
{
    /// <summary>
    /// Verifica el inspector de documentos, el parser de rangos de página
    /// y las opciones de conversión por archivo (páginas y hojas).
    /// </summary>
    public class DocumentInspectorTests
    {
        // ---------- Parser de rangos ----------

        [Fact]
        public void EmptySelectionMeansAllPages()
        {
            Assert.True(PageSelection.TryParse(null, 4, out var pages, out var error));
            Assert.Null(error);
            Assert.Equal(new[] { 1, 2, 3, 4 }, pages);

            Assert.True(PageSelection.TryParse("   ", 2, out pages, out error));
            Assert.Null(error);
            Assert.Equal(new[] { 1, 2 }, pages);
        }

        [Fact]
        public void ParsesRangesAndRemovesDuplicates()
        {
            Assert.True(PageSelection.TryParse("3, 1-2, 2", 5, out var pages, out var error));
            Assert.Null(error);
            Assert.Equal(new[] { 1, 2, 3 }, pages);
        }

        [Theory]
        [InlineData("0")]
        [InlineData("abc")]
        [InlineData("2-1")]
        [InlineData("6")]
        [InlineData("1-6")]
        [InlineData("-")]
        [InlineData("1-")]
        public void InvalidSelectionsAreRejected(string text)
        {
            Assert.False(PageSelection.TryParse(text, 5, out var pages, out var error));
            Assert.Empty(pages);
            Assert.False(string.IsNullOrWhiteSpace(error));
        }

        [Fact]
        public void PdfWithoutPagesIsRejected()
        {
            Assert.False(PageSelection.TryParse("1", 0, out _, out var error));
            Assert.False(string.IsNullOrWhiteSpace(error));
        }

        // ---------- Inspector ----------

        [Fact]
        public void InspectsMultiSheetExcel()
        {
            var root = TempRoot();
            try
            {
                var path = WriteXlsx(Path.Combine(root, "libro.xlsx"),
                    ("Datos", new[]
                    {
                        new[] { "nombre", "edad", "ciudad" },
                        new[] { "Ana", "30", "Madrid" },
                        new[] { "Luis", "25", "Bogotá" }
                    }),
                    ("Otros", new[]
                    {
                        new[] { "clave", "valor" },
                        new[] { "uno", "1" }
                    }));

                var info = DocumentInspector.Inspect(path);

                Assert.Equal(DocumentKind.Excel, info.Kind);
                Assert.Equal(new[] { "Datos", "Otros" }, info.SheetNames);
                Assert.Equal(2, info.RowCount);
                Assert.Equal(3, info.ColumnCount);
                Assert.True(info.SizeBytes > 0);

                var items = info.BuildItems();
                Assert.Contains(items, item => item.Label.Length > 0 && item.Value.Contains("2"));
                Assert.DoesNotContain(items, item => item.IsWarning);
            }
            finally
            {
                Cleanup(root);
            }
        }

        [Fact]
        public void InspectsSemicolonCsvWithLatin1Encoding()
        {
            var root = TempRoot();
            try
            {
                var path = Path.Combine(root, "datos.csv");
                File.WriteAllBytes(path, Encoding.Latin1.GetBytes(
                    "nombre;ciudad\nAna;Bogotá\nLuis;Madrid\n"));

                var info = DocumentInspector.Inspect(path);

                Assert.Equal(DocumentKind.Csv, info.Kind);
                Assert.Equal(';', info.Delimiter);
                Assert.Equal("Latin-1", info.EncodingName);
                Assert.Equal(2, info.RowCount);
                Assert.Equal(2, info.ColumnCount);
                Assert.Contains(info.BuildItems(), item => item.Value.Contains("Latin-1"));
            }
            finally
            {
                Cleanup(root);
            }
        }

        [Fact]
        public void InspectsPdfPagesAndSelectableText()
        {
            var root = TempRoot();
            try
            {
                var path = WritePdf(Path.Combine(root, "tres.pdf"),
                    "Pagina uno", "Pagina dos", "Pagina tres");

                var info = DocumentInspector.Inspect(path);

                Assert.Equal(DocumentKind.Pdf, info.Kind);
                Assert.Equal(3, info.PageCount);
                Assert.True(info.HasSelectableText);
                Assert.False(info.IsScannedPdf);
            }
            finally
            {
                Cleanup(root);
            }
        }

        [Fact]
        public void PdfWithoutTextLayerIsFlaggedAsWarning()
        {
            var root = TempRoot();
            try
            {
                var path = WritePdf(Path.Combine(root, "escaneado.pdf"), string.Empty);

                var info = DocumentInspector.Inspect(path);

                Assert.True(info.IsScannedPdf);
                Assert.Contains(info.BuildItems(), item => item.IsWarning);
            }
            finally
            {
                Cleanup(root);
            }
        }

        [Fact]
        public void CorruptFileFallsBackToMinimalMetadata()
        {
            var root = TempRoot();
            try
            {
                var path = Path.Combine(root, "roto.pdf");
                File.WriteAllText(path, "esto no es un PDF");

                var info = DocumentInspector.Inspect(path);

                Assert.Equal(DocumentKind.Pdf, info.Kind);
                Assert.Null(info.PageCount);
                Assert.False(info.IsScannedPdf);
                Assert.NotEmpty(info.BuildItems());
            }
            finally
            {
                Cleanup(root);
            }
        }

        [Theory]
        [InlineData(0, "0 B")]
        [InlineData(1024, "1 KB")]
        [InlineData(1048576, "1 MB")]
        public void SizeFormatterUsesReadableUnits(long bytes, string expected)
        {
            Assert.Equal(expected, SizeFormatter.Format(bytes));
        }

        // ---------- Opciones de conversión ----------

        [Fact]
        public async Task PdfConversionHonoursPageRange()
        {
            var root = TempRoot();
            try
            {
                var path = WritePdf(Path.Combine(root, "tres.pdf"),
                    "Pagina uno", "Pagina dos", "Pagina tres");

                var target = DocumentFormats.Targets(DocumentKind.Pdf).Single(t => t.Key == "txt");
                var result = await DocumentConverter.ConvertAsync(
                    path, target, root, new ConversionOptions { PageRange = "2" });

                var content = await File.ReadAllTextAsync(result.OutputPath);

                Assert.Contains("Pagina dos", content);
                Assert.DoesNotContain("Pagina uno", content);
                Assert.DoesNotContain("Pagina tres", content);
            }
            finally
            {
                Cleanup(root);
            }
        }

        [Fact]
        public async Task PdfConversionRejectsOutOfRangePages()
        {
            var root = TempRoot();
            try
            {
                var path = WritePdf(Path.Combine(root, "dos.pdf"), "Pagina uno", "Pagina dos");
                var target = DocumentFormats.Targets(DocumentKind.Pdf).Single(t => t.Key == "txt");

                var error = await Assert.ThrowsAsync<InvalidOperationException>(() =>
                    DocumentConverter.ConvertAsync(
                        path, target, root, new ConversionOptions { PageRange = "5" }));

                Assert.False(string.IsNullOrWhiteSpace(error.Message));
            }
            finally
            {
                Cleanup(root);
            }
        }

        [Fact]
        public async Task PdfToDocxKeepsSelectedPagesAsText()
        {
            var root = TempRoot();
            try
            {
                var path = WritePdf(Path.Combine(root, "tres.pdf"),
                    "Pagina uno", "Pagina dos", "Pagina tres");

                var target = DocumentFormats.Targets(DocumentKind.Pdf).Single(t => t.Key == "docx");
                var result = await DocumentConverter.ConvertAsync(
                    path, target, root, new ConversionOptions { PageRange = "2" });

                Assert.Equal(".docx", Path.GetExtension(result.OutputPath));

                var text = WordTextReader.Read(result.OutputPath).PlainText;

                Assert.Contains("Pagina dos", text);
                Assert.DoesNotContain("Pagina uno", text);
                Assert.DoesNotContain("Pagina tres", text);
            }
            finally
            {
                Cleanup(root);
            }
        }

        [Fact]
        public async Task ExcelToDocxWritesATable()
        {
            var root = TempRoot();
            try
            {
                var path = WriteXlsx(Path.Combine(root, "libro.xlsx"),
                    ("Datos", new[] { new[] { "uno", "dos" }, new[] { "1", "2" } }),
                    ("Otros", new[] { new[] { "alpha", "beta" }, new[] { "x", "y" } }));

                var target = DocumentFormats.Targets(DocumentKind.Excel).Single(t => t.Key == "docx");
                var result = await DocumentConverter.ConvertAsync(
                    path, target, root, new ConversionOptions { SheetName = "Otros" });

                var markdown = WordTextReader.Read(result.OutputPath).Markdown;

                Assert.Contains("alpha", markdown);
                Assert.Contains("beta", markdown);
                Assert.DoesNotContain("uno", markdown);
            }
            finally
            {
                Cleanup(root);
            }
        }

        [Fact]
        public async Task ExcelConversionUsesSelectedSheet()
        {
            var root = TempRoot();
            try
            {
                var path = WriteXlsx(Path.Combine(root, "libro.xlsx"),
                    ("Datos", new[] { new[] { "uno", "dos" }, new[] { "1", "2" } }),
                    ("Otros", new[] { new[] { "alpha", "beta" }, new[] { "x", "y" } }));

                var target = DocumentFormats.Targets(DocumentKind.Excel).Single(t => t.Key == "csv");
                var result = await DocumentConverter.ConvertAsync(
                    path, target, root, new ConversionOptions { SheetName = "Otros" });

                var content = await File.ReadAllTextAsync(result.OutputPath);

                Assert.Contains("alpha", content);
                Assert.Contains("beta", content);
                Assert.DoesNotContain("uno", content);
            }
            finally
            {
                Cleanup(root);
            }
        }

        [Fact]
        public void ConversionJobExposesSheetsAndDefaultsToFirst()
        {
            var root = TempRoot();
            try
            {
                var path = WriteXlsx(Path.Combine(root, "libro.xlsx"),
                    ("Datos", new[] { new[] { "uno" }, new[] { "1" } }),
                    ("Otros", new[] { new[] { "dos" }, new[] { "2" }, new[] { "3" } }));

                var job = new ConversionJob(path);
                job.EnsureInspected();

                Assert.Equal(new[] { "Datos", "Otros" }, job.AvailableSheets);
                Assert.Equal("Datos", job.SelectedSheet);
                Assert.True(job.SupportsSheetSelection);
                Assert.False(job.SupportsPageRange);
                Assert.Equal(1, job.Info.RowCount);

                job.SelectedSheet = "Otros";

                Assert.Equal(2, job.Info.RowCount);

                var options = job.BuildOptions();
                Assert.Equal("Otros", options.SheetName);
                Assert.Null(options.PageRange);
            }
            finally
            {
                Cleanup(root);
            }
        }

        [Fact]
        public void ConversionJobValidatesPageRangeBeforeConverting()
        {
            var root = TempRoot();
            try
            {
                var path = WritePdf(Path.Combine(root, "dos.pdf"), "Pagina uno", "Pagina dos");

                var job = new ConversionJob(path);
                job.EnsureInspected();

                Assert.True(job.SupportsPageRange);
                Assert.False(job.HasPageRangeError);

                job.PageRangeText = "3";

                Assert.True(job.HasPageRangeError);
                Assert.Throws<InvalidOperationException>(() => job.BuildOptions());

                job.PageRangeText = "1-2";

                Assert.False(job.HasPageRangeError);
                Assert.Equal("1-2", job.BuildOptions().PageRange);
            }
            finally
            {
                Cleanup(root);
            }
        }

        [Fact]
        public void TextExtractorReadsPdfWordAndTables()
        {
            var root = TempRoot();
            try
            {
                var pdf = WritePdf(Path.Combine(root, "dos.pdf"), "Pagina uno", "Pagina dos");
                Assert.Contains("Pagina dos", DocumentTextExtractor.Extract(pdf));

                var docx = WriteDocx(Path.Combine(root, "nota.docx"));
                Assert.Contains("Contenido de Word", DocumentTextExtractor.Extract(docx));

                var csv = Path.Combine(root, "datos.csv");
                File.WriteAllText(csv, "nombre;ciudad\nAna;Bogotá\n", new UTF8Encoding(false));
                var csvText = DocumentTextExtractor.Extract(csv);
                Assert.Contains("nombre", csvText);
                Assert.Contains("Bogotá", csvText);

                var xlsx = WriteXlsx(Path.Combine(root, "libro.xlsx"),
                    ("Datos", new[] { new[] { "nombre", "ciudad" }, new[] { "Ana", "Madrid" } }));
                Assert.Contains("Ana", DocumentTextExtractor.Extract(xlsx));
            }
            finally
            {
                Cleanup(root);
            }
        }

        [Fact]
        public void CsvForcedDelimiterOverridesDetection()
        {
            var root = TempRoot();
            try
            {
                var path = Path.Combine(root, "datos.csv");
                File.WriteAllText(path, "a;b,c\n1;2,3\n", new UTF8Encoding(false));

                var table = Tabular.ParseDelimited(
                    TextFileReader.Read(path), forcedDelimiter: ';');

                Assert.Equal(new[] { "a", "b,c" }, table.Headers);
                Assert.Single(table.Rows);
                Assert.Equal(new[] { "1", "2,3" }, table.Rows[0]);
            }
            finally
            {
                Cleanup(root);
            }
        }

        [Fact]
        public async Task CsvForcedWindows1252ReadsEuroSign()
        {
            var root = TempRoot();
            try
            {
                var path = Path.Combine(root, "precios.csv");
                File.WriteAllBytes(path,
                    Encoding.ASCII.GetBytes("ciudad\nBogot")
                        .Concat(new byte[] { 0xE1, 0x20, 0x80, 0x0A })
                        .ToArray());

                var target = DocumentFormats.Targets(DocumentKind.Csv).Single(t => t.Key == "md");
                var result = await DocumentConverter.ConvertAsync(
                    path, target, root,
                    new ConversionOptions { CsvEncoding = "Windows-1252" });

                var content = await File.ReadAllTextAsync(result.OutputPath);

                Assert.Contains("Bogotá €", content);
            }
            finally
            {
                Cleanup(root);
            }
        }

        [Fact]
        public async Task CsvOutputHonoursRequestedDelimiter()
        {
            var root = TempRoot();
            try
            {
                var path = WriteXlsx(Path.Combine(root, "libro.xlsx"),
                    ("Datos", new[] { new[] { "nombre", "ciudad" }, new[] { "Ana", "Madrid" } }));

                var target = DocumentFormats.Targets(DocumentKind.Excel).Single(t => t.Key == "csv");
                var result = await DocumentConverter.ConvertAsync(
                    path, target, root, new ConversionOptions { CsvDelimiter = ';' });

                var content = await File.ReadAllTextAsync(result.OutputPath);

                Assert.Contains("nombre;ciudad", content);
                Assert.Contains("Ana;Madrid", content);
            }
            finally
            {
                Cleanup(root);
            }
        }

        [Fact]
        public void ToCsvQuotesCellsContainingCustomDelimiter()
        {
            var table = new TableData();
            table.Headers.AddRange(new[] { "nombre", "nota" });
            table.Rows.Add(new[] { "Ana", "uno;dos" });

            var csv = Tabular.ToCsv(table, ';');

            Assert.Contains("nombre;nota", csv);
            Assert.Contains("Ana;\"uno;dos\"", csv);
        }

        [Fact]
        public void ConversionJobMapsCsvOptions()
        {
            var root = TempRoot();
            try
            {
                var path = Path.Combine(root, "datos.csv");
                File.WriteAllText(path, "a;b\n1;2\n", new UTF8Encoding(false));

                var job = new ConversionJob(path);
                job.EnsureInspected();

                Assert.True(job.SupportsCsvOptions);
                Assert.False(job.SupportsPageRange);

                job.CsvDelimiterIndex = 3; // tabulador
                job.CsvEncodingIndex = 3;  // Windows-1252

                var options = job.BuildOptions();

                Assert.Equal('\t', options.CsvDelimiter);
                Assert.Equal("Windows-1252", options.CsvEncoding);
            }
            finally
            {
                Cleanup(root);
            }
        }

        [Fact]
        public async Task ScannedPdfConversionMentionsOcr()
        {
            var root = TempRoot();
            try
            {
                var path = WritePdf(Path.Combine(root, "escaneado.pdf"), string.Empty);
                var target = DocumentFormats.Targets(DocumentKind.Pdf).Single(t => t.Key == "txt");

                var error = await Assert.ThrowsAsync<InvalidOperationException>(() =>
                    DocumentConverter.ConvertAsync(path, target, root));

                Assert.Contains("OCR", error.Message);
            }
            finally
            {
                Cleanup(root);
            }
        }

        // ---------- Utilidades ----------

        private static string TempRoot()
        {
            var root = Path.Combine(Path.GetTempPath(), "doitnow-insp-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(root);
            return root;
        }

        private static void Cleanup(string root)
        {
            try { Directory.Delete(root, true); } catch { }
        }

        private static string WriteDocx(string path)
        {
            using var document = WordprocessingDocument.Create(path, WordprocessingDocumentType.Document);
            var main = document.AddMainDocumentPart();
            main.Document = new W.Document(new W.Body(
                new W.Paragraph(new W.Run(new W.Text("Contenido de Word con tareas.")))));
            main.Document.Save();
            return path;
        }

        private static string WriteXlsx(string path, params (string Name, string[][] Rows)[] sheets)
        {
            using var document = SpreadsheetDocument.Create(path, SpreadsheetDocumentType.Workbook);
            var workbookPart = document.AddWorkbookPart();
            workbookPart.Workbook = new S.Workbook();

            var sheetCollection = workbookPart.Workbook.AppendChild(new S.Sheets());
            uint sheetId = 1;

            foreach (var (name, rows) in sheets)
            {
                var worksheetPart = workbookPart.AddNewPart<WorksheetPart>();
                var sheetData = new S.SheetData();
                uint rowIndex = 1;

                foreach (var row in rows)
                {
                    var sheetRow = new S.Row { RowIndex = rowIndex };
                    for (var column = 0; column < row.Length; column++)
                    {
                        sheetRow.Append(new S.Cell
                        {
                            CellReference = ColumnName(column) + rowIndex,
                            DataType = S.CellValues.InlineString,
                            InlineString = new S.InlineString(new S.Text(row[column]))
                        });
                    }

                    sheetData.Append(sheetRow);
                    rowIndex++;
                }

                worksheetPart.Worksheet = new S.Worksheet(sheetData);
                worksheetPart.Worksheet.Save();

                sheetCollection.Append(new S.Sheet
                {
                    Id = workbookPart.GetIdOfPart(worksheetPart),
                    SheetId = sheetId++,
                    Name = name
                });
            }

            workbookPart.Workbook.Save();
            return path;

            static string ColumnName(int index)
            {
                var name = string.Empty;
                var value = index + 1;
                while (value > 0)
                {
                    var remainder = (value - 1) % 26;
                    name = (char)('A' + remainder) + name;
                    value = (value - 1) / 26;
                }
                return name;
            }
        }

        /// <summary>Genera un PDF válido con una página por cada texto indicado.</summary>
        private static string WritePdf(string path, params string[] pageTexts)
        {
            var objects = new List<string>
            {
                "<< /Type /Catalog /Pages 2 0 R >>",
                string.Empty,
                "<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica >>"
            };

            var kids = new List<int>();

            foreach (var text in pageTexts)
            {
                var escaped = text.Replace("\\", "\\\\").Replace("(", "\\(").Replace(")", "\\)");
                var stream = $"BT /F1 24 Tf 72 720 Td ({escaped}) Tj ET";

                var pageObject = objects.Count + 1;
                var contentObject = pageObject + 1;

                objects.Add($"<< /Type /Page /Parent 2 0 R /MediaBox [0 0 612 792] " +
                            $"/Resources << /Font << /F1 3 0 R >> >> /Contents {contentObject} 0 R >>");
                objects.Add($"<< /Length {stream.Length} >>\nstream\n{stream}\nendstream");

                kids.Add(pageObject);
            }

            objects[1] = $"<< /Type /Pages /Kids [{string.Join(" ", kids.Select(k => $"{k} 0 R"))}] " +
                         $"/Count {kids.Count} >>";

            var builder = new StringBuilder();
            builder.Append("%PDF-1.4\n");

            var offsets = new List<int>();
            for (var i = 0; i < objects.Count; i++)
            {
                offsets.Add(builder.Length);
                builder.Append(i + 1).Append(" 0 obj\n").Append(objects[i]).Append("\nendobj\n");
            }

            var xref = builder.Length;
            builder.Append("xref\n0 ").Append(objects.Count + 1).Append('\n');
            builder.Append("0000000000 65535 f \n");
            foreach (var offset in offsets)
                builder.Append(offset.ToString("D10")).Append(" 00000 n \n");

            builder.Append("trailer\n<< /Size ").Append(objects.Count + 1)
                   .Append(" /Root 1 0 R >>\nstartxref\n").Append(xref).Append("\n%%EOF\n");

            File.WriteAllBytes(path, Encoding.ASCII.GetBytes(builder.ToString()));
            return path;
        }
    }
}
