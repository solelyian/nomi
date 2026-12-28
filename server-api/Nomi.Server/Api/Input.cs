using System.ComponentModel.DataAnnotations;
using System.Text.RegularExpressions;

namespace Nomi.Server.Api;

public static partial class Input
{
    public const int MinPassword = 10;
    public const int MaxPassword = 256;

    public static string Email(string? value) => (value ?? "").Trim().ToLowerInvariant();

    public static bool ValidEmail(string email) => email.Length is > 3 and <= 320 && new EmailAddressAttribute().IsValid(email);

    public static IResult? CheckPassword(string? password, string field = "password") => (password?.Length ?? 0) switch
    {
        < MinPassword => Problems.Invalid(field, $"{MinPassword} caractères minimum."),
        > MaxPassword => Problems.Invalid(field, $"{MaxPassword} caractères maximum."),
        _ => null,
    };

    public static bool ValidLocale(string? locale) => locale is { Length: <= 16 } && LocalePattern().IsMatch(locale);

    public static string? Device(HttpContext context)
    {
        var device = context.Request.Headers["X-Nomi-Device"].ToString();
        if (string.IsNullOrWhiteSpace(device)) device = context.Request.Headers.UserAgent.ToString();
        device = device.Trim();
        return device.Length == 0 ? null : device.Length > 120 ? device[..120] : device;
    }

    [GeneratedRegex("^[A-Za-z]{2,3}(-[A-Za-z0-9]{2,8})*$")]
    private static partial Regex LocalePattern();

    [GeneratedRegex("^[A-Za-z0-9_-]{8,64}$")]
    public static partial Regex IdempotencyKey();
}
