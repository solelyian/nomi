using System.Globalization;

namespace Nomi;

public sealed record Language(
    string Code,
    string Name,
    string English,
    string Locale,
    string Prompt,
    string Whisper,
    string Voice,
    string Font,
    bool Rtl)
{
    public CultureInfo Culture
    {
        get
        {
            if (Code == "es-419")
            {
                var current = CultureInfo.CurrentCulture;
                if (current.Name.StartsWith("es-", StringComparison.OrdinalIgnoreCase) && current.Name != "es-ES") return current;
            }
            var culture = CultureInfo.GetCultureInfo(Locale);
            if (culture.DateTimeFormat.Calendar is GregorianCalendar) return culture;
            var gregorian = (CultureInfo)culture.Clone();
            gregorian.DateTimeFormat.Calendar = new GregorianCalendar();
            return gregorian;
        }
    }

    private bool WeekdayLast => Code is "ja" or "ko" or "zh-Hans" or "zh-Hant";

    private bool WeekdayComma => Code is "en" or "de" or "es" or "es-419" or "pt-PT" or "pt-BR";

    public string MonthDay(DateTimeOffset value, bool abbreviated = false)
    {
        var culture = Culture;
        var pattern = culture.DateTimeFormat.MonthDayPattern;
        if (abbreviated) pattern = pattern.Replace("MMMM", "MMM");
        return value.ToString(pattern, culture);
    }

    public string Day(DateTimeOffset value)
    {
        var weekday = value.ToString("dddd", Culture);
        return WeekdayLast ? $"{MonthDay(value)} {weekday}" : WeekdayComma ? $"{weekday}, {MonthDay(value)}" : $"{weekday} {MonthDay(value)}";
    }

    public string MonthDayTime(DateTimeOffset value) => $"{MonthDay(value)}, {value.ToString("t", Culture)}";

    public string Short => Code switch
    {
        "es-419" => "ES-LA",
        "pt-PT" => "PT",
        "pt-BR" => "PT-BR",
        "zh-Hans" => "简",
        "zh-Hant" => "繁",
        _ => Code.ToUpperInvariant()
    };

    public bool DecimalComma => Culture.NumberFormat.NumberDecimalSeparator == ",";

    public bool MonthFirst
    {
        get
        {
            var pattern = Culture.DateTimeFormat.ShortDatePattern;
            int month = pattern.IndexOf('M'), day = pattern.IndexOf('d');
            return month >= 0 && day >= 0 && month < day;
        }
    }
}

public static class Languages
{
    public const string Default = "fr";

    public static readonly Language[] All =
    [
        new("fr", "Français", "French", "fr-FR", "fr", "fr", "fr", "", false),
        new("en", "English", "English", "en-US", "en", "en", "en", "", false),
        new("es", "Español (España)", "Spanish as spoken in Spain", "es-ES", "en", "es", "es-ES", "", false),
        new("es-419", "Español (Latinoamérica)", "Latin American Spanish", "es-419", "en", "es", "es-MX", "", false),
        new("de", "Deutsch", "German", "de-DE", "en", "de", "de", "", false),
        new("it", "Italiano", "Italian", "it-IT", "en", "it", "it", "", false),
        new("pt-PT", "Português (Portugal)", "European Portuguese", "pt-PT", "en", "pt", "pt-PT", "", false),
        new("pt-BR", "Português (Brasil)", "Brazilian Portuguese", "pt-BR", "en", "pt", "pt-BR", "", false),
        new("zh-Hans", "中文（简体）", "Simplified Chinese", "zh-CN", "en", "zh", "zh-CN", "Microsoft YaHei UI", false),
        new("zh-Hant", "中文（繁體）", "Traditional Chinese", "zh-TW", "en", "zh", "zh-TW", "Microsoft JhengHei UI", false),
        new("ja", "日本語", "Japanese", "ja-JP", "en", "ja", "ja", "Yu Gothic UI", false),
        new("ko", "한국어", "Korean", "ko-KR", "en", "ko", "ko", "Malgun Gothic", false),
        new("fi", "Suomi", "Finnish", "fi-FI", "en", "fi", "fi", "", false),
        new("nb", "Norsk bokmål", "Norwegian Bokmål", "nb-NO", "en", "no", "nb", "", false),
        new("ar", "العربية", "Arabic", "ar-SA", "en", "ar", "ar", "Segoe UI", true)
    ];

    public static bool Known(string code) => All.Any(language => language.Code == code);

    public static Language Get(string code) =>
        All.FirstOrDefault(language => language.Code == code) ?? All[0];

    public static int IndexOf(string code) => Math.Max(0, Array.FindIndex(All, language => language.Code == code));

    public static string[] Names => [.. All.Select(language => language.Name)];

    public static bool French(string code) => Get(code).Prompt == "fr";
}
