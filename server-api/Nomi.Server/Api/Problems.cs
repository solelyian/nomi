namespace Nomi.Server.Api;

/// Erreurs au format RFC 9457 (application/problem+json) avec un `code` stable pour l'app.
public static class Problems
{
    public static IResult Error(int status, string code, string title, IDictionary<string, object?>? extra = null)
    {
        var extensions = new Dictionary<string, object?> { ["code"] = code };
        if (extra is not null) foreach (var (key, value) in extra) extensions[key] = value;
        return Results.Problem(statusCode: status, title: title, extensions: extensions);
    }

    public static IResult Invalid(string field, string message) =>
        Results.ValidationProblem(new Dictionary<string, string[]> { [field] = [message] },
            extensions: new Dictionary<string, object?> { ["code"] = "validation_failed" });

    public static IResult Unauthorized(string code = "unauthorized") =>
        Error(StatusCodes.Status401Unauthorized, code, "Authentification requise ou refusée.");
}
