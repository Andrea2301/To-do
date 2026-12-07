using DoItNow.Localization;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace DoItNow.Services.Conversion
{
    /// <summary>Metadatos de un documento, normalizados para cualquier formato.</summary>
    public sealed record DocumentInfo
    {
        public DocumentKind Kind { get; init; } = DocumentKind.Unknown;
        public long SizeBytes { get; init; }
        public int? PageCount { get; init; }
        public bool HasSelectableText { get; init; } = true;
        public IReadOnlyList<string> SheetNames { get; init; } = Array.Empty<string>();
        public int? RowCount { get; init; }
        public int? ColumnCount { get; init; }
        public char? Delimiter { get; init; }
        public string? EncodingName { get; init; }
        public int WordCount { get; init; }

        public bool IsScannedPdf
            => Kind == DocumentKind.Pdf && PageCount > 0 && !HasSelectableText;

        public static DocumentInfo Empty(DocumentKind kind) => new() { Kind = kind };

        /// <summary>Construye las filas del inspector ya traducidas al idioma activo.</summary>
        public IReadOnlyList<DocumentInfoItem> BuildItems()
        {
            var items = new List<DocumentInfoItem>
            {
                new(Loc.T("Formato"), DocumentFormats.Label(Kind))
            };

            if (SizeBytes > 0)
                items.Add(new(Loc.T("Tamaño"), SizeFormatter.Format(SizeBytes)));

            if (PageCount is int pages)
                items.Add(new(Loc.T("Páginas"), pages == 1
                    ? Loc.F("{0} página", pages)
                    : Loc.F("{0} páginas", pages)));

            if (SheetNames.Count > 0)
                items.Add(new(Loc.T("Hojas"), SheetNames.Count == 1
                    ? Loc.F("{0} hoja", SheetNames.Count)
                    : Loc.F("{0} hojas", SheetNames.Count)));

            if (RowCount is int rows && ColumnCount is int columns)
                items.Add(new(Loc.T("Tabla"), Loc.F("{0} filas · {1} columnas", rows, columns)));

            if (WordCount > 0)
                items.Add(new(Loc.T("Palabras"), WordCount.ToString("N0", CultureInfo.CurrentCulture)));

            if (!string.IsNullOrEmpty(EncodingName))
                items.Add(new(Loc.T("Codificación"), EncodingName));

            if (DelimiterLabel is { Length: > 0 } delimiter)
                items.Add(new(Loc.T("Delimitador"), delimiter));

            if (IsScannedPdf)
                items.Add(new DocumentInfoItem(
                    Loc.T("Aviso"),
                    Loc.T("PDF sin capa de texto: necesita OCR para extraer contenido."),
                    IsWarning: true));

            return items;
        }

        private string? DelimiterLabel => Delimiter switch
        {
            ',' => Loc.T("coma (,)"),
            ';' => Loc.T("punto y coma (;)"),
            '\t' => Loc.T("tabulador"),
            '|' => Loc.T("barra vertical (|)"),
            _ => null
        };
    }

    /// <summary>Fila del inspector: etiqueta, valor y si debe destacarse como aviso.</summary>
    public sealed record DocumentInfoItem(string Label, string Value, bool IsWarning = false);

    /// <summary>Formato humano de tamaños de archivo.</summary>
    public static class SizeFormatter
    {
        public static string Format(long bytes)
        {
            string[] units = { "B", "KB", "MB", "GB" };
            double size = bytes;
            var unit = 0;

            while (size >= 1024 && unit < units.Length - 1)
            {
                size /= 1024;
                unit++;
            }

            return unit == 0 ? $"{bytes} B" : $"{size:0.#} {units[unit]}";
        }
    }

    /// <summary>
    /// Interpreta rangos de páginas como "1-3,5". Devuelve las páginas ordenadas
    /// y sin duplicados, o un mensaje de error listo para mostrar.
    /// </summary>
    public static class PageSelection
    {
        public static bool TryParse(
            string? text,
            int pageCount,
            out IReadOnlyList<int> pages,
            out string? error)
        {
            pages = Array.Empty<int>();
            error = null;

            if (pageCount <= 0)
            {
                error = Loc.T("El PDF no tiene páginas.");
                return false;
            }

            if (string.IsNullOrWhiteSpace(text))
            {
                pages = Enumerable.Range(1, pageCount).ToArray();
                return true;
            }

            var selected = new SortedSet<int>();

            foreach (var raw in text.Split(new[] { ',', ';' }, StringSplitOptions.RemoveEmptyEntries))
            {
                var token = raw.Replace(" ", string.Empty);
                var parts = token.Split('-');

                if (parts.Length is 0 or > 2 ||
                    parts.Any(part => part.Length == 0) ||
                    !int.TryParse(parts[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out var start) ||
                    start < 1)
                {
                    error = Loc.F("Rango no válido: {0}", raw.Trim());
                    return false;
                }

                var end = start;

                if (parts.Length == 2 &&
                    !int.TryParse(parts[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out end))
                {
                    error = Loc.F("Rango no válido: {0}", raw.Trim());
                    return false;
                }

                if (end < start || end > pageCount)
                {
                    error = Loc.F("El rango {0} supera las {1} páginas.", raw.Trim(), pageCount);
                    return false;
                }

                for (var page = start; page <= end; page++)
                    selected.Add(page);
            }

            if (selected.Count == 0)
            {
                error = Loc.T("Indica al menos una página.");
                return false;
            }

            pages = selected.ToArray();
            return true;
        }
    }

    /// <summary>
    /// Obtiene metadatos de un documento reutilizando los lectores existentes.
    /// La inspección nunca debe impedir añadir un archivo a la cola.
    /// </summary>
    public static class DocumentInspector
    {
        public static DocumentInfo Inspect(string path)
        {
            var kind = DocumentFormats.Detect(path);
            var size = SafeSize(path);

            try
            {
                return kind switch
                {
                    DocumentKind.Pdf => InspectPdf(path, size),
                    DocumentKind.Word => InspectWord(path, size),
                    DocumentKind.Excel => InspectExcel(path, size),
                    DocumentKind.Csv => InspectCsv(path, size),
                    DocumentKind.Json => InspectJson(path, size),
                    DocumentKind.Markdown => InspectText(path, kind, size),
                    DocumentKind.Text => InspectText(path, kind, size),
                    _ => new DocumentInfo { Kind = kind, SizeBytes = size }
                };
            }
            catch
            {
                return new DocumentInfo { Kind = kind, SizeBytes = size };
            }
        }

        private static DocumentInfo InspectPdf(string path, long size)
        {
            var (pageCount, hasText) = PdfTextReader.ReadInfo(path);

            return new DocumentInfo
            {
                Kind = DocumentKind.Pdf,
                SizeBytes = size,
                PageCount = pageCount,
                HasSelectableText = hasText
            };
        }

        private static DocumentInfo InspectWord(string path, long size)
        {
            var text = WordTextReader.Read(path).PlainText;

            return new DocumentInfo
            {
                Kind = DocumentKind.Word,
                SizeBytes = size,
                WordCount = CountWords(text)
            };
        }

        private static DocumentInfo InspectExcel(string path, long size)
        {
            var sheets = ExcelSheetReader.SheetNames(path);
            var table = ExcelSheetReader.Read(path);

            return new DocumentInfo
            {
                Kind = DocumentKind.Excel,
                SizeBytes = size,
                SheetNames = sheets,
                RowCount = table.Rows.Count,
                ColumnCount = Math.Max(
                    table.Headers.Count,
                    table.Rows.Count == 0 ? 0 : table.Rows.Max(row => row.Length))
            };
        }

        private static DocumentInfo InspectCsv(string path, long size)
        {
            var content = TextFileReader.ReadWithEncoding(path);
            var table = Tabular.ParseDelimited(content.Text);

            return new DocumentInfo
            {
                Kind = DocumentKind.Csv,
                SizeBytes = size,
                RowCount = table.Rows.Count,
                ColumnCount = table.Headers.Count,
                Delimiter = Tabular.DetectDelimiter(content.Text),
                EncodingName = content.EncodingName
            };
        }

        private static DocumentInfo InspectJson(string path, long size)
        {
            var content = TextFileReader.ReadWithEncoding(path);
            var table = Tabular.FromJson(content.Text);

            return new DocumentInfo
            {
                Kind = DocumentKind.Json,
                SizeBytes = size,
                RowCount = table.Rows.Count,
                ColumnCount = table.Headers.Count,
                EncodingName = content.EncodingName
            };
        }

        private static DocumentInfo InspectText(string path, DocumentKind kind, long size)
        {
            var content = TextFileReader.ReadWithEncoding(path);

            return new DocumentInfo
            {
                Kind = kind,
                SizeBytes = size,
                WordCount = CountWords(content.Text),
                EncodingName = content.EncodingName
            };
        }

        private static int CountWords(string text)
            => string.IsNullOrWhiteSpace(text)
                ? 0
                : text.Split(new[] { ' ', '\r', '\n', '\t' }, StringSplitOptions.RemoveEmptyEntries).Length;

        private static long SafeSize(string path)
        {
            try
            {
                return new System.IO.FileInfo(path).Length;
            }
            catch
            {
                return 0;
            }
        }
    }
}
