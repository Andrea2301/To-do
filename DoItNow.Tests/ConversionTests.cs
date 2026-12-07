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
using Xunit.Abstractions;
using S = DocumentFormat.OpenXml.Spreadsheet;
using W = DocumentFormat.OpenXml.Wordprocessing;

namespace DoItNow.Tests
{
    /// <summary>
    /// Verifica de extremo a extremo el catálogo de conversiones locales:
    /// genera un archivo de cada tipo soportado y ejecuta todas las rutas.
    /// </summary>
    public class ConversionTests
    {
        private readonly ITestOutputHelper _output;

        public ConversionTests(ITestOutputHelper output) => _output = output;

        [Fact]
        public async Task AllDocumentConversionsProduceOutput()
        {
            var root = Path.Combine(Path.GetTempPath(), "doitnow-conv-" + Guid.NewGuid().ToString("N"));
            var source = Path.Combine(root, "src");
            var output = Path.Combine(root, "out");
            Directory.CreateDirectory(source);
            Directory.CreateDirectory(output);

            try
            {
                var inputs = new Dictionary<DocumentKind, string>
                {
                    [DocumentKind.Text] = WriteText(Path.Combine(source, "muestra.txt"),
                        "Hola mundo.\n\nSegundo párrafo con <etiquetas> & símbolos."),
                    [DocumentKind.Markdown] = WriteText(Path.Combine(source, "muestra.md"),
                        "# Título\n\nTexto **negrita** y `código`.\n\n> Una cita breve.\n\n- uno\n- dos\n\n" +
                        "| nombre | edad |\n| --- | --- |\n| Ana | 30 |\n| Luis | 25 |\n\n" +
                        "```csharp\nvar x = 1;\n```\n"),
                    [DocumentKind.Csv] = WriteText(Path.Combine(source, "muestra.csv"),
                        "nombre,edad,ciudad\nAna,30,Madrid\nLuis,25,\"Bogotá, DC\"\n"),
                    [DocumentKind.Json] = WriteText(Path.Combine(source, "muestra.json"),
                        "[{\"nombre\":\"Ana\",\"edad\":30,\"direccion\":{\"ciudad\":\"Madrid\"}},{\"nombre\":\"Luis\",\"edad\":25}]"),
                    [DocumentKind.Word] = WriteDocx(Path.Combine(source, "muestra.docx")),
                    [DocumentKind.Excel] = WriteXlsx(Path.Combine(source, "muestra.xlsx")),
                    [DocumentKind.Pdf] = WritePdf(Path.Combine(source, "muestra.pdf"), "Hola desde PDF")
                };

                var results = new List<string>();

                foreach (var (kind, path) in inputs)
                {
                    var targets = DocumentFormats.Targets(kind);
                    Assert.NotEmpty(targets);

                    foreach (var target in targets)
                    {
                        var result = await DocumentConverter.ConvertAsync(path, target, output);

                        Assert.True(File.Exists(result.OutputPath), $"{kind}->{target.Key}: no output");
                        Assert.True(new FileInfo(result.OutputPath).Length > 0, $"{kind}->{target.Key}: empty file");
                        Assert.True(result.Characters > 0, $"{kind}->{target.Key}: zero chars");
                        Assert.False(string.IsNullOrWhiteSpace(result.Preview), $"{kind}->{target.Key}: empty preview");

                        AssertBinaryOutputIsValid(result.OutputPath, target.Extension);

                        if (target.Extension is not ("xlsx" or "docx"))
                        {
                            var content = await File.ReadAllTextAsync(result.OutputPath);
                            Assert.False(string.IsNullOrWhiteSpace(content), $"{kind}->{target.Key}: empty content");
                        }

                        results.Add($"{kind}->{target.Key}: {new FileInfo(result.OutputPath).Length} bytes");
                        _output.WriteLine($"{kind,-9} -> {target.Key,-5} {new FileInfo(result.OutputPath).Length,6} bytes  preview: {result.Preview.Split('\n').FirstOrDefault()?.Trim()}");
                    }
                }

                // PDF 3 + Word 2 + Excel 5 + CSV 5 + JSON 5 + Markdown 3 + Text 3 = 26
                Assert.Equal(26, results.Count);
            }
            finally
            {
                try { Directory.Delete(root, true); } catch { }
            }
        }

        [Theory]
        [InlineData(".doc")]
        [InlineData(".xls")]
        [InlineData(".pptx")]
        [InlineData(".html")]
        [InlineData(".xyz")]
        public void UnsupportedInputsAreReported(string extension)
        {
            var kind = DocumentFormats.Detect("archivo" + extension);
            Assert.False(DocumentFormats.IsSupported(kind));
            Assert.False(string.IsNullOrWhiteSpace(DocumentFormats.UnsupportedReason("archivo" + extension)));
        }

        [Fact]
        public void CatalogCountsMatchDocumentedFormats()
        {
            var kinds = new[]
            {
                DocumentKind.Pdf, DocumentKind.Word, DocumentKind.Excel,
                DocumentKind.Csv, DocumentKind.Json, DocumentKind.Markdown, DocumentKind.Text
            };

            Assert.Equal(26, kinds.Sum(k => DocumentFormats.Targets(k).Count));
            Assert.All(kinds, k => Assert.True(DocumentFormats.IsSupported(k)));
        }

        [Theory]
        [InlineData(DocumentKind.Pdf, "docx")]
        [InlineData(DocumentKind.Excel, "docx")]
        [InlineData(DocumentKind.Excel, "md")]
        [InlineData(DocumentKind.Excel, "html")]
        [InlineData(DocumentKind.Csv, "docx")]
        [InlineData(DocumentKind.Csv, "html")]
        [InlineData(DocumentKind.Csv, "xlsx")]
        [InlineData(DocumentKind.Json, "docx")]
        [InlineData(DocumentKind.Json, "md")]
        [InlineData(DocumentKind.Json, "html")]
        [InlineData(DocumentKind.Json, "xlsx")]
        [InlineData(DocumentKind.Markdown, "docx")]
        [InlineData(DocumentKind.Text, "docx")]
        public void NewRoutesAreAvailable(DocumentKind kind, string targetKey)
        {
            Assert.Contains(DocumentFormats.Targets(kind), target => target.Key == targetKey);
        }

        private static void AssertBinaryOutputIsValid(string path, string extension)
        {
            switch (extension)
            {
                case "xlsx":
                    using (var document = SpreadsheetDocument.Open(path, false))
                    {
                        Assert.NotNull(document.WorkbookPart);
                        Assert.NotEmpty(document.WorkbookPart!.WorksheetParts);
                        AssertNoOpenXmlErrors(document);
                    }
                    break;

                case "docx":
                    using (var document = WordprocessingDocument.Open(path, false))
                    {
                        Assert.NotNull(document.MainDocumentPart?.Document?.Body);
                        Assert.NotEmpty(document.MainDocumentPart!.Document.Body!.Elements());
                        AssertNoOpenXmlErrors(document);
                    }
                    break;
            }
        }

        private static void AssertNoOpenXmlErrors(DocumentFormat.OpenXml.Packaging.OpenXmlPackage package)
        {
            var errors = new DocumentFormat.OpenXml.Validation.OpenXmlValidator()
                .Validate(package)
                .ToList();

            Assert.True(errors.Count == 0,
                string.Join(Environment.NewLine, errors.Select(error => error.Description)));
        }

        private static string WriteText(string path, string content)
        {
            File.WriteAllText(path, content, new UTF8Encoding(false));
            return path;
        }

        private static string WriteDocx(string path)
        {
            using var document = WordprocessingDocument.Create(path, WordprocessingDocumentType.Document);
            var main = document.AddMainDocumentPart();
            main.Document = new W.Document(new W.Body(
                new W.Paragraph(
                    new W.ParagraphProperties(new W.ParagraphStyleId { Val = "Heading1" }),
                    new W.Run(new W.Text("Título de prueba"))),
                new W.Paragraph(new W.Run(new W.Text("Primer párrafo con texto."))),
                new W.Paragraph(
                    new W.ParagraphProperties(new W.NumberingProperties(
                        new W.NumberingId { Val = 1 },
                        new W.NumberingLevelReference { Val = 0 })),
                    new W.Run(new W.Text("Elemento de lista"))),
                new W.Table(
                    new W.TableRow(
                        new W.TableCell(new W.Paragraph(new W.Run(new W.Text("Nombre")))),
                        new W.TableCell(new W.Paragraph(new W.Run(new W.Text("Edad"))))),
                    new W.TableRow(
                        new W.TableCell(new W.Paragraph(new W.Run(new W.Text("Ana")))),
                        new W.TableCell(new W.Paragraph(new W.Run(new W.Text("30"))))))));
            main.Document.Save();
            return path;
        }

        private static string WriteXlsx(string path)
        {
            using var document = SpreadsheetDocument.Create(path, SpreadsheetDocumentType.Workbook);
            var workbookPart = document.AddWorkbookPart();
            workbookPart.Workbook = new S.Workbook();

            var worksheetPart = workbookPart.AddNewPart<WorksheetPart>();
            worksheetPart.Worksheet = new S.Worksheet(new S.SheetData(
                new S.Row(
                    Cell("A1", "nombre"), Cell("B1", "edad"), Cell("C1", "ciudad")),
                new S.Row(
                    Cell("A2", "Ana"), Cell("B2", "30"), Cell("C2", "Madrid")),
                new S.Row(
                    Cell("A3", "Luis"), Cell("B3", "25"), Cell("C3", "Bogotá"))));

            var sheets = workbookPart.Workbook.AppendChild(new S.Sheets());
            sheets.Append(new S.Sheet
            {
                Id = workbookPart.GetIdOfPart(worksheetPart),
                SheetId = 1,
                Name = "Datos"
            });

            workbookPart.Workbook.Save();
            return path;

            static S.Cell Cell(string reference, string value) => new()
            {
                CellReference = reference,
                DataType = S.CellValues.InlineString,
                InlineString = new S.InlineString(new S.Text(value))
            };
        }

        private static string WritePdf(string path, string text)
        {
            var escaped = text.Replace("\\", "\\\\").Replace("(", "\\(").Replace(")", "\\)");
            var stream = $"BT /F1 24 Tf 72 720 Td ({escaped}) Tj ET";

            var objects = new List<string>
            {
                "<< /Type /Catalog /Pages 2 0 R >>",
                "<< /Type /Pages /Kids [3 0 R] /Count 1 >>",
                "<< /Type /Page /Parent 2 0 R /MediaBox [0 0 612 792] /Resources << /Font << /F1 5 0 R >> >> /Contents 4 0 R >>",
                $"<< /Length {stream.Length} >>\nstream\n{stream}\nendstream",
                "<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica >>"
            };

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
