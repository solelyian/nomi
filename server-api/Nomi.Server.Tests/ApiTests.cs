using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;

namespace Nomi.Server.Tests;

public class NomiApiFactory : WebApplicationFactory<Program>
{
    private readonly string _dbPath = Path.Combine(Path.GetTempPath(), $"nomi-test-{Guid.NewGuid():N}.db");

    protected override void ConfigureWebHost(Microsoft.AspNetCore.Hosting.IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");
    }

    protected override Microsoft.Extensions.Hosting.IHost CreateHost(Microsoft.Extensions.Hosting.IHostBuilder builder)
    {
        // Variables d'environnement : seule voie fiable avec l'hébergement minimal —
        // les UseSetting du WebHost ne traversent pas jusqu'à Program.cs.
        Environment.SetEnvironmentVariable("UseSqliteForTests", "true");
        Environment.SetEnvironmentVariable("SqliteTestPath", _dbPath);
        Environment.SetEnvironmentVariable("NOMI_TEST_MODE", "1");
        return base.CreateHost(builder);
    }
}

public class ApiTests : IClassFixture<NomiApiFactory>
{
    private readonly HttpClient _client;

    public ApiTests(NomiApiFactory factory)
    {
        _client = factory.CreateClient();
    }

    private static readonly JsonSerializerOptions Json = new() { PropertyNameCaseInsensitive = true };

    private async Task<AuthResponseDto> Register(string email, string password = "mot-de-passe-solide")
    {
        var response = await _client.PostAsJsonAsync("/auth/register", new { email, password });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<AuthResponseDto>(Json))!;
    }

    [Fact]
    public async Task Register_Login_Refresh_Roundtrip()
    {
        var auth = await Register("a@example.com");
        Assert.False(string.IsNullOrEmpty(auth.AccessToken));
        Assert.Equal("free", auth.Plan);

        var login = await _client.PostAsJsonAsync("/auth/login", new { email = "a@example.com", password = "mot-de-passe-solide" });
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);

        var refresh = await _client.PostAsJsonAsync("/auth/refresh", new { refreshToken = auth.RefreshToken });
        Assert.Equal(HttpStatusCode.OK, refresh.StatusCode);
        var refreshed = (await refresh.Content.ReadFromJsonAsync<AuthResponseDto>(Json))!;

        // Le jeton consommé est révoqué — rotation stricte.
        var reuse = await _client.PostAsJsonAsync("/auth/refresh", new { refreshToken = auth.RefreshToken });
        Assert.Equal(HttpStatusCode.Unauthorized, reuse.StatusCode);
    }

    [Fact]
    public async Task Login_Rejects_Wrong_Password()
    {
        await Register("b@example.com");
        var login = await _client.PostAsJsonAsync("/auth/login", new { email = "b@example.com", password = "mauvais-mot-de-passe" });
        Assert.Equal(HttpStatusCode.Unauthorized, login.StatusCode);
    }

    [Fact]
    public async Task Register_Rejects_Duplicate_And_Short_Password()
    {
        await Register("c@example.com");
        var duplicate = await _client.PostAsJsonAsync("/auth/register", new { email = "c@example.com", password = "mot-de-passe-solide" });
        Assert.Equal(HttpStatusCode.Conflict, duplicate.StatusCode);

        var weak = await _client.PostAsJsonAsync("/auth/register", new { email = "d@example.com", password = "court" });
        Assert.Equal(HttpStatusCode.BadRequest, weak.StatusCode);
    }

    [Fact]
    public async Task Entitlements_Free_Plan_Has_20_Chat_Per_Day()
    {
        var auth = await Register("e@example.com");
        var request = new HttpRequestMessage(HttpMethod.Get, "/entitlements");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", auth.AccessToken);
        var response = await _client.SendAsync(request);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var entitlements = (await response.Content.ReadFromJsonAsync<EntitlementsDto>(Json))!;
        Assert.Equal("free", entitlements.Plan);
        var chat = entitlements.Meters.First(m => m.Name == "chat_requests");
        Assert.Equal(20, chat.Limit);
    }

    [Fact]
    public async Task Usage_Increment_Counts_And_Blocks_Beyond_Quota()
    {
        var auth = await Register("f@example.com");
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth.AccessToken);
        try
        {
            for (var i = 0; i < 20; i++)
            {
                var ok = await _client.PostAsJsonAsync("/usage", new { meter = "chat_requests", amount = 1 });
                Assert.Equal(HttpStatusCode.OK, ok.StatusCode);
            }
            var beyond = await _client.PostAsJsonAsync("/usage", new { meter = "chat_requests", amount = 1 });
            Assert.Equal((HttpStatusCode)409, beyond.StatusCode);
            var body = await beyond.Content.ReadAsStringAsync();
            Assert.Contains("quota_exceeded", body);

            // Le compteur n'a pas bougé après le refus.
            var usage = await _client.GetFromJsonAsync<UsageMeterDto[]>("/usage", Json);
            var chat = usage!.First(m => m.Meter == "chat_requests");
            Assert.Equal(20, chat.Current);
        }
        finally
        {
            _client.DefaultRequestHeaders.Authorization = null;
        }
    }

    [Fact]
    public async Task Usage_Requires_Authentication()
    {
        var response = await _client.PostAsJsonAsync("/usage", new { meter = "chat_requests", amount = 1 });
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Beta_Invite_Grants_Ultra_Unlimited()
    {
        var response = await _client.PostAsJsonAsync("/auth/register", new { email = "g@example.com", password = "mot-de-passe-solide", betaInviteCode = "beta" });
        var auth = (await response.Content.ReadFromJsonAsync<AuthResponseDto>(Json))!;
        Assert.Equal("ultra", auth.Plan);

        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth.AccessToken);
        try
        {
            for (var i = 0; i < 25; i++)
            {
                var ok = await _client.PostAsJsonAsync("/usage", new { meter = "chat_requests", amount = 1 });
                Assert.Equal(HttpStatusCode.OK, ok.StatusCode);
            }
        }
        finally
        {
            _client.DefaultRequestHeaders.Authorization = null;
        }
    }

    [Fact]
    public async Task Health_Endpoints_Respond()
    {
        Assert.Equal(HttpStatusCode.OK, (await _client.GetAsync("/healthz")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await _client.GetAsync("/readyz")).StatusCode);
    }

    private record AuthResponseDto(string AccessToken, string RefreshToken, int ExpiresIn, string Plan);
    private record EntitlementsDto(string Plan, long ServerTime, EntitlementMeterDto[] Meters);
    private record EntitlementMeterDto(string Name, long? Limit, string Period, string PeriodKey);
    private record UsageMeterDto(string Meter, long? Limit, long Current, string PeriodKey);
}
