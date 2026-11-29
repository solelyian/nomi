namespace Nomi;

public sealed partial record PhraseWords
{
    private static readonly PhraseWords Italian = new()
    {
        Today = @"\boggi\b",
        Tomorrow = @"\bdomani\b",
        AfterTomorrow = @"\bdopodomani\b",
        NextWeek = @"\b(?:la\s+)?(?:settimana\s+prossima|prossima\s+settimana)\b",
        InDays = @"\b(?:tra|fra)\s+(?<n>\d{1,3})\s+(?:giorni|(?<w>settimane?))\b",
        InTime = @"\b(?:tra|fra)\s+(?<n>\d{1,3})\s+(?:(?<hr>or[ae])|minut[oi]|min)\b|\b(?:tra|fra)\s+(?<half>mezz['’]ora)\b|\b(?:tra|fra)\s+(?<one>un['’]ora)\b",
        Clock = @"\b(?:alle|verso\s+le|entro\s+le|all['’])\s*(?<h>\d{1,2})(?:[:.](?<m>\d{2}))?(?!\d)",
        Weekdays = ["domenica", "lunedì|lunedi", "martedì|martedi", "mercoledì|mercoledi", "giovedì|giovedi", "venerdì|venerdi", "sabato"],
        Named = @"\b(?:(?:il|di|questo|questa|entro|prossimo|prossima)\s+)?{wd}(?:\s+prossim[oa])?(?!\p{L})",
        Months = ["gennaio", "febbraio", "marzo", "aprile", "maggio", "giugno", "luglio", "agosto", "settembre", "ottobre", "novembre", "dicembre"],
        Dates = [@"\b(?:il\s+|l['’])?(?<d>\d{1,2})\s+{mon}(?:\s+(?<y>\d{4}))?\b"],
        BeforeLunch = @"\bprima\s+(?:di\s+|del\s+)?pranzo\b|\bprima\s+di\s+mezzogiorno\b",
        AfterLunch = @"\bdopo\s+(?:il\s+)?pranzo\b",
        Afternoon = @"\b(?:nel|di|questo|il)\s+pomeriggio\b|\bpomeriggio\b",
        DayEnd = @"\b(?:a|alla)\s+fine\s+(?:della\s+)?giornata\b|\bfine\s+giornata\b|\bstasera\b|\bin\s+serata\b|\bdi\s+sera\b",
        DayStart = @"\b(?:a|all['’])\s*inizio\s+(?:della\s+)?giornata\b|\bper\s+prima\s+cosa\b",
        Morning = @"\b(?:stamattina|stamani)\b|\b(?:in|di|la|questa)\s+mattin(?:a|ata)\b",
        Noon = @"\b(?:a\s+)?mezzogiorno\b",
        DueLead = @"entro|prima\s+di|per",
        DurationLead = @"per|circa",
        MinuteUnit = @"min(?:uti|uto)?\b",
        HourUnit = @"or[ae]\b",
        Durations =
        [
            (@"\bun['’]ora\s+e\s+mezz[ao]\b", 90),
            (@"\btre\s+quarti\s+d['’]ora\b", 45),
            (@"\bmezz['’]ora\b", 30),
            (@"\bun\s+quarto\s+d['’]ora\b", 15),
            (@"\bdue\s+ore\b", 120),
            (@"\bun['’]ora\b", 60)
        ],
        Recurrence = @"\bogni\s+(?:giorno|settimana|mese|mattina|sera|lunedì|lunedi|martedì|martedi|mercoledì|mercoledi|giovedì|giovedi|venerdì|venerdi|sabato|domenica)(?!\p{L})|\btutti\s+i\s+(?:giorni|lunedì|martedì|mercoledì|giovedì|venerdì|sabati)(?!\p{L})|\b(?:quotidianamente|settimanalmente|mensilmente)\b",
        Temporal = @"\b(?:giorn[oi]|settiman[ae]|mes[ei]|ann[oi]|mattin[ao]|sera|notte|or[ae]|minut[oi]|prossim[oaie]|ultim[oaie]|fine|inizio|mezzogiorno|presto|tardi|weekend)\b",
        Dangling = @"a|il|lo|la|le|di|del|della|per|entro|e|alle|in|al",
        Connector = @"e|poi",
        Triggers = new Dictionary<string, string>
        {
            [Nomi.Triggers.AfterMeeting] = @"\b(?:dopo|alla\s+fine\s+de)(?:l|lla)?\s+(?:mia\s+|la\s+|una\s+|ogni\s+)?(?:prima\s+)?riunione\b",
            [Nomi.Triggers.AfterLunch] = @"\bdopo\s+(?:il\s+)?pranzo\b|\bnel\s+pomeriggio\b",
            [Nomi.Triggers.TaskDone] = @"\bquando\s+(?:finisco|completo|termino)\s+(?:un|ogni|il\s+mio)\s+compito\b|\bdopo\s+(?:ogni|un)\s+compito\b",
            [Nomi.Triggers.FocusDone] = @"\bdopo\s+(?:ogni|una|la\s+mia)\s+sessione\s+(?:di\s+)?focus\b",
            [Nomi.Triggers.BreakReturn] = @"\b(?:al\s+rientro|quando\s+torno)\s+da(?:lla|\s+una)?\s+pausa\b|\bdopo\s+(?:ogni|una|la\s+mia)\s+pausa\b",
            [Nomi.Triggers.DayEnd] = @"\b(?:a|alla)\s+fine\s+(?:della\s+)?giornata\b|\bprima\s+di\s+andare\s+via\b|\bdi\s+sera\b",
            [Nomi.Triggers.DayStart] = @"\b(?:a|all['’])\s*inizio\s+(?:della\s+)?giornata\b|\bappena\s+arrivo\b|\bogni\s+mattina\b|\bdi\s+mattina\b"
        },
        RoutineDay = @"\b(?:(?:ogni|tutti\s+i|il|di)\s+)?{wd}(?!\p{L})(?:\s*(?:,|e)\s*)?",
        EveryDay = @"\b(?:ogni\s+giorno|tutti\s+i\s+giorni|nei\s+giorni\s+feriali)\b",
        RoutineLead = @"ricordami\s+di\s+|(?:e|poi)\s+",
        Separator = @"\s+e\s+poi\s+|,\s*poi\s+|\s+poi\s+|,\s*quindi\s+"
    };
}
