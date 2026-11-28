namespace Nomi.CalcEngine;

/// <summary>
/// Lecture des nombres en toutes lettres — couverture bornée au français usuel
/// (0 à 999 999), deterministic_calculation_system.md §7.2 et §10.4. Exacte et
/// exhaustive sur sa couverture ; une séquence non reconnue n'est pas masquable.
/// </summary>
public static class NumberWords
{
    private static readonly Dictionary<string, int> Units = new()
    {
        ["zéro"] = 0, ["un"] = 1, ["une"] = 1, ["deux"] = 2, ["trois"] = 3, ["quatre"] = 4,
        ["cinq"] = 5, ["six"] = 6, ["sept"] = 7, ["huit"] = 8, ["neuf"] = 9, ["dix"] = 10,
        ["onze"] = 11, ["douze"] = 12, ["treize"] = 13, ["quatorze"] = 14, ["quinze"] = 15, ["seize"] = 16,
    };

    private static readonly Dictionary<string, int> Tens = new()
    {
        ["vingt"] = 20, ["trente"] = 30, ["quarante"] = 40, ["cinquante"] = 50,
        ["soixante"] = 60, ["quatre-vingt"] = 80, ["quatre-vingts"] = 80,
    };

    /// <summary>Analyse un mot simple ou composé avec traits d'union — nil hors couverture.</summary>
    public static int? Parse(string word)
    {
        var lowered = word.ToLowerInvariant();
        if (Units.TryGetValue(lowered, out var simple)) return simple;
        if (Tens.TryGetValue(lowered, out var ten)) return ten;
        var parts = lowered.Split('-');
        if (parts.Length < 2) return null;
        // Formes bornées : vingt…soixante (+ et un/deux…neuf) ; soixante-dix…seize
        // (70–76) ; soixante-dix-sept…neuf (77–79) ; quatre-vingt(s) (-un…-dix-neuf).
        // « quatre-vingt » est lui-même composé : la tête peut couvrir deux parties.
        int total;
        var index = 1;
        if (parts.Length >= 2 && Tens.TryGetValue(parts[0] + "-" + parts[1], out var compound))
        {
            total = compound;
            index = 2;
        }
        else if (!Tens.TryGetValue(parts[0], out total)) return null;
        if (index < parts.Length && parts[index] == "et") index++;
        if (index >= parts.Length) return total; // forme canonique (« quatre-vingt »)
        if (Units.TryGetValue(parts[index], out var head))
        {
            if (head < 10)
            {
                if (index != parts.Length - 1) return null;
                return total + head;
            }
            // soixante-dix…seize — seul « soixante » compose avec 10–16
            if (total is not (60 or 80) || head is < 10 or > 16) return null;
            total += head;
            index++;
            if (index == parts.Length) return total;
            // soixante-dix-sept…neuf
            if (!Units.TryGetValue(parts[index], out var tail) || tail >= 10 || index != parts.Length - 1) return null;
            return total + tail;
        }
        return null;
    }

    /// <summary>Analyse une séquence de mots adjacents — « deux cent quarante-deux »,
    /// « mille deux cents ». Renvoie la valeur et le nombre de mots consommés.</summary>
    public static (int Value, int Consumed)? ParseSequence(IReadOnlyList<string> words)
    {
        var total = 0;
        var index = 0;
        var consumedSomething = false;

        int? TakeSimple()
        {
            if (index < words.Count && Parse(words[index]) is { } value) { index++; return value; }
            return null;
        }

        var thousands = 0;
        var mark = index;
        if (index < words.Count && words[index].ToLowerInvariant() == "mille") { thousands = 1; index++; }
        else if (TakeSimple() is { } head && index < words.Count && words[index].ToLowerInvariant() == "mille")
        {
            thousands = head;
            index++;
        }
        else index = mark;
        if (thousands > 0) { total += thousands * 1000; consumedSomething = true; }

        var hundreds = 0;
        var centMark = index;
        if (index < words.Count && words[index].ToLowerInvariant() is "cent" or "cents") { hundreds = 1; index++; }
        else if (index < words.Count && Parse(words[index]) is { } centHead && centHead < 10
            && index + 1 < words.Count && words[index + 1].ToLowerInvariant() is "cent" or "cents")
        {
            hundreds = centHead;
            index += 2;
        }
        else index = centMark;
        if (hundreds > 0) { total += hundreds * 100; consumedSomething = true; }

        if (TakeSimple() is { } rest) { total += rest; consumedSomething = true; }
        if (!consumedSomething || total is < 0 or > 999_999) return null;
        return (total, index);
    }

    // MARK — Anglais borné (0–999 999) : « sixty-eight », « one hundred twenty »,
    // « two thousand three hundred ». Lexiques disjoints du français ou à valeurs
    // identiques — sans ambiguïté de lecture.
    private static readonly Dictionary<string, int> EnUnits = new()
    {
        ["zero"] = 0, ["one"] = 1, ["two"] = 2, ["three"] = 3, ["four"] = 4, ["five"] = 5,
        ["six"] = 6, ["seven"] = 7, ["eight"] = 8, ["nine"] = 9, ["ten"] = 10, ["eleven"] = 11,
        ["twelve"] = 12, ["thirteen"] = 13, ["fourteen"] = 14, ["fifteen"] = 15, ["sixteen"] = 16,
        ["seventeen"] = 17, ["eighteen"] = 18, ["nineteen"] = 19,
    };

    private static readonly Dictionary<string, int> EnTens = new()
    {
        ["twenty"] = 20, ["thirty"] = 30, ["forty"] = 40, ["fifty"] = 50,
        ["sixty"] = 60, ["seventy"] = 70, ["eighty"] = 80, ["ninety"] = 90,
    };

    private static int? ParseEnglish(string word)
    {
        var lowered = word.ToLowerInvariant();
        if (EnUnits.TryGetValue(lowered, out var simple)) return simple;
        if (EnTens.TryGetValue(lowered, out var ten)) return ten;
        var parts = lowered.Split('-');
        if (parts.Length == 2 && EnTens.TryGetValue(parts[0], out var baseValue)
            && EnUnits.TryGetValue(parts[1], out var unit) && unit is > 0 and < 10)
            return baseValue + unit;
        return null;
    }

    private static (int Value, int Consumed)? ParseSequenceEnglish(IReadOnlyList<string> words)
    {
        var total = 0;
        var index = 0;
        var consumedSomething = false;

        int? TakeSimpleEnglish()
        {
            if (index < words.Count && ParseEnglish(words[index]) is { } value) { index++; return value; }
            return null;
        }

        var thousands = 0;
        var mark = index;
        if (index < words.Count && words[index].ToLowerInvariant() == "thousand") { thousands = 1; index++; }
        else if (TakeSimpleEnglish() is { } head && head > 0 && index < words.Count && words[index].ToLowerInvariant() == "thousand")
        {
            thousands = head;
            index++;
        }
        else index = mark;
        if (thousands > 0) { total += thousands * 1000; consumedSomething = true; }

        var hundreds = 0;
        var hundredMark = index;
        if (index < words.Count && words[index].ToLowerInvariant() == "hundred") { hundreds = 1; index++; }
        else if (index < words.Count && ParseEnglish(words[index]) is { } centHead && centHead is > 0 and < 10
            && index + 1 < words.Count && words[index + 1].ToLowerInvariant() == "hundred")
        {
            hundreds = centHead;
            index += 2;
        }
        else index = hundredMark;
        if (hundreds > 0) { total += hundreds * 100; consumedSomething = true; }
        if (index < words.Count && words[index].ToLowerInvariant() == "and"
            && index + 1 < words.Count && ParseEnglish(words[index + 1]) is not null)
            index++;

        if (TakeSimpleEnglish() is { } rest) { total += rest; consumedSomething = true; }
        if (!consumedSomething || total is < 0 or > 999_999) return null;
        return (total, index);
    }

    /// <summary>Point d'entrée commun : français d'abord, anglais ensuite.</summary>
    public static (int Value, int Consumed)? ParseSequenceAny(IReadOnlyList<string> words) =>
        ParseSequence(words) ?? ParseSequenceEnglish(words);

}
