namespace Nomi;

// Words that the task and routine sentence readers know beyond French and English, which they always read.
// Each fragment carries its own word boundaries: Chinese, Japanese and Korean have no spaces between words.
public sealed partial record PhraseWords
{
    public string? Today { get; init; }
    public string? Tomorrow { get; init; }
    public string? AfterTomorrow { get; init; }
    public string? NextWeek { get; init; }
    // Groups: n, w (weeks).
    public string? InDays { get; init; }
    // Groups: n, hr (hours), half, one.
    public string? InTime { get; init; }
    // Groups: h, m, half, am, pm.
    public string? Clock { get; init; }
    // Sunday to Saturday.
    public string[]? Weekdays { get; init; }
    // {wd} is replaced by the weekdays; group nx marks next week's day.
    public string? Named { get; init; }
    public string[]? Months { get; init; }
    // {mon} is replaced by the months; groups d, mn (month number), y.
    public string[] Dates { get; init; } = [];
    public string? BeforeLunch { get; init; }
    public string? AfterLunch { get; init; }
    public string? Afternoon { get; init; }
    public string? DayEnd { get; init; }
    public string? DayStart { get; init; }
    public string? Morning { get; init; }
    public string? Noon { get; init; }
    public string? DueLead { get; init; }
    public string? DurationLead { get; init; }
    public string? MinuteUnit { get; init; }
    public string? HourUnit { get; init; }
    public (string Pattern, int Minutes)[] Durations { get; init; } = [];
    public string? Recurrence { get; init; }
    public string? Temporal { get; init; }
    public string? Dangling { get; init; }
    public string? Connector { get; init; }

    public IReadOnlyDictionary<string, string> Triggers { get; init; } = new Dictionary<string, string>();
    // {wd} is replaced by the weekdays.
    public string? RoutineDay { get; init; }
    public string? EveryDay { get; init; }
    public string? RoutineLead { get; init; }
    public string? Separator { get; init; }

    public string? WithWeekdays(string? template) =>
        template is null || Weekdays is null ? null
            : template.Replace("{wd}", "(?:" + string.Join("|", Weekdays.Select((day, index) => $"(?<d{index}>{day})")) + ")");

    public string WithMonths(string template) =>
        Months is null ? template
            : template.Replace("{mon}", "(?:" + string.Join("|", Months.Select((month, index) => $"(?<m{index + 1}>{month})")) + ")");

    public static string Ascii(string digits) =>
        new([.. digits.Select(c => char.IsDigit(c) ? (char)('0' + (int)char.GetNumericValue(c)) : c)]);

    public static readonly PhraseWords None = new();

    public static PhraseWords For(string language) => language switch
    {
        "de" => German,
        "es" or "es-419" => Spanish,
        "it" => Italian,
        "pt-PT" or "pt-BR" => Portuguese,
        "fi" => Finnish,
        "nb" => Norwegian,
        "ja" => Japanese,
        "zh-Hans" or "zh-Hant" => Chinese,
        "ko" => Korean,
        "ar" => Arabic,
        _ => None
    };
}
