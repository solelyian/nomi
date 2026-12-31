using System.Net;
using System.Net.Http.Json;
using Microsoft.Extensions.DependencyInjection;
using Nomi.Server.Api;
using Nomi.Server.Data;

namespace Nomi.Server.Tests;

public class UsageTests(NomiApiFactory factory) : IClassFixture<NomiApiFactory>
{
    private readonly HttpClient _client = factory.CreateClient();
    private static string NewEmail() => $"{Guid.NewGuid():N}@example.com";
    private static string Key() => Guid.NewGuid().ToString("N");

    private Task<HttpResponseMessage> Use(string token, string meter, int amount = 1, string? key = null) =>
        _client.Send(HttpMethod.Post, "/v1/usage", token, new { meter, amount }, key ?? Key());

    [Fact]
    public async Task Free_plan_entitlements_list_every_meter()
    {
        var tokens = await _client.RegisterVerified(factory, NewEmail());
        var entitlements = await (await _client.Send(HttpMethod.Get, "/v1/entitlements", tokens.AccessToken)).Read<EntitlementsResponse>();
        Assert.Equal("free", entitlements.Plan);
        Assert.Equal(20, entitlements.Meters.Single(m => m.Name == "chat_requests").Limit);
    }

    [Fact]
    public async Task Quota_stops_at_the_limit_with_a_problem_code()
    {
        var tokens = await _client.RegisterVerified(factory, NewEmail());
        for (var i = 1; i <= 20; i++)
            Assert.Equal(i, (await (await Use(tokens.AccessToken, "chat_requests")).Read<UsageMeterState>()).Current);

        var over = await Use(tokens.AccessToken, "chat_requests");
        Assert.Equal(HttpStatusCode.Conflict, over.StatusCode);
        Assert.Equal("quota_exceeded", await over.ProblemCode());

        var usage = await (await _client.Send(HttpMethod.Get, "/v1/usage", tokens.AccessToken)).Read<UsageMeterState[]>();
        Assert.Equal(20, usage.Single(m => m.Meter == "chat_requests").Current);
    }

    [Fact]
    public async Task Concurrent_increments_never_exceed_the_quota()
    {
        var tokens = await _client.RegisterVerified(factory, NewEmail());
        var results = await Task.WhenAll(Enumerable.Range(0, 40).Select(_ => Use(tokens.AccessToken, "chat_requests")));
        Assert.Equal(20, results.Count(r => r.StatusCode == HttpStatusCode.OK));
        Assert.Equal(20, results.Count(r => r.StatusCode == HttpStatusCode.Conflict));
    }

    [Fact]
    public async Task Retrying_with_the_same_idempotency_key_counts_once()
    {
        var tokens = await _client.RegisterVerified(factory, NewEmail());
        var key = Key();
        var first = await (await Use(tokens.AccessToken, "chat_requests", 2, key)).Read<UsageMeterState>();
        var retry = await (await Use(tokens.AccessToken, "chat_requests", 2, key)).Read<UsageMeterState>();
        Assert.Equal(2, first.Current);
        Assert.Equal(2, retry.Current);

        var concurrent = Key();
        var replays = await Task.WhenAll(Enumerable.Range(0, 6).Select(_ => Use(tokens.AccessToken, "chat_requests", 1, concurrent)));
        Assert.All(replays, r => Assert.Equal(HttpStatusCode.OK, r.StatusCode));
        var usage = await (await _client.Send(HttpMethod.Get, "/v1/usage", tokens.AccessToken)).Read<UsageMeterState[]>();
        Assert.Equal(3, usage.Single(m => m.Meter == "chat_requests").Current);

        var mismatch = await Use(tokens.AccessToken, "chat_requests", 5, key);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, mismatch.StatusCode);
        Assert.Equal("idempotency_mismatch", await mismatch.ProblemCode());
    }

    [Fact]
    public async Task Fixed_meters_can_be_released_but_never_go_below_zero()
    {
        var tokens = await _client.RegisterVerified(factory, NewEmail());
        Assert.Equal(1, (await (await Use(tokens.AccessToken, "routines")).Read<UsageMeterState>()).Current);
        Assert.Equal(0, (await (await Use(tokens.AccessToken, "routines", -3)).Read<UsageMeterState>()).Current);
        Assert.Equal(HttpStatusCode.BadRequest, (await Use(tokens.AccessToken, "chat_requests", -1)).StatusCode);
    }

    [Fact]
    public async Task Usage_rejects_bad_requests()
    {
        var tokens = await _client.RegisterVerified(factory, NewEmail());
        Assert.Equal(HttpStatusCode.Unauthorized, (await _client.PostAsJsonAsync("/v1/usage", new { meter = "chat_requests", amount = 1 })).StatusCode);
        Assert.Equal("invalid_meter", await (await Use(tokens.AccessToken, "inconnu")).ProblemCode());
        var noKey = await _client.Send(HttpMethod.Post, "/v1/usage", tokens.AccessToken, new { meter = "chat_requests", amount = 1 });
        Assert.Equal(HttpStatusCode.BadRequest, noKey.StatusCode);
    }

    [Fact]
    public async Task Maintenance_purges_expired_rows_only()
    {
        var tokens = await _client.RegisterVerified(factory, NewEmail());
        await Use(tokens.AccessToken, "chat_requests");
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<NomiDbContext>();
        await Maintenance.PurgeAsync(db, DateTimeOffset.UtcNow);
        Assert.NotEmpty(db.UsageEvents);
        await Maintenance.PurgeAsync(db, DateTimeOffset.UtcNow.AddDays(400));
        Assert.Empty(db.UsageEvents);
        Assert.Empty(db.EmailCodes);
    }

    [Fact]
    public async Task OpenApi_documents_the_required_idempotency_header()
    {
        using var document = System.Text.Json.JsonDocument.Parse(await _client.GetStringAsync("/openapi/v1.json"));
        var parameters = document.RootElement.GetProperty("paths").GetProperty("/v1/usage").GetProperty("post").GetProperty("parameters");
        var header = parameters.EnumerateArray().Single(p => p.GetProperty("name").GetString() == "Idempotency-Key");
        Assert.Equal("header", header.GetProperty("in").GetString());
        Assert.True(header.GetProperty("required").GetBoolean());
    }

    [Fact]
    public async Task Health_endpoints_report_liveness_and_readiness()
    {
        Assert.Equal(HttpStatusCode.OK, (await _client.GetAsync("/healthz")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await _client.GetAsync("/readyz")).StatusCode);
    }

    [Fact]
    public async Task Unverified_email_cannot_consume_quota()
    {
        var tokens = await _client.Register(NewEmail());
        var response = await Use(tokens.AccessToken, "chat_requests");
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Equal("email_unverified", await response.ProblemCode());
    }

    [Fact]
    public async Task Usage_is_isolated_between_accounts()
    {
        var first = await _client.RegisterVerified(factory, NewEmail());
        var second = await _client.RegisterVerified(factory, NewEmail());
        Assert.Equal(1, (await (await Use(first.AccessToken, "chat_requests")).Read<UsageMeterState>()).Current);
        // Le second compte ne voit ni ne modifie la consommation du premier.
        var usage = await (await _client.Send(HttpMethod.Get, "/v1/usage", second.AccessToken)).Read<UsageMeterState[]>();
        Assert.Equal(0, usage.Single(m => m.Meter == "chat_requests").Current);
        Assert.Equal(1, (await (await Use(second.AccessToken, "chat_requests")).Read<UsageMeterState>()).Current);
        var firstUsage = await (await _client.Send(HttpMethod.Get, "/v1/usage", first.AccessToken)).Read<UsageMeterState[]>();
        Assert.Equal(1, firstUsage.Single(m => m.Meter == "chat_requests").Current);
    }
}
