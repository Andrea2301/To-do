using DoItNow.Localization;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Xunit;

namespace DoItNow.Tests;

public class LocalizationTests
{
    private static IReadOnlyDictionary<string, string> EnglishMap()
    {
        var type = typeof(LocalizationService).Assembly
            .GetType("DoItNow.Localization.EnglishStrings", throwOnError: true)!;
        var field = type.GetField("Map", BindingFlags.Public | BindingFlags.Static)!;
        return (IReadOnlyDictionary<string, string>)field.GetValue(null)!;
    }

    [Fact]
    public void EnglishDictionary_HasNoEmptyTranslations()
    {
        var map = EnglishMap();

        Assert.NotEmpty(map);
        Assert.All(map, pair =>
        {
            Assert.False(string.IsNullOrWhiteSpace(pair.Key));
            Assert.False(string.IsNullOrWhiteSpace(pair.Value));
        });
    }

    [Fact]
    public void Translate_InSpanish_ReturnsSourceUnchanged()
    {
        LocalizationService.Instance.SetLanguage(LocalizationService.Spanish);
        try
        {
            Assert.Equal("Guardar", LocalizationService.Translate("Guardar"));
            Assert.Equal("Cadena sin traducir", LocalizationService.Translate("Cadena sin traducir"));
        }
        finally
        {
            LocalizationService.Instance.SetLanguage(LocalizationService.Spanish);
        }
    }

    [Fact]
    public void Translate_InEnglish_UsesDictionaryAndFallsBackToSpanish()
    {
        LocalizationService.Instance.SetLanguage(LocalizationService.English);
        try
        {
            Assert.Equal("Save", LocalizationService.Translate("Guardar"));
            Assert.Equal("Cadena sin traducir", LocalizationService.Translate("Cadena sin traducir"));
            Assert.Equal(string.Empty, LocalizationService.Translate(null));
        }
        finally
        {
            LocalizationService.Instance.SetLanguage(LocalizationService.Spanish);
        }
    }

    [Fact]
    public void Loc_F_FormatsTranslatedPlaceholders()
    {
        LocalizationService.Instance.SetLanguage(LocalizationService.English);
        try
        {
            Assert.Equal("Theme Dark enabled", Loc.F("Tema {0} activado", "Dark"));
        }
        finally
        {
            LocalizationService.Instance.SetLanguage(LocalizationService.Spanish);
        }
    }

    [Fact]
    public void SetLanguage_AcceptsIdOrDisplayNameAndFallsBackToSpanish()
    {
        try
        {
            LocalizationService.Instance.SetLanguage("English");
            Assert.True(LocalizationService.Instance.IsEnglish);

            LocalizationService.Instance.SetLanguage("en");
            Assert.True(LocalizationService.Instance.IsEnglish);

            LocalizationService.Instance.SetLanguage("fr");
            Assert.Equal(LocalizationService.Spanish, LocalizationService.Instance.Language);
        }
        finally
        {
            LocalizationService.Instance.SetLanguage(LocalizationService.Spanish);
        }
    }

    [Fact]
    public void EnglishDictionary_KeysAreUnique()
    {
        var map = EnglishMap();
        Assert.Equal(map.Count, map.Keys.Distinct().Count());
    }
}
