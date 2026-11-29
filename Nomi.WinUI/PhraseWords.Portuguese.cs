namespace Nomi;

public sealed partial record PhraseWords
{
    // A bare "segunda" or "sexta" is only a weekday after a word like "na" or "toda": "segunda versão" stays in the title.
    private const string PortugueseWeekdayLead = @"(?<=\b(?:na|nas|nesta|esta|até|ate|próxima|proxima|toda|todas\s+as|às|as|aos|cada)\s+)";

    private static readonly PhraseWords Portuguese = new()
    {
        Today = @"\bhoje\b",
        Tomorrow = @"\bamanhã(?!\p{L})",
        AfterTomorrow = @"\bdepois\s+de\s+amanhã(?!\p{L})",
        NextWeek = @"\b(?:na\s+)?(?:próxima\s+semana|proxima\s+semana|semana\s+que\s+vem)\b",
        InDays = @"\b(?:em|daqui\s+a)\s+(?<n>\d{1,3})\s+(?:dias|(?<w>semanas?))\b",
        InTime = @"\b(?:em|daqui\s+a)\s+(?<n>\d{1,3})\s+(?:(?<hr>horas?)|minutos?|min)\b|\b(?:em|daqui\s+a)\s+(?<half>meia\s+hora)\b|\b(?:em|daqui\s+a)\s+(?<one>uma\s+hora)\b",
        Clock = @"\b(?:às|as|até\s+às|ate\s+as|por\s+volta\s+das)\s+(?<h>\d{1,2})(?:[:h](?<m>\d{2}))?\s*h?(?:\s+da\s+(?:(?<pm>tarde|noite)|(?<am>manhã)))?(?![\p{L}\p{N}])",
        Weekdays =
        [
            "domingos?",
            $@"segundas?-feiras?|{PortugueseWeekdayLead}segundas?",
            $@"terças?-feiras?|tercas?-feiras?|{PortugueseWeekdayLead}terças?",
            $@"quartas?-feiras?|{PortugueseWeekdayLead}quartas?",
            $@"quintas?-feiras?|{PortugueseWeekdayLead}quintas?",
            $@"sextas?-feiras?|{PortugueseWeekdayLead}sextas?",
            "sábados?|sabados?"
        ],
        Named = @"\b(?:(?:na|nesta|esta|até|ate|no|neste|este|próxima|proxima|próximo|proximo)\s+)?{wd}(?:\s+que\s+vem)?(?!\p{L})",
        Months = ["janeiro", "fevereiro", "março|marco", "abril", "maio", "junho", "julho", "agosto", "setembro", "outubro", "novembro", "dezembro"],
        Dates = [@"\b(?:(?:no\s+)?dia\s+)?(?<d>\d{1,2})\s+de\s+{mon}(?:\s+de\s+(?<y>\d{4}))?\b"],
        BeforeLunch = @"\bantes\s+do\s+(?:almoço|meio-dia)(?!\p{L})",
        AfterLunch = @"\b(?:depois\s+do|após\s+o|apos\s+o)\s+almoço(?!\p{L})",
        Afternoon = @"\b(?:esta|nesta|à|de|pela|durante\s+a)\s+tarde\b",
        DayEnd = @"\b(?:no\s+|ao\s+)?(?:fim|final)\s+do\s+dia\b|\besta\s+noite\b|\bhoje\s+à\s+noite\b|\bà\s+noite\b",
        DayStart = @"\b(?:no\s+)?início\s+do\s+dia\b|\blogo\s+de\s+manhã(?!\p{L})|\bprimeira\s+coisa\b",
        Morning = @"\b(?:esta|nesta|de|pela|durante\s+a)\s+manhã(?!\p{L})",
        Noon = @"\b(?:ao\s+)?meio-dia\b",
        DueLead = @"até|ate|antes\s+de|para",
        DurationLead = @"durante|cerca\s+de|por",
        MinuteUnit = @"min(?:utos?)?\b",
        HourUnit = @"horas?\b",
        Durations =
        [
            (@"\buma\s+hora\s+e\s+meia\b", 90),
            (@"\btrês\s+quartos\s+de\s+hora\b", 45),
            (@"\bmeia\s+hora\b", 30),
            (@"\bum\s+quarto\s+de\s+hora\b", 15),
            (@"\bduas\s+horas\b", 120),
            (@"\buma\s+hora\b", 60)
        ],
        Recurrence = @"\b(?:cada|todo|toda|todos\s+os|todas\s+as)\s+(?:dias?|semanas?|mês|meses|manhãs?|tardes?|noites?|segundas?|terças?|quartas?|quintas?|sextas?|sábados?|domingos?)(?!\p{L})|\b(?:diariamente|semanalmente|mensalmente)\b",
        Temporal = @"\b(?:dias?|semanas?|mês|meses|anos?|manhã|tarde|noite|horas?|minutos?|próxim[oa]s?|proxim[oa]s?|últim[oa]s?|fim|início|meio-dia|logo|cedo)(?!\p{L})",
        Dangling = @"a|o|as|os|de|do|da|para|até|e|em|no|na|às|ao",
        Connector = @"e|depois",
        Triggers = new Dictionary<string, string>
        {
            [Nomi.Triggers.AfterMeeting] = @"\b(?:depois|no\s+fim)\s+d[aeo]\s+(?:minha\s+|uma\s+|cada\s+)?(?:primeira\s+)?reunião(?!\p{L})",
            [Nomi.Triggers.AfterLunch] = @"\b(?:depois\s+do|após\s+o|apos\s+o)\s+almoço(?!\p{L})|\bà\s+tarde\b",
            [Nomi.Triggers.TaskDone] = @"\bquando\s+(?:termino|terminar|acabo|acabar|concluo|concluir)\s+(?:uma|cada|a\s+minha)\s+tarefa\b|\bdepois\s+de\s+(?:cada|uma)\s+tarefa\b",
            [Nomi.Triggers.FocusDone] = @"\bdepois\s+de\s+(?:cada|uma)\s+sessão\s+(?:de\s+)?(?:foco|concentração)(?!\p{L})",
            [Nomi.Triggers.BreakReturn] = @"\b(?:ao\s+voltar|quando\s+volto|quando\s+voltar)\s+d[ae]\s+(?:uma\s+)?pausa\b|\bdepois\s+de\s+(?:cada|uma)\s+pausa\b",
            [Nomi.Triggers.DayEnd] = @"\b(?:no\s+|ao\s+)?(?:fim|final)\s+do\s+dia\b|\bantes\s+de\s+sair\b|\bà\s+noite\b",
            [Nomi.Triggers.DayStart] = @"\b(?:no\s+)?início\s+do\s+dia\b|\bao\s+chegar\b|\b(?:toda|todas\s+as|cada)\s+manhãs?(?!\p{L})|\bde\s+manhã(?!\p{L})"
        },
        RoutineDay = @"\b(?:(?:toda|todas\s+as|todo|todos\s+os|na|nas|às|aos|cada)\s+)?{wd}(?!\p{L})(?:\s*(?:,|e)\s*)?",
        EveryDay = @"\b(?:todos\s+os\s+dias|todo\s+dia|todo\s+o\s+dia|cada\s+dia|diariamente|em\s+dias\s+úteis)(?!\p{L})",
        RoutineLead = @"lembra-me\s+de\s+|me\s+lembre\s+de\s+|(?:e|depois)\s+",
        Separator = @"\s+e\s+depois\s+|,\s*depois\s+|,\s*e\s+em\s+seguida\s+|\s+e\s+em\s+seguida\s+"
    };
}
