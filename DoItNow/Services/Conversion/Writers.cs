using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Spreadsheet;
using W = DocumentFormat.OpenXml.Wordprocessing;

namespace DoItNow.Services.Conversion
{
    /// <summary>
    /// Escribe una tabla como hoja de cálculo XLSX reutilizando OpenXml,
    /// la misma librería que ya se usa para leer Word y Excel.
    /// </summary>
    public static class XlsxWriter
    {
        public static void Write(string path, TableData table, string sheetName = "Datos")
        {
            using var document = SpreadsheetDocument.Create(path, SpreadsheetDocumentType.Workbook);

            var workbookPart = document.AddWorkbookPart();
            workbookPart.Workbook = new Workbook();

            var worksheetPart = workbookPart.AddNewPart<WorksheetPart>();
            var sheetData = new SheetData();

            var rowIndex = 1u;

            if (table.Headers.Count > 0)
                sheetData.Append(BuildRow(rowIndex++, table.Headers));

            foreach (var row in table.Rows)
                sheetData.Append(BuildRow(rowIndex++, row));

            worksheetPart.Worksheet = new Worksheet(sheetData);

            var sheets = workbookPart.Workbook.AppendChild(new Sheets());
            sheets.Append(new Sheet
            {
                Id = workbookPart.GetIdOfPart(worksheetPart),
                SheetId = 1,
                Name = sheetName
            });

            workbookPart.Workbook.Save();
        }

        private static Row BuildRow(uint index, IReadOnlyList<string> values)
        {
            var row = new Row { RowIndex = index };

            for (var i = 0; i < values.Count; i++)
            {
                row.Append(new Cell
                {
                    CellReference = ColumnName(i) + index.ToString(CultureInfo.InvariantCulture),
                    DataType = CellValues.InlineString,
                    InlineString = new InlineString(new Text(values[i] ?? string.Empty)
                    {
                        Space = SpaceProcessingModeValues.Preserve
                    })
                });
            }

            return row;
        }

        private static string ColumnName(int index)
        {
            var name = string.Empty;

            for (var value = index + 1; value > 0; value = (value - 1) / 26)
                name = (char)('A' + (value - 1) % 26) + name;

            return name;
        }
    }

    /// <summary>
    /// Escribe texto plano o Markdown como documento Word (DOCX) con OpenXml.
    /// Conserva títulos, listas, citas, bloques de código y tablas.
    /// </summary>
    public static class DocxWriter
    {
        private static readonly Regex HeadingPattern = new(@"^(#{1,6})\s+(.*)$", RegexOptions.Compiled);
        private static readonly Regex BulletPattern = new(@"^\s*[-*+]\s+(.*)$", RegexOptions.Compiled);
        private static readonly Regex OrderedPattern = new(@"^\s*(\d+)[.)]\s+(.*)$", RegexOptions.Compiled);
        private static readonly Regex QuotePattern = new(@"^\s*>\s?(.*)$", RegexOptions.Compiled);
        private static readonly Regex TableSeparator = new(
            @"^\s*\|?\s*:?-{3,}:?\s*(\|\s*:?-{3,}:?\s*)+\|?\s*$", RegexOptions.Compiled);
        private static readonly Regex HorizontalRule = new(@"^\s*([-*_])(\s*\1){2,}\s*$", RegexOptions.Compiled);

        public static void Write(string path, string source, bool isMarkdown)
        {
            using var document = WordprocessingDocument.Create(path, WordprocessingDocumentType.Document);

            var main = document.AddMainDocumentPart();
            main.Document = new W.Document(new W.Body());
            var body = main.Document.Body!;

            if (isMarkdown)
                AppendMarkdown(body, source);
            else
                AppendPlainText(body, source);

            main.Document.Save();
        }

        /// <summary>
        /// Escribe una tabla como documento Word real, sin pasar por Markdown.
        /// Evita perder celdas que contengan barras verticales.
        /// </summary>
        public static void WriteTable(string path, TableData table)
        {
            using var document = WordprocessingDocument.Create(path, WordprocessingDocumentType.Document);

            var main = document.AddMainDocumentPart();
            main.Document = new W.Document(new W.Body());
            var body = main.Document.Body!;

            body.Append(CreateTable(table.Headers, table.Rows));

            main.Document.Save();
        }

        private static void AppendPlainText(W.Body body, string text)
        {
            foreach (var block in SplitBlocks(text))
                body.Append(CreateParagraph(block, bold: false, size: 0, monospace: false));
        }

        private static void AppendMarkdown(W.Body body, string markdown)
        {
            var lines = markdown.Replace("\r\n", "\n").Split('\n');
            var index = 0;

            while (index < lines.Length)
            {
                var line = lines[index];
                var trimmed = line.Trim();

                if (trimmed.Length == 0)
                {
                    index++;
                    continue;
                }

                if (trimmed.StartsWith("```", StringComparison.Ordinal))
                {
                    index++;
                    var code = new StringBuilder();

                    while (index < lines.Length &&
                           !lines[index].TrimStart().StartsWith("```", StringComparison.Ordinal))
                    {
                        if (code.Length > 0) code.Append('\n');
                        code.Append(lines[index]);
                        index++;
                    }

                    if (index < lines.Length) index++;
                    body.Append(CreateParagraph(code.ToString(), bold: false, size: 0, monospace: true));
                    continue;
                }

                var heading = HeadingPattern.Match(line);
                if (heading.Success)
                {
                    var level = heading.Groups[1].Length;
                    var size = level switch { 1 => 36, 2 => 30, 3 => 26, _ => 24 };
                    body.Append(CreateParagraph(StripInline(heading.Groups[2].Value), bold: true, size, monospace: false));
                    index++;
                    continue;
                }

                if (HorizontalRule.IsMatch(line))
                {
                    index++;
                    continue;
                }

                if (trimmed.Contains('|') && index + 1 < lines.Length && TableSeparator.IsMatch(lines[index + 1]))
                {
                    var header = SplitTableRow(line);
                    index += 2;

                    var rows = new List<string[]>();
                    while (index < lines.Length && lines[index].Contains('|') && lines[index].Trim().Length > 0)
                    {
                        rows.Add(SplitTableRow(lines[index]));
                        index++;
                    }

                    body.Append(CreateTable(header, rows));
                    continue;
                }

                var bullet = BulletPattern.Match(line);
                if (bullet.Success)
                {
                    body.Append(CreateParagraph("• " + StripInline(bullet.Groups[1].Value), false, 0, false));
                    index++;
                    continue;
                }

                var ordered = OrderedPattern.Match(line);
                if (ordered.Success)
                {
                    body.Append(CreateParagraph(
                        $"{ordered.Groups[1].Value}. {StripInline(ordered.Groups[2].Value)}", false, 0, false));
                    index++;
                    continue;
                }

                var quote = QuotePattern.Match(line);
                if (quote.Success)
                {
                    var paragraph = CreateParagraph(StripInline(quote.Groups[1].Value), false, 0, false);
                    paragraph.ParagraphProperties ??= new W.ParagraphProperties();
                    paragraph.ParagraphProperties.Append(new W.Indentation { Left = "480" });
                    body.Append(paragraph);
                    index++;
                    continue;
                }

                var paragraphLines = new List<string>();

                while (index < lines.Length)
                {
                    var current = lines[index];
                    if (current.Trim().Length == 0) break;
                    if (paragraphLines.Count > 0 && StartsBlock(current, lines, index)) break;

                    paragraphLines.Add(StripInline(current.Trim()));
                    index++;
                }

                if (paragraphLines.Count > 0)
                    body.Append(CreateParagraph(string.Join(" ", paragraphLines), false, 0, false));
            }
        }

        private static bool StartsBlock(string line, string[] lines, int index)
        {
            var trimmed = line.Trim();

            return trimmed.StartsWith("```", StringComparison.Ordinal) ||
                   HeadingPattern.IsMatch(line) ||
                   BulletPattern.IsMatch(line) ||
                   OrderedPattern.IsMatch(line) ||
                   QuotePattern.IsMatch(line) ||
                   HorizontalRule.IsMatch(line) ||
                   (trimmed.Contains('|') && index + 1 < lines.Length && TableSeparator.IsMatch(lines[index + 1]));
        }

        private static IEnumerable<string> SplitBlocks(string text)
            => Regex.Split(text.Replace("\r\n", "\n"), @"\n\s*\n")
                .Select(block => block.Trim())
                .Where(block => block.Length > 0);

        private static W.Paragraph CreateParagraph(string text, bool bold, int size, bool monospace)
        {
            var paragraph = new W.Paragraph();

            if (bold)
            {
                paragraph.ParagraphProperties = new W.ParagraphProperties(
                    new W.SpacingBetweenLines { Before = "240", After = "120" });
            }

            AppendText(paragraph, text, bold, size, monospace);
            return paragraph;
        }

        private static void AppendText(W.Paragraph paragraph, string text, bool bold, int size, bool monospace)
        {
            var lines = text.Replace("\r\n", "\n").Split('\n');

            for (var i = 0; i < lines.Length; i++)
            {
                if (i > 0)
                    paragraph.Append(new W.Run(new W.Break()));

                var run = new W.Run();
                var properties = new W.RunProperties();

                if (bold) properties.Append(new W.Bold());
                if (monospace) properties.Append(new W.RunFonts { Ascii = "Consolas", HighAnsi = "Consolas" });
                if (size > 0) properties.Append(new W.FontSize { Val = size.ToString(CultureInfo.InvariantCulture) });

                if (properties.HasChildren) run.Append(properties);

                run.Append(new W.Text(lines[i]) { Space = SpaceProcessingModeValues.Preserve });
                paragraph.Append(run);
            }
        }

        private static W.Table CreateTable(IReadOnlyList<string> header, IReadOnlyList<string[]> rows)
        {
            var table = new W.Table();
            var columnCount = Math.Max(
                header.Count,
                rows.Count == 0 ? 0 : rows.Max(row => row.Length));

            if (columnCount == 0) columnCount = 1;

            table.Append(new W.TableProperties(
                new W.TableBorders(
                    new W.TopBorder { Val = W.BorderValues.Single, Size = 4 },
                    new W.LeftBorder { Val = W.BorderValues.Single, Size = 4 },
                    new W.BottomBorder { Val = W.BorderValues.Single, Size = 4 },
                    new W.RightBorder { Val = W.BorderValues.Single, Size = 4 },
                    new W.InsideHorizontalBorder { Val = W.BorderValues.Single, Size = 4 },
                    new W.InsideVerticalBorder { Val = W.BorderValues.Single, Size = 4 })));

            var grid = new W.TableGrid();
            for (var i = 0; i < columnCount; i++)
                grid.Append(new W.GridColumn());
            table.Append(grid);

            table.Append(CreateTableRow(Pad(header, columnCount), bold: true));

            foreach (var row in rows)
                table.Append(CreateTableRow(Pad(row, columnCount), bold: false));

            return table;
        }

        private static string[] Pad(IReadOnlyList<string> cells, int count)
        {
            if (cells.Count == count)
                return cells as string[] ?? cells.ToArray();

            var padded = new string[count];
            for (var i = 0; i < count; i++)
                padded[i] = i < cells.Count ? cells[i] : string.Empty;

            return padded;
        }

        private static W.TableRow CreateTableRow(IReadOnlyList<string> cells, bool bold)
        {
            var row = new W.TableRow();

            foreach (var cell in cells)
            {
                var paragraph = new W.Paragraph();
                AppendText(paragraph, StripInline(cell), bold, 0, false);
                row.Append(new W.TableCell(paragraph));
            }

            return row;
        }

        private static string[] SplitTableRow(string line)
        {
            var trimmed = line.Trim();

            if (trimmed.StartsWith("|", StringComparison.Ordinal)) trimmed = trimmed[1..];
            if (trimmed.EndsWith("|", StringComparison.Ordinal)) trimmed = trimmed[..^1];

            return trimmed.Split('|').Select(cell => cell.Trim()).ToArray();
        }

        private static string StripInline(string text)
        {
            if (string.IsNullOrEmpty(text)) return string.Empty;

            text = Regex.Replace(text, @"!\[([^\]]*)\]\(([^)]+)\)", "$1 ($2)");
            text = Regex.Replace(text, @"\[([^\]]+)\]\(([^)]+)\)", "$1 ($2)");
            text = Regex.Replace(text, @"`([^`]+)`", "$1");
            text = Regex.Replace(text, @"\*\*([^*]+)\*\*", "$1");
            text = Regex.Replace(text, @"__([^_]+)__", "$1");
            text = Regex.Replace(text, @"~~([^~]+)~~", "$1");
            text = Regex.Replace(text, @"\*([^*]+)\*", "$1");
            text = Regex.Replace(text, @"_([^_]+)_", "$1");

            return WebUtility.HtmlDecode(text);
        }
    }
}
