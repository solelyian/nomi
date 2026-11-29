namespace Nomi;

public sealed partial record PhraseWords
{
    private static readonly PhraseWords Finnish = new()
    {
        Today = @"\btänään\b",
        Tomorrow = @"\bhuomenna\b",
        AfterTomorrow = @"\bylihuomenna\b",
        NextWeek = @"\bensi\s+viikolla\b|\bensi\s+viikko\b",
        InDays = @"\b(?<n>\d{1,3})\s+(?:päivän|(?<w>viikon))\s+(?:päästä|kuluttua)\b",
        InTime = @"\b(?<n>\d{1,3})\s+(?:(?<hr>tunnin)|minuutin)\s+(?:päästä|kuluttua)\b|\b(?<half>puolen\s+tunnin)\s+(?:päästä|kuluttua)\b|\b(?<one>tunnin)\s+(?:päästä|kuluttua)\b",
        Clock = @"\bklo\s*(?<h>\d{1,2})(?:[.:](?<m>\d{2}))?(?!\d)",
        Weekdays = ["sunnuntai(?:na|hin|sin)?", "maanantai(?:na|hin|sin)?", "tiistai(?:na|hin|sin)?", "keskiviikko(?:na|on|isin)?", "torstai(?:na|hin|sin)?", "perjantai(?:na|hin|sin)?", "lauantai(?:na|hin|sin)?"],
        Named = @"\b(?:ensi\s+)?{wd}(?:\s+mennessä)?\b",
        Months = ["tammikuu(?:ta)?", "helmikuu(?:ta)?", "maaliskuu(?:ta)?", "huhtikuu(?:ta)?", "toukokuu(?:ta)?", "kesäkuu(?:ta)?", "heinäkuu(?:ta)?", "elokuu(?:ta)?", "syyskuu(?:ta)?", "lokakuu(?:ta)?", "marraskuu(?:ta)?", "joulukuu(?:ta)?"],
        Dates =
        [
            @"\b(?<d>\d{1,2})\.\s*{mon}(?:\s+(?<y>\d{4}))?(?:\s+mennessä)?\b",
            @"(?<![\d.])(?<d>\d{1,2})\.(?<mn>\d{1,2})\.(?:(?<y>\d{4}|\d{2})(?![\d.]))?(?:\s+mennessä)?"
        ],
        BeforeLunch = @"\bennen\s+(?:lounasta|puoltapäivää)\b",
        AfterLunch = @"\blounaan\s+jälkeen\b",
        Afternoon = @"\biltapäivällä\b",
        DayEnd = @"\bpäivän\s+(?:päätteeksi|lopussa)\b|\billalla\b|\btänä\s+iltana\b|\bennen\s+lähtöä\b",
        DayStart = @"\bpäivän\s+alussa\b|\bheti\s+aamulla\b|\bensimmäiseksi\b",
        Morning = @"\baamulla\b|\baamupäivällä\b|\btänä\s+aamuna\b",
        Noon = @"\bkeskipäivällä\b|\bpuoliltapäivin\b",
        DurationLead = @"noin",
        MinuteUnit = @"min(?:uuttia|uutin|uutti)?\b",
        HourUnit = @"(?:tuntia|tunti|h)\b",
        Durations =
        [
            (@"\bpuolitoista\s+tuntia\b", 90),
            (@"\b(?:puoli\s+tuntia|puolen\s+tunnin)\b", 30),
            (@"\bvartin\b|\bvartti\b", 15),
            (@"\bkaksi\s+tuntia\b", 120),
            (@"\btunnin\b|\btunti\b", 60)
        ],
        Recurrence = @"\bjoka\s+(?:päivä|viikko|kuukausi|aamu|ilta|maanantai|tiistai|keskiviikko|torstai|perjantai|lauantai|sunnuntai)\b|\b(?:päivittäin|viikoittain|kuukausittain|maanantaisin|tiistaisin|keskiviikkoisin|torstaisin|perjantaisin|lauantaisin|sunnuntaisin)\b",
        Temporal = @"\b(?:päivä\w*|viiko\w*|viikk\w*|kuukau\w*|vuoden|vuosi|aamu\w*|ilta\w*|yöllä|tunti\w*|tunnin|minuut\w*|ensi|viime|pian|myöhemmin|aikaisin|viikonlop\w*)\b",
        Dangling = @"ja|klo|mennessä",
        Connector = @"ja|sitten",
        Triggers = new Dictionary<string, string>
        {
            [Nomi.Triggers.AfterMeeting] = @"\b(?:ensimmäisen\s+)?(?:palaverin|kokouksen)\s+jälkeen\b",
            [Nomi.Triggers.AfterLunch] = @"\blounaan\s+jälkeen\b|\biltapäivällä\b",
            [Nomi.Triggers.TaskDone] = @"\bkun\s+(?:saan|olen\s+saanut)\s+(?:tehtävän|jokaisen\s+tehtävän)\s+valmiiksi\b|\bjokaisen\s+tehtävän\s+jälkeen\b",
            [Nomi.Triggers.FocusDone] = @"\b(?:jokaisen\s+)?(?:fokus|keskittymis)(?:jakson|session)\s+jälkeen\b",
            [Nomi.Triggers.BreakReturn] = @"\bkun\s+palaan\s+tauolta\b|\btauolta\s+palattuani\b|\b(?:jokaisen\s+)?tauon\s+jälkeen\b",
            [Nomi.Triggers.DayEnd] = @"\bpäivän\s+(?:päätteeksi|lopussa)\b|\bennen\s+lähtöä\b|\billalla\b",
            [Nomi.Triggers.DayStart] = @"\bpäivän\s+alussa\b|\btöihin\s+tullessa\b|\bjoka\s+aamu\b|\baamulla\b"
        },
        RoutineDay = @"\b(?:(?:joka|aina)\s+)?{wd}\b(?:\s*(?:,|ja)\s*)?",
        EveryDay = @"\b(?:joka\s+päivä|päivittäin|arkisin|arkipäivisin)\b",
        RoutineLead = @"muistuta\s+minua\s+|(?:ja|sitten)\s+",
        Separator = @"\s+ja\s+sitten\s+|,\s*sitten\s+|\s+sitten\s+|,\s*sen\s+jälkeen\s+"
    };

    private static readonly PhraseWords Norwegian = new()
    {
        Today = @"\bi\s*dag\b",
        Tomorrow = @"\bi\s*morgen\b",
        AfterTomorrow = @"\b(?:i\s+)?overmorgen\b",
        NextWeek = @"\bneste\s+uke\b",
        InDays = @"\bom\s+(?<n>\d{1,3})\s+(?:dager|(?<w>uker?))\b",
        InTime = @"\bom\s+(?<n>\d{1,3})\s+(?:(?<hr>timer?)|minutter|min)\b|\bom\s+(?<half>en\s+halvtime|en\s+halv\s+time)\b|\bom\s+(?<one>en\s+time)\b",
        Clock = @"\b(?:kl\.?|klokka|klokken)\s*(?<h>\d{1,2})(?:[.:](?<m>\d{2}))?(?!\d)",
        Weekdays = ["søndag(?:er|en)?", "mandag(?:er|en)?", "tirsdag(?:er|en)?", "onsdag(?:er|en)?", "torsdag(?:er|en)?", "fredag(?:er|en)?", "lørdag(?:er|en)?"],
        Named = @"\b(?:(?:på|til|innen|neste|førstkommende)\s+)?{wd}\b",
        Months = ["januar", "februar", "mars", "april", "mai", "juni", "juli", "august", "september", "oktober", "november", "desember"],
        Dates =
        [
            @"\b(?:den\s+)?(?<d>\d{1,2})\.\s*{mon}(?:\s+(?<y>\d{4}))?\b",
            @"(?<![\d.])(?<d>\d{1,2})\.(?<mn>\d{1,2})\.(?:(?<y>\d{4}|\d{2})(?![\d.]))?"
        ],
        BeforeLunch = @"\bfør\s+lunsj(?:en)?\b",
        AfterLunch = @"\better\s+lunsj(?:en)?\b",
        Afternoon = @"\b(?:i|om|på)\s+ettermiddag(?:en)?\b",
        DayEnd = @"\bpå\s+slutten\s+av\s+dagen\b|\bi\s+kveld\b|\bom\s+kvelden\b|\bfør\s+jeg\s+går\b",
        DayStart = @"\bpå\s+starten\s+av\s+dagen\b|\bførst\s+på\s+morgenen\b",
        Morning = @"\bom\s+morgenen\b|\bi\s+morges\b|\bpå\s+formiddagen\b|\btidlig\b",
        Noon = @"\bmidt\s+på\s+dagen\b|\bklokka\s+tolv\b",
        DueLead = @"innen|før|til",
        DurationLead = @"i|ca\.?|omtrent",
        MinuteUnit = @"min(?:utter|utt)?\b",
        HourUnit = @"(?:timer?|t)\b",
        Durations =
        [
            (@"\bhalvannen\s+time\b|\ben\s+og\s+en\s+halv\s+time\b", 90),
            (@"\ben\s+halvtime\b|\ben\s+halv\s+time\b", 30),
            (@"\bet\s+kvarter\b", 15),
            (@"\bto\s+timer\b", 120),
            (@"\ben\s+time\b", 60)
        ],
        Recurrence = @"\b(?:hver|hvert|alle)\s+(?:dag|uke|måned|morgen|kveld|mandag|tirsdag|onsdag|torsdag|fredag|lørdag|søndag)(?:er)?\b|\b(?:daglig|ukentlig|månedlig)\b",
        Temporal = @"\b(?:dag(?:er|en)?|uke[nr]?|måned(?:er)?|år|morgen|kveld|natt|timer?|minutter|neste|forrige|snart|senere|tidlig|helg(?:en)?)\b",
        Dangling = @"på|i|til|innen|før|og|kl\.?",
        Connector = @"og|så",
        Triggers = new Dictionary<string, string>
        {
            [Nomi.Triggers.AfterMeeting] = @"\better\s+(?:mitt|det|et|hvert)\s+(?:første\s+)?møte\b",
            [Nomi.Triggers.AfterLunch] = @"\better\s+lunsj(?:en)?\b|\bom\s+ettermiddagen\b",
            [Nomi.Triggers.TaskDone] = @"\bnår\s+jeg\s+(?:er\s+ferdig\s+med|fullfører)\s+(?:en|hver)\s+oppgave\b|\better\s+(?:hver|en)\s+oppgave\b",
            [Nomi.Triggers.FocusDone] = @"\better\s+(?:hver|en)\s+fokus(?:økt|periode)\b",
            [Nomi.Triggers.BreakReturn] = @"\bnår\s+jeg\s+kommer\s+tilbake\s+fra\s+(?:en\s+)?pause\b|\better\s+(?:hver|en)\s+pause\b",
            [Nomi.Triggers.DayEnd] = @"\bpå\s+slutten\s+av\s+dagen\b|\bfør\s+jeg\s+går\b|\bom\s+kvelden\b",
            [Nomi.Triggers.DayStart] = @"\bpå\s+starten\s+av\s+dagen\b|\bnår\s+jeg\s+kommer\b|\b(?:hver|om)\s+morgen(?:en)?\b"
        },
        RoutineDay = @"\b(?:(?:hver|på|alle)\s+)?{wd}\b(?:\s*(?:,|og)\s*)?",
        EveryDay = @"\b(?:hver\s+dag|daglig|på\s+hverdager|hverdager)\b",
        RoutineLead = @"minn\s+meg\s+på\s+å\s+|(?:og|så)\s+",
        Separator = @"\s+og\s+så\s+|,\s*så\s+|,\s*deretter\s+|\s+deretter\s+"
    };
}
