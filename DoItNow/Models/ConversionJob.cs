using CommunityToolkit.Mvvm.ComponentModel;
using DoItNow.Localization;
using DoItNow.Services.Conversion;
using System;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;

namespace DoItNow.Models
{
    /// <summary>Archivo en la cola del convertidor.</summary>
    public partial class ConversionJob : ObservableObject
    {
        private bool _inspected;

        public ConversionJob(string fullPath)
        {
            FullPath = fullPath;
            Kind = DocumentFormats.Detect(fullPath);
            ExtensionLabel = DocumentFormats.ExtensionLabel(fullPath);
            SizeLabel = FormatSize(fullPath);
            Targets = new ObservableCollection<ConversionTarget>(DocumentFormats.Targets(Kind));
            SelectedTarget = Targets.FirstOrDefault();
            Info = DocumentInfo.Empty(Kind);
        }

        public string FullPath { get; }
        public string FileName => Path.GetFileName(FullPath);
        public string ExtensionLabel { get; }
        public DocumentKind Kind { get; }
        public string KindLabel => DocumentFormats.Label(Kind);
        public string SizeLabel { get; }
        public ObservableCollection<ConversionTarget> Targets { get; }

        /// <summary>Metadatos del archivo; se cargan la primera vez que se inspecciona.</summary>
        [ObservableProperty]
        private DocumentInfo _info;

        public ObservableCollection<DocumentInfoItem> InfoItems { get; } = new();
        public ObservableCollection<string> AvailableSheets { get; } = new();

        [ObservableProperty]
        private string _pageRangeText = string.Empty;

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(HasPageRangeError))]
        private string _pageRangeError = string.Empty;

        [ObservableProperty]
        private string? _selectedSheet;

        /// <summary>0 = automático, 1 = coma, 2 = punto y coma, 3 = tabulador, 4 = barra vertical.</summary>
        [ObservableProperty]
        private int _csvDelimiterIndex;

        /// <summary>0 = automática, 1 = UTF-8, 2 = UTF-16 LE, 3 = Windows-1252.</summary>
        [ObservableProperty]
        private int _csvEncodingIndex;

        public bool HasPageRangeError => !string.IsNullOrWhiteSpace(PageRangeError);
        public bool SupportsPageRange => Kind == DocumentKind.Pdf;
        public bool SupportsSheetSelection => AvailableSheets.Count > 1;
        public bool SupportsCsvOptions => Kind == DocumentKind.Csv;

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(Subtitle))]
        private ConversionTarget? _selectedTarget;

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(Subtitle))]
        private string _status = Loc.T("En cola");

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(Subtitle))]
        private bool _isBusy;

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(Subtitle))]
        private bool _isDone;

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(Subtitle))]
        private bool _isError;

        [ObservableProperty]
        private string? _outputPath;

        [ObservableProperty]
        private string _preview = string.Empty;

        public string Subtitle
        {
            get
            {
                if (IsBusy) return Loc.T("Convirtiendo…");
                if (IsError) return Status;
                if (IsDone) return Loc.F("Listo · {0}", Path.GetFileName(OutputPath));
                return $"{SizeLabel} · {KindLabel}";
            }
        }

        public bool IsNotBusy => !IsBusy;

        /// <summary>
        /// Carga metadatos una sola vez. Se llama al seleccionar el archivo y antes
        /// de convertir, para que los archivos no seleccionados no paguen el coste.
        /// </summary>
        public void EnsureInspected()
        {
            if (_inspected) return;

            Info = DocumentInspector.Inspect(FullPath);

            AvailableSheets.Clear();
            foreach (var sheet in Info.SheetNames)
                AvailableSheets.Add(sheet);

            SelectedSheet = AvailableSheets.FirstOrDefault();

            _inspected = true;

            RefreshInfoItems();
            ValidatePageRange();

            OnPropertyChanged(nameof(SupportsSheetSelection));
        }

        /// <summary>
        /// Al cambiar de hoja se recalculan filas y columnas para que el inspector
        /// no siga describiendo la primera hoja del libro.
        /// </summary>
        partial void OnSelectedSheetChanged(string? value)
        {
            if (!_inspected || Kind != DocumentKind.Excel || string.IsNullOrEmpty(value)) return;

            try
            {
                var table = ExcelSheetReader.Read(FullPath, value);

                Info = Info with
                {
                    RowCount = table.Rows.Count,
                    ColumnCount = Math.Max(
                        table.Headers.Count,
                        table.Rows.Count == 0 ? 0 : table.Rows.Max(row => row.Length))
                };

                RefreshInfoItems();
            }
            catch
            {
                // La inspección nunca debe bloquear la conversión.
            }
        }

        public void RefreshInfoItems()
        {
            InfoItems.Clear();

            foreach (var item in Info.BuildItems())
                InfoItems.Add(item);
        }

        /// <summary>Opciones efectivas para este archivo, ya validadas.</summary>
        public ConversionOptions BuildOptions()
        {
            EnsureInspected();
            ValidatePageRange();

            if (HasPageRangeError)
                throw new InvalidOperationException(PageRangeError);

            return new ConversionOptions
            {
                PageRange = SupportsPageRange ? PageRangeText : null,
                SheetName = SelectedSheet,
                CsvDelimiter = SupportsCsvOptions ? DelimiterFor(CsvDelimiterIndex) : null,
                CsvEncoding = SupportsCsvOptions ? EncodingFor(CsvEncodingIndex) : null
            };
        }

        private static char? DelimiterFor(int index) => index switch
        {
            1 => ',',
            2 => ';',
            3 => '\t',
            4 => '|',
            _ => null
        };

        private static string? EncodingFor(int index) => index switch
        {
            1 => "UTF-8",
            2 => "UTF-16 LE",
            3 => "Windows-1252",
            _ => null
        };

        partial void OnPageRangeTextChanged(string value) => ValidatePageRange();

        private void ValidatePageRange()
        {
            if (!SupportsPageRange)
            {
                PageRangeError = string.Empty;
                return;
            }

            PageRangeError = PageSelection.TryParse(PageRangeText, Info.PageCount ?? 0, out _, out var error)
                ? string.Empty
                : error ?? Loc.T("Rango de páginas no válido.");
        }

        /// <summary>Recalcula la etiqueta de formato y el subtítulo tras cambiar de idioma.</summary>
        public void RefreshLocalization()
        {
            OnPropertyChanged(nameof(KindLabel));
            OnPropertyChanged(nameof(Subtitle));

            foreach (var target in Targets)
                target.RefreshLocalization();

            OnPropertyChanged(nameof(Targets));

            RefreshInfoItems();
            ValidatePageRange();
        }

        private static string FormatSize(string path)
        {
            try
            {
                return SizeFormatter.Format(new FileInfo(path).Length);
            }
            catch
            {
                return "—";
            }
        }
    }
}
