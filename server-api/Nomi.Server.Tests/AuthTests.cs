using System.Net;
using System.Net.Http.Json;
using Microsoft.Extensions.DependencyInjection;
using Nomi.Server.Api;
using Nomi.Server.Auth;
using Nomi.Server.Data;

namespace Nomi.Server.Tests;

public class AuthTests(NomiApiFactory factory) : IClassFixture<NomiApiFactory>
{
    private readonly HttpClient _client = factory.CreateClient();
    private static string NewEmail() => $"{Guid.NewGuid():N}@example.com";

    [Fact]
    public async Task Register_login_and_refresh_rotate_tokens()
    {
        var email = NewEmail();
        var registered = await _client.Register(email);
        Assert.Equal("free", registered.Plan);

        var login = await _client.PostAsJsonAsync("/v1/auth/login", new { email = email.ToUpperInvariant(), password = "mot-de-passe-solide" });
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        var tokens = await login.Read<Auth>();

        var refreshed = await (await _client.PostAsJsonAsync("/v1/auth/refresh", new { refreshToken = tokens.RefreshToken })).Read<Auth>();
        Assert.NotEqual(tokens.RefreshToken, refreshed.RefreshToken);
        Assert.Equal(HttpStatusCode.OK, (await _client.Send(HttpMethod.Get, "/v1/account", refreshed.AccessToken)).StatusCode);
    }

    [Fact]
    public async Task Reusing_a_rotated_refresh_token_closes_the_whole_session()
    {
        var first = await _client.Register(NewEmail());
        var second = await (await _client.PostAsJsonAsync("/v1/auth/refresh", new { refreshToken = first.RefreshToken })).Read<Auth>();

        var replay = await _client.PostAsJsonAsync("/v1/auth/refresh", new { refreshToken = first.RefreshToken });
        Assert.Equal(HttpStatusCode.Unauthorized, replay.StatusCode);
        Assert.Equal("refresh_token_reused", await replay.ProblemCode());

        var stolen = await _client.PostAsJsonAsync("/v1/auth/refresh", new { refreshToken = second.RefreshToken });
        Assert.Equal(HttpStatusCode.Unauthorized, stolen.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await _client.Send(HttpMethod.Get, "/v1/account", second.AccessToken)).StatusCode);
    }

    [Fact]
    public async Task Concurrent_refreshes_of_one_token_yield_a_single_winner()
    {
        var tokens = await _client.Register(NewEmail());
        var attempts = await Task.WhenAll(Enumerable.Range(0, 8).Select(_ =>
            _client.PostAsJsonAsync("/v1/auth/refresh", new { refreshToken = tokens.RefreshToken })));
        Assert.True(attempts.Count(r => r.StatusCode == HttpStatusCode.OK) <= 1);
    }

    [Fact]
    public async Task Bad_credentials_and_bad_input_return_problem_codes()
    {
        var email = NewEmail();
        await _client.Register(email);

        var wrong = await _client.PostAsJsonAsync("/v1/auth/login", new { email, password = "pas-le-bon-mot" });
        Assert.Equal(HttpStatusCode.Unauthorized, wrong.StatusCode);
        Assert.Equal("invalid_credentials", await wrong.ProblemCode());

        var unknown = await _client.PostAsJsonAsync("/v1/auth/login", new { email = NewEmail(), password = "pas-le-bon-mot" });
        Assert.Equal("invalid_credentials", await unknown.ProblemCode());

        var taken = await _client.PostAsJsonAsync("/v1/auth/register", new { email, password = "mot-de-passe-solide" });
        Assert.Equal(HttpStatusCode.Conflict, taken.StatusCode);
        Assert.Equal("email_taken", await taken.ProblemCode());

        var weak = await _client.PostAsJsonAsync("/v1/auth/register", new { email = NewEmail(), password = "court" });
        Assert.Equal(HttpStatusCode.BadRequest, weak.StatusCode);
        Assert.Equal("validation_failed", await weak.ProblemCode());

        var refresh = await _client.PostAsJsonAsync("/v1/auth/refresh", new { refreshToken = "inconnu" });
        Assert.Equal("invalid_refresh_token", await refresh.ProblemCode());
    }

    [Fact]
    public async Task Email_verification_uses_a_single_use_code_with_limited_attempts()
    {
        var email = NewEmail();
        var tokens = await _client.Register(email);
        var code = factory.Emails.CodeFor(email);

        for (var i = 0; i < EmailCodes.MaxAttempts; i++)
            Assert.Equal(HttpStatusCode.BadRequest, (await _client.Send(HttpMethod.Post, "/v1/auth/email/verify", tokens.AccessToken, new { code = "00000-00000" })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await _client.Send(HttpMethod.Post, "/v1/auth/email/verify", tokens.AccessToken, new { code })).StatusCode);

        Assert.Equal(HttpStatusCode.Accepted, (await _client.Send(HttpMethod.Post, "/v1/auth/email/resend", tokens.AccessToken)).StatusCode);
        var fresh = factory.Emails.CodeFor(email);
        Assert.Equal(HttpStatusCode.NoContent, (await _client.Send(HttpMethod.Post, "/v1/auth/email/verify", tokens.AccessToken, new { code = fresh.ToLowerInvariant() })).StatusCode);

        var account = await (await _client.Send(HttpMethod.Get, "/v1/account", tokens.AccessToken)).Read<AccountView>();
        Assert.True(account.EmailVerified);
    }

    [Fact]
    public async Task Password_reset_does_not_reveal_accounts_and_closes_sessions()
    {
        var unknown = await _client.PostAsJsonAsync("/v1/auth/password/forgot", new { email = NewEmail() });
        Assert.Equal(HttpStatusCode.Accepted, unknown.StatusCode);

        var email = NewEmail();
        var tokens = await _client.Register(email);
        var sent = factory.Emails.Sent(email);
        Assert.Equal(HttpStatusCode.Accepted, (await _client.PostAsJsonAsync("/v1/auth/password/forgot", new { email })).StatusCode);
        var code = await factory.Emails.NextCodeAsync(email, sent);

        var reset = await _client.PostAsJsonAsync("/v1/auth/password/reset", new { email, code, newPassword = "nouveau-mot-de-passe" });
        Assert.Equal(HttpStatusCode.NoContent, reset.StatusCode);
        var again = await _client.PostAsJsonAsync("/v1/auth/password/reset", new { email, code, newPassword = "encore-un-autre-mot" });
        Assert.Equal("invalid_code", await again.ProblemCode());

        Assert.Equal(HttpStatusCode.Unauthorized, (await _client.PostAsJsonAsync("/v1/auth/refresh", new { refreshToken = tokens.RefreshToken })).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await _client.Send(HttpMethod.Get, "/v1/account", tokens.AccessToken)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await _client.PostAsJsonAsync("/v1/auth/login", new { email, password = "nouveau-mot-de-passe" })).StatusCode);
    }

    [Fact]
    public async Task Beta_invite_grants_ultra_and_respects_its_use_limit()
    {
        var code = "ABCD" + Codes.New(12);
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<NomiDbContext>();
            db.BetaInvites.Add(new BetaInvite { Id = Guid.NewGuid(), CodeHash = Codes.Hash("invite", code), MaxUses = 1, CreatedAt = DateTimeOffset.UtcNow, ExpiresAt = DateTimeOffset.UtcNow.AddDays(1) });
            await db.SaveChangesAsync();
        }

        var invalid = await _client.PostAsJsonAsync("/v1/auth/register", new { email = NewEmail(), password = "mot-de-passe-solide", betaInviteCode = "FAUX-CODE" });
        Assert.Equal("invalid_invite", await invalid.ProblemCode());

        var invited = await _client.Register(NewEmail(), invite: code.ToLowerInvariant());
        Assert.Equal("ultra", invited.Plan);

        var spent = await _client.PostAsJsonAsync("/v1/auth/register", new { email = NewEmail(), password = "mot-de-passe-solide", betaInviteCode = code });
        Assert.Equal("invalid_invite", await spent.ProblemCode());
    }

    [Fact]
    public async Task Logout_revokes_the_refresh_token()
    {
        var tokens = await _client.Register(NewEmail());
        Assert.Equal(HttpStatusCode.NoContent, (await _client.Send(HttpMethod.Post, "/v1/auth/logout", tokens.AccessToken)).StatusCode);
        Assert.Equal("session_revoked", await (await _client.Send(HttpMethod.Get, "/v1/account", tokens.AccessToken)).ProblemCode());
        Assert.Equal("unauthorized", await (await _client.Send(HttpMethod.Get, "/v1/account", null)).ProblemCode());
        Assert.Equal(HttpStatusCode.Unauthorized, (await _client.PostAsJsonAsync("/v1/auth/refresh", new { refreshToken = tokens.RefreshToken })).StatusCode);
    }
}
