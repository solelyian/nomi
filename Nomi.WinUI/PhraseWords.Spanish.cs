namespace Nomi;

public sealed partial record PhraseWords
{
    private static readonly PhraseWords Spanish = new()
    {
        Today = @"\bhoy\b",
        Tomorrow = @"(?<!\b(?:la|esta|por|de)\s+)\bmañana\b",
        AfterTomorrow = @"\bpasado\s+mañana\b",
        NextWeek = @"\b(?:la\s+)?(?:semana\s+que\s+viene|próxima\s+semana|proxima\s+semana|semana\s+próxima)\b",
        InDays = @"\b(?:en|dentro\s+de)\s+(?<n>\d{1,3})\s+(?:días|dias|(?<w>semanas?))\b",
        InTime = @"\b(?:en|dentro\s+de)\s+(?<n>\d{1,3})\s+(?:(?<hr>horas?)|minutos?|min)\b|\b(?:en|dentro\s+de)\s+(?<half>media\s+hora)\b|\b(?:en|dentro\s+de)\s+(?<one>una\s+hora)\b",
        Clock = @"\b(?:a|hacia|antes\s+de|para)\s+las?\s+(?<h>\d{1,2})(?::(?<m>\d{2}))?(?:\s*(?:h|hs)\b)?(?:\s+(?:de\s+la|por\s+la)\s+(?:(?<pm>tarde|noche)|(?<am>mañana)))?(?![\p{L}\p{N}])",
        Weekdays = ["domingos?", "lunes", "martes", "miércoles|miercoles", "jueves", "viernes", "sábados?|sabados?"],
        Named = @"\b(?:(?:el|este|para\s+el|el\s+próximo|el\s+proximo|próximo|proximo)\s+)?{wd}(?:\s+(?:que\s+viene|próximo|proximo))?\b",
        Months = ["enero", "febrero", "marzo", "abril", "mayo", "junio", "julio", "agosto", "septiembre|setiembre", "octubre", "noviembre", "diciembre"],
        Dates = [@"\b(?:el\s+)?(?<d>\d{1,2})\s+de\s+{mon}(?:\s+(?:de|del)\s+(?<y>\d{4}))?\b"],
        BeforeLunch = @"\bantes\s+de(?:l)?\s+(?:almuerzo|comer|mediodía|mediodia)\b|\bantes\s+de\s+la\s+comida\b",
        AfterLunch = @"\b(?:después|despues)\s+(?:del\s+almuerzo|de\s+almorzar|de\s+comer|de\s+la\s+comida)\b",
        Afternoon = @"\b(?:esta|por\s+la|en\s+la|a\s+la)\s+tarde\b",
        DayEnd = @"\b(?:al\s+)?final\s+del\s+(?:día|dia)\b|\besta\s+noche\b|\bpor\s+la\s+noche\b|\bantes\s+de\s+irme\b",
        DayStart = @"\b(?:al\s+)?(?:inicio|comienzo|principio)\s+del\s+(?:día|dia)\b|\b(?:a\s+)?primera\s+hora\b|\blo\s+primero\b",
        Morning = @"\b(?:esta|por\s+la|en\s+la|de\s+la)\s+mañana\b",
        Noon = @"\b(?:a|al)\s+(?:mediodía|mediodia)\b|\bmediodía\b",
        DueLead = @"antes\s+del?|para\s+el|para|hasta\s+el|hasta",
        DurationLead = @"durante|unos|unas|aprox\.?",
        MinuteUnit = @"min(?:utos?)?\b",
        HourUnit = @"horas?\b",
        Durations =
        [
            (@"\buna\s+hora\s+y\s+media\b", 90),
            (@"\btres\s+cuartos\s+de\s+hora\b", 45),
            (@"\bmedia\s+hora\b", 30),
            (@"\bun\s+cuarto\s+de\s+hora\b", 15),
            (@"\bdos\s+horas\b", 120),
            (@"\buna\s+hora\b", 60)
        ],
        Recurrence = @"\b(?:cada|todos\s+los|todas\s+las)\s+(?:días?|dias?|semanas?|mes(?:es)?|mañanas?|tardes?|noches?|lunes|martes|miércoles|miercoles|jueves|viernes|sábados?|sabados?|domingos?)\b|\b(?:a\s+diario|diariamente|semanalmente|mensualmente)\b",
        Temporal = @"\b(?:días?|dias?|semanas?|mes(?:es)?|años?|mañana|tarde|noche|horas?|minutos?|próxim[oa]s?|proxim[oa]s?|últim[oa]s?|fin|principio|mediodía|medianoche|pronto|luego|temprano|finde)\b",
        Dangling = @"a|el|la|los|las|de|del|para|antes|y|en|hasta|al",
        Connector = @"y|luego",
        Triggers = new Dictionary<string, string>
        {
            [Nomi.Triggers.AfterMeeting] = @"\b(?:después|despues|al\s+final)\s+de\s+(?:mi|la|una|cada)\s+(?:primera\s+)?reunión\b",
            [Nomi.Triggers.AfterLunch] = @"\b(?:después|despues)\s+(?:del\s+almuerzo|de\s+almorzar|de\s+comer|de\s+la\s+comida)\b|\bpor\s+la\s+tarde\b",
            [Nomi.Triggers.TaskDone] = @"\bcuando\s+(?:termine|acabe|complete)\s+(?:una|cada|mi)\s+tarea\b|\b(?:después|despues)\s+de\s+(?:cada|una|mi)\s+tarea\b",
            [Nomi.Triggers.FocusDone] = @"\b(?:después|despues)\s+de\s+(?:cada|una|mi)\s+sesión\s+(?:de\s+)?(?:foco|enfoque|concentración)\b",
            [Nomi.Triggers.BreakReturn] = @"\b(?:al\s+volver|cuando\s+vuelva)\s+de\s+(?:la|una|mi)\s+pausa\b|\b(?:después|despues)\s+de\s+(?:cada|una|mi)\s+pausa\b",
            [Nomi.Triggers.DayEnd] = @"\b(?:al\s+)?final\s+del\s+(?:día|dia)\b|\bantes\s+de\s+irme\b|\bpor\s+la\s+noche\b",
            [Nomi.Triggers.DayStart] = @"\b(?:al\s+)?(?:inicio|comienzo|principio)\s+del\s+(?:día|dia)\b|\bal\s+llegar\b|\b(?:cada|todas\s+las)\s+mañanas?\b|\bpor\s+la\s+mañana\b"
        },
        RoutineDay = @"\b(?:(?:cada|todos\s+los|todas\s+las|el|los)\s+)?{wd}\b(?:\s*(?:,|y)\s*)?",
        EveryDay = @"\b(?:todos\s+los\s+(?:días|dias)|cada\s+(?:día|dia)|a\s+diario|entre\s+semana)\b",
        RoutineLead = @"recuérdame\s+|recuerdame\s+|(?:y|luego)\s+",
        Separator = @"\s+y\s+luego\s+|,\s*luego\s+|,\s*y\s+después\s+|\s+y\s+después\s+|,\s*después\s+"
    };
}
