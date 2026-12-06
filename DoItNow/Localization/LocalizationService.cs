using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Globalization;
using System.Linq;

namespace DoItNow.Localization
{
    /// <summary>Idioma disponible en la interfaz.</summary>
    public sealed class LanguageInfo
    {
        public LanguageInfo(string id, string displayName)
        {
            Id = id;
            DisplayName = displayName;
        }

        public string Id { get; }
        public string DisplayName { get; }

        public override string ToString() => DisplayName;
    }

    /// <summary>
    /// Traduce la interfaz sin claves inventadas: el texto en español es la clave
    /// y el diccionario inglés lo sustituye. Si falta una traducción se muestra el
    /// español, así que la app nunca queda con claves crudas en pantalla.
    /// </summary>
    public sealed class LocalizationService : INotifyPropertyChanged
    {
        public const string Spanish = "es";
        public const string English = "en";
        public const string DefaultLanguage = Spanish;

        public static LocalizationService Instance { get; } = new();

        public static IReadOnlyList<LanguageInfo> Languages { get; } = new[]
        {
            new LanguageInfo(Spanish, "Español"),
            new LanguageInfo(English, "English")
        };

        private string _language = DefaultLanguage;

        private LocalizationService()
        {
            ApplyCulture();
        }

        public string Language => _language;
        public bool IsEnglish => string.Equals(_language, English, StringComparison.Ordinal);

        public event EventHandler? LanguageChanged;
        public event PropertyChangedEventHandler? PropertyChanged;

        public static LanguageInfo? Find(string? value)
        {
            if (string.IsNullOrWhiteSpace(value)) return null;

            var normalized = value.Trim();
            return Languages.FirstOrDefault(l =>
                string.Equals(l.Id, normalized, StringComparison.OrdinalIgnoreCase) ||
                string.Equals(l.DisplayName, normalized, StringComparison.OrdinalIgnoreCase));
        }

        /// <summary>Aplica un idioma por id o nombre visible. Si no se reconoce, usa español.</summary>
        public void SetLanguage(string? id)
        {
            var target = Find(id)?.Id ?? DefaultLanguage;
            var changed = !string.Equals(target, _language, StringComparison.Ordinal);

            _language = target;
            ApplyCulture();

            if (!changed) return;

            Loc.RefreshAll();
            LanguageChanged?.Invoke(this, EventArgs.Empty);
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Language)));
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(IsEnglish)));
        }

        /// <summary>Traduce un texto. En español devuelve el original.</summary>
        public static string Translate(string? source)
        {
            if (string.IsNullOrEmpty(source)) return source ?? string.Empty;
            if (!Instance.IsEnglish) return source;

            return EnglishStrings.Map.TryGetValue(source, out var value) && !string.IsNullOrWhiteSpace(value)
                ? value
                : source;
        }

        private void ApplyCulture()
        {
            var culture = CultureInfo.GetCultureInfo(IsEnglish ? "en-US" : "es-ES");
            CultureInfo.CurrentCulture = culture;
            CultureInfo.CurrentUICulture = culture;
        }
    }
}
