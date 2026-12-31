using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Nomi.Server.Api;

namespace Nomi.Server.Tests;

public class AccountTests(NomiApiFactory factory) : IClassFixture<NomiApiFactory>
{
    private readonly HttpClient _client = factory.CreateClient();
    private static string NewEmail() => $"{Guid.NewGuid():N}@example.com";

    private async Task<Auth> Login(string email, string password = "mot-de-passe-solide") =>
        await (await _client.PostAsJsonAsync("/v1/auth/login", new { email, password })).Read<Auth>();

    [Fact]
    public async Task Locale_can_be_changed_and_is_validated()
    {
        var tokens = await _client.RegisterVerified(factory, NewEmail());
        var updated = await (await _client.Send(HttpMethod.Patch, "/v1/account", tokens.AccessToken, new { locale = "pt-BR" })).Read<AccountView>();
        Assert.Equal("pt-BR", updated.Locale);
        var bad = await _client.Send(HttpMethod.Patch, "/v1/account", tokens.AccessToken, new { locale = "<script>" });
        Assert.Equal(HttpStatusCode.BadRequest, bad.StatusCode);
    }

    [Fact]
    public async Task Sessions_are_listed_and_can_be_revoked_one_by_one()
    {
        var email = NewEmail();
        var laptop = await _client.Register(email);
        var phone = await Login(email);

        var sessions = await (await _client.Send(HttpMethod.Get, "/v1/account/sessions", laptop.AccessToken)).Read<SessionView[]>();
        Assert.Equal(2, sessions.Length);
        var other = sessions.Single(s => !s.Current);

        Assert.Equal(HttpStatusCode.NoContent, (await _client.Send(HttpMethod.Delete, $"/v1/account/sessions/{other.Id}", laptop.AccessToken)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await _client.Send(HttpMethod.Get, "/v1/account", phone.AccessToken)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await _client.PostAsJsonAsync("/v1/auth/refresh", new { refreshToken = phone.RefreshToken })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _client.Send(HttpMethod.Delete, $"/v1/account/sessions/{other.Id}", laptop.AccessToken)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _client.Send(HttpMethod.Delete, $"/v1/account/sessions/{Guid.NewGuid()}", laptop.AccessToken)).StatusCode);
    }

    [Fact]
    public async Task Changing_the_password_keeps_this_session_and_closes_the_others()
    {
        var email = NewEmail();
        var current = await _client.Register(email);
        var other = await Login(email);

        var wrong = await _client.Send(HttpMethod.Post, "/v1/account/password", current.AccessToken, new { currentPassword = "pas-le-bon-mot", newPassword = "nouveau-mot-de-passe" });
        Assert.Equal("invalid_credentials", await wrong.ProblemCode());

        var changed = await _client.Send(HttpMethod.Post, "/v1/account/password", current.AccessToken, new { currentPassword = "mot-de-passe-solide", newPassword = "nouveau-mot-de-passe" });
        Assert.Equal(HttpStatusCode.NoContent, changed.StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await _client.Send(HttpMethod.Get, "/v1/account", current.AccessToken)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await _client.Send(HttpMethod.Get, "/v1/account", other.AccessToken)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await _client.PostAsJsonAsync("/v1/auth/refresh", new { refreshToken = current.RefreshToken })).StatusCode);
    }

    [Fact]
    public async Task Export_contains_server_metadata_and_no_secrets()
    {
        var email = NewEmail();
        var tokens = await _client.Register(email);
        var response = await _client.Send(HttpMethod.Get, "/v1/account/export", tokens.AccessToken);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadAsStringAsync();
        Assert.Contains(email, body);
        Assert.DoesNotContain("argon2", body, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain(tokens.RefreshToken, body);
        using var document = JsonDocument.Parse(body);
        Assert.True(document.RootElement.TryGetProperty("sessions", out _));
        Assert.True(document.RootElement.GetProperty("security").TryGetProperty("emailVerifiedAt", out _));
    }

    [Fact]
    public async Task Deleting_the_account_requires_the_password_and_removes_everything()
    {
        var email = NewEmail();
        var tokens = await _client.Register(email);
        await _client.Send(HttpMethod.Post, "/v1/usage", tokens.AccessToken, new { meter = "chat_requests", amount = 1 }, Guid.NewGuid().ToString("N"));

        var wrong = await _client.Send(HttpMethod.Post, "/v1/account/deletion", tokens.AccessToken, new { password = "pas-le-bon-mot" });
        Assert.Equal(HttpStatusCode.Unauthorized, wrong.StatusCode);

        Assert.Equal(HttpStatusCode.NoContent, (await _client.Send(HttpMethod.Post, "/v1/account/deletion", tokens.AccessToken, new { password = "mot-de-passe-solide" })).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await _client.Send(HttpMethod.Get, "/v1/account", tokens.AccessToken)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await _client.PostAsJsonAsync("/v1/auth/login", new { email, password = "mot-de-passe-solide" })).StatusCode);
        await _client.Register(email);
    }
}
