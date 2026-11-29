namespace Nomi;

public sealed partial record PhraseWords
{
    private static readonly PhraseWords German = new()
    {
        Today = @"\bheute\b",
        Tomorrow = @"\bmorgen\b",
        AfterTomorrow = @"\bübermorgen\b",
        NextWeek = @"\b(?:nächste|kommende)\s+Woche\b",
        InDays = @"\bin\s+(?<n>\d{1,3})\s+(?:Tagen|(?<w>Wochen?))\b",
        InTime = @"\bin\s+(?<n>\d{1,3})\s+(?:(?<hr>Stunden?|Std\.?)|Minuten?|Min\.?)(?!\p{L})|\bin\s+(?<half>einer\s+halben\s+Stunde)\b|\bin\s+(?<one>einer\s+Stunde)\b",
        Clock = @"\b(?:um\s+|gegen\s+|bis\s+)?(?<h>\d{1,2})(?:[:.](?<m>\d{2}))?\s*Uhr\b",
        Weekdays = ["Sonntag", "Montag", "Dienstag", "Mittwoch", "Donnerstag", "Freitag", "Samstag|Sonnabend"],
        Named = @"\b(?:(?:am|bis|diesen|nächsten|kommenden)\s+)?{wd}\b",
        Months = ["Januar|Jänner", "Februar", "März|Maerz", "April", "Mai", "Juni", "Juli", "August", "September", "Oktober", "November", "Dezember"],
        Dates =
        [
            @"\b(?:am\s+)?(?<d>\d{1,2})\.?\s*{mon}(?:\s+(?<y>\d{4}))?\b",
            @"\b(?:am\s+)?(?<d>\d{1,2})\.(?<mn>\d{1,2})\.(?:(?<y>\d{4}|\d{2})(?![\d.]))?"
        ],
        BeforeLunch = @"\bvor\s+(?:dem\s+)?Mittag(?:essen)?\b|\bvor\s+der\s+Mittagspause\b",
        AfterLunch = @"\bnach\s+(?:dem\s+)?Mittag(?:essen)?\b|\bnach\s+der\s+Mittagspause\b",
        Afternoon = @"\bam\s+Nachmittag\b|\bnachmittags?\b",
        DayEnd = @"\b(?:am\s+)?Ende\s+des\s+Tages\b|\b(?:am\s+)?Tagesende\b|\b(?:vor|zum)\s+Feierabend\b|\bheute\s+Abend\b|\bam\s+Abend\b|\babends\b",
        DayStart = @"\b(?:zu|am)\s+(?:Beginn\s+des\s+Tages|Tagesbeginn)\b|\bgleich\s+morgens\b|\bals\s+Erstes\b",
        Morning = @"\bam\s+(?:Morgen|Vormittag)\b|\bmorgens\b|\bvormittags\b|\bfrüh\b",
        Noon = @"\b(?:um|zu|gegen)\s+Mittag\b|\bmittags\b",
        DueLead = @"bis(?:\s+(?:zum|am))?|vor|spätestens(?:\s+am)?",
        DurationLead = @"für|etwa|ca\.|rund",
        MinuteUnit = @"Min(?:uten?)?\.?(?!\p{L})",
        HourUnit = @"(?:Std\.?|Stunden?)(?!\p{L})",
        Durations =
        [
            (@"\b(?:anderthalb|eineinhalb)\s+Stunden\b", 90),
            (@"\beine\s+Dreiviertelstunde\b|\bdrei\s+Viertelstunden\b", 45),
            (@"\beine\s+halbe\s+Stunde\b", 30),
            (@"\beine\s+Viertelstunde\b", 15),
            (@"\bzwei\s+Stunden\b", 120),
            (@"\beine\s+Stunde\b", 60)
        ],
        Recurrence = @"\b(?:jeden|jede|jedes|jedem)\s+(?:Tag|Woche|Monat|Morgen|Abend|Montag|Dienstag|Mittwoch|Donnerstag|Freitag|Samstag|Sonntag)\b|\b(?:täglich|wöchentlich|monatlich|montags|dienstags|mittwochs|donnerstags|freitags|samstags|sonntags)\b",
        Temporal = @"\b(?:Tage?n?|Wochen?|Monate?n?|Jahre?n?|Morgen|Abend|Nacht|Stunden?|Minuten?|nächste[nrs]?|letzte[nrs]?|Ende|Anfang|Mittag|Wochenende|bald|später|früh|demnächst)\b",
        Dangling = @"am|um|bis|vor|zum|zur|für|und|im|nach|gegen",
        Connector = @"und|dann",
        Triggers = new Dictionary<string, string>
        {
            [Nomi.Triggers.AfterMeeting] = @"\bnach\s+(?:meinem|dem|einem|jedem)\s+(?:ersten\s+)?(?:Meeting|Termin|Besprechung)\b",
            [Nomi.Triggers.AfterLunch] = @"\bnach\s+(?:dem\s+)?Mittag(?:essen)?\b|\bnach\s+der\s+Mittagspause\b|\bam\s+Nachmittag\b|\bnachmittags\b",
            [Nomi.Triggers.TaskDone] = @"\b(?:wenn|sobald)\s+ich\s+(?:eine|jede|meine)\s+Aufgabe\s+(?:abschließe|erledige|beende)\b|\bnach\s+(?:jeder|einer|meiner)\s+Aufgabe\b",
            [Nomi.Triggers.FocusDone] = @"\bnach\s+(?:jeder|einer|meiner)\s+Fokus(?:sitzung|-Sitzung|zeit)?\b",
            [Nomi.Triggers.BreakReturn] = @"\b(?:wenn\s+ich\s+)?(?:aus|von)\s+der\s+Pause\s+zurück(?:komme)?\b|\bnach\s+(?:jeder|einer|meiner)\s+Pause\b",
            [Nomi.Triggers.DayEnd] = @"\b(?:am\s+)?(?:Tagesende|Ende\s+des\s+Tages)\b|\b(?:vor\s+dem|zum)\s+Feierabend\b|\bvor\s+dem\s+Gehen\b|\babends\b|\bam\s+Abend\b",
            [Nomi.Triggers.DayStart] = @"\b(?:zu|am)\s+(?:Tagesbeginn|Beginn\s+des\s+Tages|Arbeitsbeginn)\b|\bbeim\s+Ankommen\b|\b(?:jeden|am)\s+Morgen\b|\bmorgens\b"
        },
        RoutineDay = @"\b(?:(?:jeden|jedem|am|immer)\s+)?{wd}s?\b(?:\s*(?:,|und)\s*)?",
        EveryDay = @"\b(?:jeden\s+Tag|täglich|werktags|an\s+Werktagen)\b",
        RoutineLead = @"erinnere\s+mich\s+(?:daran\s+)?,?\s*|(?:und|dann)\s+",
        Separator = @",\s*dann\s+|\s+dann\s+|,\s*danach\s+|\s+und\s+danach\s+"
    };
}
