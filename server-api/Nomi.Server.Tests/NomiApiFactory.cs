using System.Collections.Concurrent;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Nomi.Server.Email;
using Npgsql;

namespace Nomi.Server.Tests;

/// Une base PostgreSQL neuve par exécution — la même que la production, pas un substitut.
/// NOMI_TEST_DB donne la connexion d'administration (CI : service postgres).
public class NomiApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    private readonly string _database = $"nomi_test_{Guid.NewGuid():N}";
    public static string Admin => Environment.GetEnvironmentVariable("NOMI_TEST_DB")
        ?? "Host=localhost;Username=nomi;Password=devpass;Database=postgres";
    public string ConnectionString => new NpgsqlConnectionStringBuilder(Admin) { Database = _database }.ConnectionString;
    public CapturingEmailSender Emails { get; } = new();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");
        builder.ConfigureAppConfiguration(config => config.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ConnectionStrings:NomiDb"] = ConnectionString,
            ["Database:MigrateOnStartup"] = "true",
            ["RateLimits:authPerMinute"] = "100000",
            ["RateLimits:userPerMinute"] = "100000",
        }));
        builder.ConfigureTestServices(services => services.AddSingleton<IEmailSender>(Emails));
    }

    public async Task InitializeAsync()
    {
        await using var connection = new NpgsqlConnection(Admin);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand($"CREATE DATABASE {_database}", connection);
        await command.ExecuteNonQueryAsync();
    }

    async Task IAsyncLifetime.DisposeAsync()
    {
        await base.DisposeAsync();
        NpgsqlConnection.ClearAllPools();
        await using var connection = new NpgsqlConnection(Admin);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand($"DROP DATABASE IF EXISTS {_database} WITH (FORCE)", connection);
        await command.ExecuteNonQueryAsync();
    }
}

public partial class CapturingEmailSender : IEmailSender
{
    private readonly ConcurrentDictionary<string, string> _last = new();

    public Task SendAsync(string to, string subject, string body, CancellationToken cancellationToken = default)
    {
        _last[to] = body;
        _sent.AddOrUpdate(to, 1, (_, count) => count + 1);
        return Task.CompletedTask;
    }

    private readonly ConcurrentDictionary<string, int> _sent = new();

    public string CodeFor(string email) => CodePattern().Match(_last[email]).Value;

    public int Sent(string email) => _sent.GetValueOrDefault(email);

    /// Certains envois partent après la réponse (mot de passe oublié) : attendre le suivant.
    public async Task<string> NextCodeAsync(string email, int after)
    {
        for (var i = 0; i < 100 && Sent(email) <= after; i++) await Task.Delay(50);
        Assert.True(Sent(email) > after, "aucun email reçu");
        return CodeFor(email);
    }

    [GeneratedRegex("[0-9A-Z]{5}-[0-9A-Z]{5}")]
    private static partial Regex CodePattern();
}

public static class Api
{
    public static readonly JsonSerializerOptions Json = new() { PropertyNameCaseInsensitive = true };

    public static async Task<Auth> Register(this HttpClient client, string email, string password = "mot-de-passe-solide", string? invite = null)
    {
        var response = await client.PostAsJsonAsync("/v1/auth/register", new { email, password, betaInviteCode = invite });
        Assert.Equal(System.Net.HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<Auth>(Json))!;
    }

    /// Inscription suivie de la vérification d'adresse — le parcours complet d'un
    /// vrai utilisateur, exigé désormais avant toute consommation de quota.
    public static async Task<Auth> RegisterVerified(this HttpClient client, NomiApiFactory factory, string email, string password = "mot-de-passe-solide", string? invite = null)
    {
        var tokens = await client.Register(email, password, invite);
        var code = factory.Emails.CodeFor(email);
        var verify = await client.Send(HttpMethod.Post, "/v1/auth/email/verify", tokens.AccessToken, new { code });
        Assert.Equal(System.Net.HttpStatusCode.NoContent, verify.StatusCode);
        return tokens;
    }

    public static async Task<HttpResponseMessage> Send(this HttpClient client, HttpMethod method, string path, string? token, object? body = null, string? idempotencyKey = null)
    {
        var request = new HttpRequestMessage(method, path);
        if (token is not null) request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        if (idempotencyKey is not null) request.Headers.Add("Idempotency-Key", idempotencyKey);
        if (body is not null) request.Content = JsonContent.Create(body);
        return await client.SendAsync(request);
    }

    public static async Task<T> Read<T>(this HttpResponseMessage response) => (await response.Content.ReadFromJsonAsync<T>(Json))!;

    public static async Task<string> ProblemCode(this HttpResponseMessage response)
    {
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return document.RootElement.GetProperty("code").GetString()!;
    }
}

public record Auth(string AccessToken, string RefreshToken, int ExpiresIn, string Plan);
