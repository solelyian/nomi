using System.Text.Json;

namespace Nomi;

public sealed record NomiAction(
    string Id,
    string Title,
    string Description,
    string Prompt,
    string[] Steps,
    string Summary);

public sealed record WorkContext(
    string Id,
    string Title,
    string Description,
    string Action);

public sealed record Catalog(
    string Locale,
    Dictionary<string, string> Labels,
    NomiAction[] Actions,
    WorkContext[] Contexts)
{
    private static readonly Dictionary<string, Catalog> Loaded = [];

    public static Catalog For(string language)
    {
        lock (Loaded)
        {
            var code = Languages.Get(language).Code;
            if (!Loaded.TryGetValue(code, out var catalog)) Loaded[code] = catalog = Load(code);
            return catalog;
        }
    }

    public static string Label(string language, string key) => For(language).Labels[key];

    public static Catalog Load(string language)
    {
        var path = Path.Combine(AppContext.BaseDirectory, "content", $"{language}.json");
        return JsonSerializer.Deserialize<Catalog>(
            File.ReadAllText(path),
            new JsonSerializerOptions { PropertyNameCaseInsensitive = true })
            ?? throw new InvalidDataException($"Invalid catalog: {language}");
    }
}
