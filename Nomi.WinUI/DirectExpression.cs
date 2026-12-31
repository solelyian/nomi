using System.Text.RegularExpressions;

namespace Nomi;

/// Voie expression directe — même doctrine que iOS (PRs #73/#74) : ce qui
/// ressemble à un calcul ne passe jamais par le modèle. Une expression pure
/// est calculée par le noyau exact recoupé par le vérificateur indépendant,
/// ou refusée avec sa raison mécanique — mais jamais confiée à l'IA.
public static class DirectExpression
{
    public enum Outcome { NotAnExpression, Verified, Rejected }

    public sealed record Result(Outcome Kind, string Expression, string Display, string Reason);

    private static readonly Regex PercentAddition = new(
        @"(?<![%\d.,])\d+(?:[.,]\d+)?\s*[+−-]\s*\d+(?:[.,]\d+)?\s*%(?![\d.,%])|(?<![%\d.,])\d+(?:[.,]\d+)?\s*%\s*[+−-]\s*\d+(?:[.,]\d+)?(?![\d.,%])",
        RegexOptions.CultureInvariant, TimeSpan.FromSeconds(1));

    public static Result Evaluate(string text)
    {
        var expression = text.Trim();
        if (expression.EndsWith('=')) expression = expression[..^1].Trim();
        // Une lettre quelconque signifie langage naturel — pas une expression directe.
        if (expression.Length == 0 || expression.Length > 200
            || !expression.Any(char.IsDigit)
            || !expression.Any(c => "+-*/^%()".Contains(c))
            || expression.Any(char.IsLetter))
            return new(Outcome.NotAnExpression, expression, "", "");
        // Addition d'un pourcentage nu : exact littéralement (80+15% = 80,15)
        // mais presque toujours l'inverse de l'intention — refus honnête.
        if (PercentAddition.IsMatch(expression))
            return new(Outcome.Rejected, expression, "",
                "l'addition d'un pourcentage nu est ambiguë — « 80+15% » peut valoir 80,15 (lecture littérale) ou 92 (augmentation de 15 %). Écrivez le calcul voulu : « 80*1.15 » ou « 80+0.15 ».");
        try
        {
            var kernel = new CalcEngine.Kernel();
            var verifier = new CalcEngine.VerifierEngine();
            var kernelValue = kernel.EvaluateDimensional(expression);
            var verifierValue = verifier.EvaluateDimensional(expression);
            if (kernelValue != verifierValue)
                return new(Outcome.Rejected, expression, "",
                    "le noyau et le vérificateur ne sont pas d'accord — par sécurité, aucun résultat n'est rendu");
            return new(Outcome.Verified, expression, kernelValue.Value.DisplayFrench(), "");
        }
        catch (Exception error) when (error is CalcEngine.CalculationException or CalcException or OverflowException or DivideByZeroException or FormatException)
        {
            return new(Outcome.Rejected, expression, "", UserFacing(error.Message));
        }
    }

    private static string UserFacing(string reason) => reason switch
    {
        "division-by-zero" => "division par zéro",
        "dimension-mismatch" => "dimensions incompatibles (on n'additionne pas des euros et des pourcentages)",
        "currency-mixing" => "deux devises différentes ne se combinent pas sans taux de change",
        "overflow" => "le résultat dépasse les capacités de calcul exact",
        "too-long" => "l'expression est trop longue",
        "too-deep" => "l'expression est trop imbriquée",
        "exponent" => "cet exposant n'est pas calculable exactement",
        "parenthesis" => "une parenthèse est mal placée",
        "trailing" => "l'expression se termine en plein calcul",
        "parse-error" => "l'expression n'est pas lisible mécaniquement",
        "unknown-identifier" => "un nom inconnu est utilisé",
        "unsupported" => "cette opération n'est pas supportée",
        _ => "l'expression ne peut pas être évaluée mécaniquement",
    };
}
