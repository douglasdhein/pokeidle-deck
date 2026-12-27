using System.Globalization;
using System.Windows.Data;
using System.Windows.Markup;
using PokeIdleDeck.Models;

namespace PokeIdleDeck;

// The deck owns one WPF dispatcher. Keep its UI culture separate from game data,
// JSON, and the operating system culture used by other threads.
public sealed partial class Ui : Observable
{
    [ThreadStatic] private static Ui? _text;
    public static Ui Text => _text ??= new Ui();
    private AppLanguage _language = AppLanguage.English;
    private Ui() { }

    internal static void SetLanguage(AppLanguage language)
    {
        if (Text._language == language) return;
        Text._language = language;
        Text.Notify(string.Empty);
    }

    public bool IsPortuguese => _language == AppLanguage.Portuguese;
    public bool IsEnglish => _language == AppLanguage.English;
    public static string Choose(string portuguese, string english) => Text.IsPortuguese ? portuguese : english;
    public static CultureInfo Culture => CultureInfo.GetCultureInfo(Choose("pt-BR", "en-US"));
    public XmlLanguage LanguageTag => XmlLanguage.GetLanguage(Culture.Name);
    public string LanguageCode => Choose("PT", "EN");
    public string LanguageMenu => Choose("Idioma do aplicativo", "App language");
    public string LayoutGrid => Choose("Grade", "Grid");
    public string LayoutColumns => Choose("Colunas", "Columns");
    public string LayoutFocus => Choose("Foco", "Focus");
}

// Binding updates text in place, including templates, tooltips and open windows.
public sealed class TrExtension : Binding
{
    public TrExtension(string property) : base(property)
    {
        Source = Ui.Text;
        Mode = BindingMode.OneWay;
    }
}
