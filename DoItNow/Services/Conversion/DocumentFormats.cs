using DoItNow.Localization;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Linq;

namespace DoItNow.Services.Conversion
{
    /// <summary>Tipo de documento que el convertidor sabe leer.</summary>
    public enum DocumentKind
    {
        Pdf,
        Word,
        Excel,
        Csv,
        Json,
        Markdown,
        Html,
        Text,
        Unknown
    }

    /// <summary>Formato de salida disponible para un documento.</summary>
    public sealed class ConversionTarget : INotifyPropertyChanged
    {
        public ConversionTarget(string key, string label, string extension)
        {
            Key = key;
            SourceLabel = label;
            Extension = extension;
        }

        public string Key { get; }

        /// <summary>Etiqueta original en español; se traduce al mostrarla.</summary>
        public string SourceLabel { get; }

        public string Extension { get; }

        public string Label => Loc.T(SourceLabel);

        public event PropertyChangedEventHandler? PropertyChanged;

        /// <summary>Notifica el cambio de idioma para refrescar el desplegable.</summary>
        public void RefreshLocalization()
            => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Label)));

        public override string ToString() => Label;
    }

    /// <summary>
    /// Opciones de conversión por archivo. Los valores nulos significan
    /// "usa el comportamiento por defecto" (todas las páginas, primera hoja).
    /// </summary>
    public sealed class ConversionOptions
    {
        public string? PageRange { get; init; }
        public string? SheetName { get; init; }

        /// <summary>Delimitador forzado para CSV de entrada (nulo = detectar).</summary>
        public char? CsvDelimiter { get; init; }

        /// <summary>Codificación forzada para CSV de entrada (nulo = detectar).</summary>
        public string? CsvEncoding { get; init; }

        public static ConversionOptions Default { get; } = new();
    }

    /// <summary>
    /// Catálogo de formatos soportados y de las conversiones disponibles para cada uno.
    /// Todo se resuelve en local: ninguna operación toca la red.
    /// </summary>
    public static class DocumentFormats
    {
        private static readonly ConversionTarget Txt = new("txt", "Texto (.txt)", "txt");
        private static readonly ConversionTarget Markdown = new("md", "Markdown (.md)", "md");
        private static readonly ConversionTarget Csv = new("csv", "CSV (.csv)", "csv");
        private static readonly ConversionTarget Json = new("json", "JSON (.json)", "json");
        private static readonly ConversionTarget Html = new("html", "HTML (.html)", "html");
        private static readonly ConversionTarget Xlsx = new("xlsx", "Excel (.xlsx)", "xlsx");
        private static readonly ConversionTarget Docx = new("docx", "Word (.docx)", "docx");

        public static string FileFilter =>
            Loc.T("Documentos (*.pdf;*.docx;*.xlsx;*.csv;*.tsv;*.json;*.md;*.txt)|*.pdf;*.docx;*.xlsx;*.csv;*.tsv;*.json;*.md;*.txt|" +
                  "PDF (*.pdf)|*.pdf|" +
                  "Word (*.docx)|*.docx|" +
                  "Excel (*.xlsx)|*.xlsx|" +
                  "CSV (*.csv;*.tsv)|*.csv;*.tsv|" +
                  "JSON (*.json)|*.json|" +
                  "Markdown y texto (*.md;*.txt)|*.md;*.txt|" +
                  "Todos los archivos (*.*)|*.*");

        public static DocumentKind Detect(string path)
        {
            var extension = Path.GetExtension(path).ToLowerInvariant();
            return extension switch
            {
                ".pdf" => DocumentKind.Pdf,
                ".docx" or ".docm" => DocumentKind.Word,
                ".xlsx" or ".xlsm" => DocumentKind.Excel,
                ".csv" or ".tsv" => DocumentKind.Csv,
                ".json" => DocumentKind.Json,
                ".md" or ".markdown" => DocumentKind.Markdown,
                ".html" or ".htm" => DocumentKind.Html,
                ".txt" or ".log" => DocumentKind.Text,
                _ => DocumentKind.Unknown
            };
        }

        public static string Label(DocumentKind kind) => kind switch
        {
            DocumentKind.Pdf => "PDF",
            DocumentKind.Word => "Word",
            DocumentKind.Excel => "Excel",
            DocumentKind.Csv => "CSV",
            DocumentKind.Json => "JSON",
            DocumentKind.Markdown => "Markdown",
            DocumentKind.Html => "HTML",
            DocumentKind.Text => Loc.T("Texto"),
            _ => Loc.T("Desconocido")
        };

        /// <summary>Etiqueta corta para el chip del archivo (PDF, DOCX, XLSX...).</summary>
        public static string ExtensionLabel(string path)
            => Path.GetExtension(path).TrimStart('.').ToUpperInvariant();

        public static IReadOnlyList<ConversionTarget> Targets(DocumentKind kind) => kind switch
        {
            DocumentKind.Pdf => new[] { Txt, Markdown, Docx },
            DocumentKind.Word => new[] { Txt, Markdown },
            DocumentKind.Excel => new[] { Csv, Json, Markdown, Html, Docx },
            DocumentKind.Csv => new[] { Json, Markdown, Html, Xlsx, Docx },
            DocumentKind.Json => new[] { Csv, Markdown, Html, Xlsx, Docx },
            DocumentKind.Markdown => new[] { Html, Txt, Docx },
            DocumentKind.Text => new[] { Markdown, Html, Docx },
            _ => Array.Empty<ConversionTarget>()
        };

        public static bool IsSupported(DocumentKind kind) => Targets(kind).Count > 0;

        public static string UnsupportedReason(string path)
        {
            var extension = Path.GetExtension(path).ToLowerInvariant();
            return extension switch
            {
                ".doc" => Loc.T("Los .doc antiguos no se pueden leer. Ábrelo en Word y guárdalo como .docx."),
                ".xls" => Loc.T("Los .xls antiguos no se pueden leer. Guárdalo como .xlsx."),
                ".ppt" or ".pptx" => Loc.T("PowerPoint todavía no está soportado."),
                ".html" or ".htm" => Loc.T("HTML está soportado como salida, no como entrada."),
                _ => Loc.F("Formato {0} no soportado.", extension)
            };
        }

        public static string SupportedExtensionsText
            => "PDF · Word · Excel · CSV · JSON · Markdown · TXT";
    }
}
