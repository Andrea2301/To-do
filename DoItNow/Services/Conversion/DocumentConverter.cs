using System;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using DoItNow.Localization;
using Markdig;

namespace DoItNow.Services.Conversion
{
    /// <summary>Resultado de una conversión completada.</summary>
    public sealed record ConversionResult(string OutputPath, string Preview, int Characters);

    /// <summary>
    /// Motor de conversión local. Lee el documento original y escribe un archivo nuevo
    /// en la carpeta indicada. Nunca usa la red ni servicios externos.
    /// </summary>
    public static class DocumentConverter
    {
        private static readonly MarkdownPipeline MarkdownPipeline =
            new MarkdownPipelineBuilder().UseAdvancedExtensions().Build();

        public static Task<ConversionResult> ConvertAsync(
            string inputPath,
            ConversionTarget target,
            string? outputFolder = null,
            ConversionOptions? options = null,
            CancellationToken cancellationToken = default)
        {
            return Task.Run(() =>
            {
                var kind = DocumentFormats.Detect(inputPath);

                if (!DocumentFormats.IsSupported(kind))
                    throw new NotSupportedException(DocumentFormats.UnsupportedReason(inputPath));

                var folder = string.IsNullOrWhiteSpace(outputFolder)
                    ? Path.GetDirectoryName(inputPath) ?? Environment.CurrentDirectory
                    : outputFolder;

                Directory.CreateDirectory(folder);

                var outputPath = GetUniquePath(
                    Path.Combine(folder, Path.GetFileNameWithoutExtension(inputPath) + "." + target.Extension));

                try
                {
                    return ConvertCore(inputPath, kind, target, outputPath, options ?? ConversionOptions.Default);
                }
                catch (NotSupportedException)
                {
                    throw;
                }
                catch (InvalidOperationException)
                {
                    throw;
                }
                catch (Exception ex)
                {
                    throw new InvalidOperationException(Loc.F("No se pudo leer el archivo: {0}", ex.Message), ex);
                }
            }, cancellationToken);
        }

        private static ConversionResult ConvertCore(
            string inputPath,
            DocumentKind kind,
            ConversionTarget target,
            string outputPath,
            ConversionOptions options)
        {
            switch (target.Extension)
            {
                // Salidas binarias: se generan con OpenXml, no como texto.
                case "xlsx":
                {
                    var table = BuildTable(inputPath, kind, options);
                    if (table.IsEmpty) throw EmptyContent(kind);

                    XlsxWriter.Write(outputPath, table);

                    return new ConversionResult(
                        outputPath,
                        TrimPreview(Tabular.ToMarkdownTable(table)),
                        CountCharacters(table));
                }

                case "docx":
                {
                    // Excel/CSV/JSON se escriben como tabla nativa de Word.
                    if (kind is DocumentKind.Excel or DocumentKind.Csv or DocumentKind.Json)
                    {
                        var table = BuildTable(inputPath, kind, options);
                        if (table.IsEmpty) throw EmptyContent(kind);

                        DocxWriter.WriteTable(outputPath, table);

                        return new ConversionResult(
                            outputPath,
                            TrimPreview(Tabular.ToMarkdownTable(table)),
                            CountCharacters(table));
                    }

                    var pages = kind == DocumentKind.Pdf && !string.IsNullOrWhiteSpace(options.PageRange)
                        ? ResolvePages(inputPath, options.PageRange)
                        : null;

                    var (source, isMarkdown) = BuildDocxSource(inputPath, kind, pages);
                    if (string.IsNullOrWhiteSpace(source)) throw EmptyContent(kind);

                    DocxWriter.Write(outputPath, source, isMarkdown);

                    var preview = isMarkdown ? Markdown.ToPlainText(source, MarkdownPipeline) : source;
                    return new ConversionResult(outputPath, TrimPreview(preview), source.Length);
                }

                default:
                {
                    var pages = kind == DocumentKind.Pdf && !string.IsNullOrWhiteSpace(options.PageRange)
                        ? ResolvePages(inputPath, options.PageRange)
                        : null;

                    var (content, preview) = BuildContent(
                        inputPath, kind, target.Key, pages, options);

                    if (string.IsNullOrWhiteSpace(content)) throw EmptyContent(kind);

                    File.WriteAllText(outputPath, content, new UTF8Encoding(false));

                    return new ConversionResult(outputPath, TrimPreview(preview), content.Length);
                }
            }
        }

        private static IReadOnlyList<int> ResolvePages(string path, string pageRange)
        {
            var pageCount = PdfTextReader.CountPages(path);

            if (!PageSelection.TryParse(pageRange, pageCount, out var pages, out var error))
                throw new InvalidOperationException(error);

            return pages;
        }

        private static (string Content, string Preview) BuildContent(
            string path,
            DocumentKind kind,
            string targetKey,
            IReadOnlyList<int>? pages,
            ConversionOptions options)
        {
            return (kind, targetKey) switch
            {
                (DocumentKind.Pdf, "txt") => Simple(PdfTextReader.Read(path, addPageMarkers: false, pages)),
                (DocumentKind.Pdf, "md") => Simple(PdfTextReader.Read(path, addPageMarkers: true, pages)),

                (DocumentKind.Word, "txt") => Simple(WordTextReader.Read(path).PlainText),
                (DocumentKind.Word, "md") => Simple(WordTextReader.Read(path).Markdown),

                (DocumentKind.Excel, "csv") => Simple(Tabular.ToCsv(
                    ExcelSheetReader.Read(path, options.SheetName), options.CsvDelimiter ?? ',')),
                (DocumentKind.Excel, "json") => Simple(Tabular.ToJson(ExcelSheetReader.Read(path, options.SheetName))),
                (DocumentKind.Excel, "md") => Simple(Tabular.ToMarkdownTable(ExcelSheetReader.Read(path, options.SheetName))),
                (DocumentKind.Excel, "html") => TableHtml(ExcelSheetReader.Read(path, options.SheetName)),

                (DocumentKind.Csv, "json") => Simple(Tabular.ToJson(ReadCsvTable(path, options))),
                (DocumentKind.Csv, "md") => Simple(Tabular.ToMarkdownTable(ReadCsvTable(path, options))),
                (DocumentKind.Csv, "html") => TableHtml(ReadCsvTable(path, options)),

                (DocumentKind.Json, "csv") => Simple(Tabular.ToCsv(
                    Tabular.FromJson(TextFileReader.Read(path)), options.CsvDelimiter ?? ',')),
                (DocumentKind.Json, "md") => Simple(Tabular.ToMarkdownTable(
                    Tabular.FromJson(TextFileReader.Read(path)))),
                (DocumentKind.Json, "html") => TableHtml(
                    Tabular.FromJson(TextFileReader.Read(path))),

                (DocumentKind.Markdown, "txt") => Simple(Markdown.ToPlainText(TextFileReader.Read(path), MarkdownPipeline)),
                (DocumentKind.Markdown, "html") => HtmlResult(TextFileReader.Read(path), asMarkdown: true),

                (DocumentKind.Text, "md") => Simple(TextToMarkdown(TextFileReader.Read(path))),
                (DocumentKind.Text, "html") => HtmlResult(TextFileReader.Read(path), asMarkdown: false),

                _ => throw new NotSupportedException(
                    Loc.F("La conversión {0} → {1} no está disponible.",
                        DocumentFormats.Label(kind), targetKey.ToUpperInvariant()))
            };
        }

        private static TableData BuildTable(string path, DocumentKind kind, ConversionOptions options) => kind switch
        {
            DocumentKind.Excel => ExcelSheetReader.Read(path, options.SheetName),
            DocumentKind.Csv => ReadCsvTable(path, options),
            DocumentKind.Json => Tabular.FromJson(TextFileReader.Read(path)),
            _ => throw new NotSupportedException(
                Loc.F("La conversión {0} → {1} no está disponible.",
                    DocumentFormats.Label(kind), "XLSX"))
        };

        /// <summary>
        /// Lee un CSV aplicando las opciones del archivo: codificación forzada y
        /// delimitador forzado. Si ambas son nulas se mantiene la detección automática.
        /// </summary>
        private static TableData ReadCsvTable(string path, ConversionOptions options)
        {
            var text = TextFileReader.ReadWithEncoding(path, options.CsvEncoding).Text;
            return Tabular.ParseDelimited(text, options.CsvDelimiter);
        }

        private static (string Source, bool IsMarkdown) BuildDocxSource(
            string path,
            DocumentKind kind,
            IReadOnlyList<int>? pages) => kind switch
        {
            DocumentKind.Pdf => (PdfTextReader.Read(path, addPageMarkers: false, pages), false),
            DocumentKind.Markdown => (TextFileReader.Read(path), true),
            DocumentKind.Text => (TextFileReader.Read(path), false),
            _ => throw new NotSupportedException(
                Loc.F("La conversión {0} → {1} no está disponible.",
                    DocumentFormats.Label(kind), "DOCX"))
        };

        private static InvalidOperationException EmptyContent(DocumentKind kind)
            => new(kind == DocumentKind.Pdf
                ? Loc.T("El PDF no tiene texto seleccionable. Si es un escaneo, necesita OCR y todavía no está soportado.")
                : Loc.T("El archivo no contiene texto que se pueda convertir."));

        private static int CountCharacters(TableData table)
            => table.Headers.Sum(header => header.Length) +
               table.Rows.Sum(row => row.Sum(cell => cell.Length));

        private static (string, string) Simple(string content) => (content, content);

        private static (string Content, string Preview) TableHtml(TableData table)
        {
            if (table.IsEmpty)
                return (string.Empty, string.Empty);

            var body = new StringBuilder();
            body.AppendLine("<table>");

            if (table.Headers.Count > 0)
            {
                body.Append("<thead><tr>");
                foreach (var header in table.Headers)
                    body.Append("<th>").Append(WebUtility.HtmlEncode(header)).Append("</th>");
                body.AppendLine("</tr></thead>");
            }

            body.AppendLine("<tbody>");
            foreach (var row in table.Rows)
            {
                body.Append("<tr>");
                for (var i = 0; i < table.Headers.Count; i++)
                {
                    var value = i < row.Length ? row[i] : string.Empty;
                    body.Append("<td>").Append(WebUtility.HtmlEncode(value)).Append("</td>");
                }
                body.AppendLine("</tr>");
            }
            body.AppendLine("</tbody>");
            body.AppendLine("</table>");

            return WrapHtml(body.ToString(), Tabular.ToMarkdownTable(table));
        }

        private static (string Content, string Preview) HtmlResult(string source, bool asMarkdown)
        {
            var body = asMarkdown
                ? Markdown.ToHtml(source, MarkdownPipeline)
                : TextToHtml(source);

            var preview = asMarkdown ? Markdown.ToPlainText(source, MarkdownPipeline) : source;
            return WrapHtml(body, preview);
        }

        private static (string Content, string Preview) WrapHtml(string body, string preview)
        {
            const string title = "Documento convertido con DoItNow";

            var html = $$"""
                <!DOCTYPE html>
                <html lang="es">
                <head>
                  <meta charset="utf-8"/>
                  <meta name="viewport" content="width=device-width, initial-scale=1"/>
                  <title>{{WebUtility.HtmlEncode(title)}}</title>
                  <style>
                    :root { color-scheme: light dark; }
                    body { font-family: "Segoe UI", system-ui, sans-serif; line-height: 1.6;
                           max-width: 760px; margin: 48px auto; padding: 0 24px; color: #1c1d36; background: #fff; }
                    h1, h2, h3, h4 { line-height: 1.25; margin-top: 2em; }
                    h1 { border-bottom: 2px solid #e6e8fa; padding-bottom: .3em; }
                    code, pre { font-family: Consolas, monospace; background: #f4f5fb; border-radius: 8px; }
                    code { padding: .15em .35em; }
                    pre { padding: 14px 16px; overflow-x: auto; }
                    table { border-collapse: collapse; width: 100%; margin: 1.2em 0; }
                    th, td { border: 1px solid #e0e2f0; padding: 8px 10px; text-align: left; }
                    th { background: #f8f9fe; }
                    blockquote { margin: 1em 0; padding: .2em 1em; border-left: 4px solid #c9ccf0; color: #55587f; }
                    img { max-width: 100%; }
                    @media (prefers-color-scheme: dark) {
                      body { background: #0f1020; color: #e9eaf6; }
                      h1 { border-bottom-color: #2c2e4a; }
                      code, pre { background: #1b1d33; }
                      th, td { border-color: #2c2e4a; }
                      th { background: #1b1d33; }
                      blockquote { border-left-color: #3b3f66; color: #b9bcd8; }
                    }
                  </style>
                </head>
                <body>
                {{body}}
                </body>
                </html>
                """;

            return (html, preview);
        }

        private static string TextToMarkdown(string text)
        {
            var blocks = Regex.Split(text.Replace("\r\n", "\n"), @"\n{2,}")
                .Select(block => block.TrimEnd())
                .Where(block => block.Length > 0);

            return string.Join("\n\n", blocks) + "\n";
        }

        private static string TextToHtml(string text)
        {
            var paragraphs = Regex.Split(text.Replace("\r\n", "\n"), @"\n{2,}")
                .Select(block => block.TrimEnd())
                .Where(block => block.Length > 0)
                .Select(block => $"<p>{WebUtility.HtmlEncode(block).Replace("\n", "<br/>")}</p>");

            return string.Join(Environment.NewLine, paragraphs);
        }

        private static string TrimPreview(string content)
        {
            const int max = 6000;
            var preview = Regex.Replace(content, @"<!-- página \d+ -->\r?\n?", string.Empty);

            if (preview.Length <= max) return preview;

            return preview.Substring(0, max).TrimEnd() + "\n\n… (vista previa recortada)";
        }

        private static string GetUniquePath(string path)
        {
            if (!File.Exists(path)) return path;

            var folder = Path.GetDirectoryName(path) ?? string.Empty;
            var name = Path.GetFileNameWithoutExtension(path);
            var extension = Path.GetExtension(path);

            for (var i = 2; i < 1000; i++)
            {
                var candidate = Path.Combine(folder, $"{name} ({i}){extension}");
                if (!File.Exists(candidate)) return candidate;
            }

            return Path.Combine(folder, $"{name} ({Guid.NewGuid():N}){extension}");
        }
    }
}
