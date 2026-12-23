using System.Net;
using NotesApp.Blazor.Models;
using NotesApp.Blazor.Services;
using Xunit;
using static NotesApp.Blazor.Tests.TestData;

namespace NotesApp.Blazor.Tests;

// O refresh token é de uso único: usar o mesmo duas vezes derruba todas as sessões do usuário na API.
public class TokenRefreshTests
{
    private const string RefreshPath = "/api/auth/refresh";

    private readonly FakeSessionStorage _storage = new() { Stored = Session() };

    // Aceita só o access-2; o refresh troca access-1 por access-2
    private static StubServer ServerThatExpiredTheToken() => new(async request =>
    {
        await Task.Delay(20); // dá tempo de as chamadas paralelas se cruzarem
        if (request.PathAndQuery == RefreshPath)
            return Ok(Session("access-2", "refresh-2"));

        return request.Token == "access-2" ? Ok(Array.Empty<string>()) : Fail(HttpStatusCode.Unauthorized, "Token expirado");
    });

    private static int Refreshes(StubServer server) => server.Requests.Count(r => r.PathAndQuery == RefreshPath);

    [Fact]
    public async Task SendsTheAccessToken()
    {
        var server = new StubServer(_ => Ok(Array.Empty<string>()));
        var app = await ClientStack.CreateAsync(server, _storage);

        await app.Notes.GetTagsAsync();

        Assert.Equal("access-1", Assert.Single(server.Requests).Token);
    }

    [Fact]
    public async Task ExpiredToken_RenewsAndRepeatsTheCall()
    {
        var server = ServerThatExpiredTheToken();
        var app = await ClientStack.CreateAsync(server, _storage);

        await app.Notes.GetTagsAsync();

        Assert.Equal(["access-1", null, "access-2"], server.Requests.Select(r => r.Token));
        Assert.Contains("refresh-1", server.Requests[1].Body);
        Assert.Equal("refresh-2", _storage.Stored!.RefreshToken);
        Assert.True(app.Session.IsAuthenticated);
    }

    [Fact]
    public async Task RepeatedCall_CarriesTheSameBody()
    {
        var server = new StubServer(request => request switch
        {
            { PathAndQuery: RefreshPath } => Ok(Session("access-2", "refresh-2")),
            { Token: "access-2" } => Ok(Note()),
            _ => Fail(HttpStatusCode.Unauthorized, "Token expirado")
        });
        var app = await ClientStack.CreateAsync(server, _storage);

        await app.Notes.CreateNoteAsync(new NoteInput("Título", "", null, [], false));

        Assert.Contains("\"title\":\"T", server.Requests[0].Body);
        Assert.Equal(server.Requests[0].Body, server.Requests[2].Body);
    }

    [Fact]
    public async Task ParallelCalls_RenewOnlyOnce()
    {
        var server = ServerThatExpiredTheToken();
        var app = await ClientStack.CreateAsync(server, _storage);

        await Task.WhenAll(Enumerable.Range(0, 5).Select(_ => app.Notes.GetTagsAsync()));

        Assert.Equal(1, Refreshes(server));
    }

    [Fact]
    public async Task TwoTabs_RenewOnlyOnce()
    {
        var server = ServerThatExpiredTheToken();
        var tabA = await ClientStack.CreateAsync(server, _storage);
        var tabB = await ClientStack.CreateAsync(server, _storage);

        await Task.WhenAll(tabA.Notes.GetTagsAsync(), tabB.Notes.GetTagsAsync());

        Assert.Equal(1, Refreshes(server));
        Assert.Equal("access-2", tabA.Session.Current!.AccessToken);
        Assert.Equal("access-2", tabB.Session.Current!.AccessToken);
    }

    [Theory]
    [InlineData(null, TokenRefresher.ExpiredMessage)]
    [InlineData("demo_expired", "Sua demo acabou")]
    public async Task RefusedRefresh_EndsTheSessionAndSaysWhy(string? code, string expectedNotice)
    {
        var server = new StubServer(request => Fail(HttpStatusCode.Unauthorized,
            request.PathAndQuery == RefreshPath ? "Sua demo acabou" : "Token expirado",
            request.PathAndQuery == RefreshPath ? code : null));
        var app = await ClientStack.CreateAsync(server, _storage);

        await Assert.ThrowsAsync<ApiException>(() => app.Notes.GetTagsAsync());

        Assert.False(app.Session.IsAuthenticated);
        Assert.Null(_storage.Stored);
        Assert.Equal(expectedNotice, app.Session.Notice);
    }

    [Theory]
    [InlineData(HttpStatusCode.TooManyRequests)]
    [InlineData(HttpStatusCode.ServiceUnavailable)]
    public async Task TemporaryRefreshFailure_KeepsTheSession(HttpStatusCode status)
    {
        var server = new StubServer(request => request.PathAndQuery == RefreshPath
            ? Fail(status, "Tente depois")
            : Fail(HttpStatusCode.Unauthorized, "Token expirado"));
        var app = await ClientStack.CreateAsync(server, _storage);

        var error = await Assert.ThrowsAsync<ApiException>(() => app.Notes.GetTagsAsync());

        Assert.Equal(status, error.Status);
        Assert.True(app.Session.IsAuthenticated);
        Assert.Equal("refresh-1", _storage.Stored!.RefreshToken);
    }

    [Fact]
    public async Task RenewedTokenAlsoRefused_EndsTheSessionWithoutLooping()
    {
        var server = new StubServer(request => request.PathAndQuery == RefreshPath
            ? Ok(Session("access-2", "refresh-2"))
            : Fail(HttpStatusCode.Unauthorized, "Não"));
        var app = await ClientStack.CreateAsync(server, _storage);

        await Assert.ThrowsAsync<ApiException>(() => app.Notes.GetTagsAsync());

        Assert.Equal(3, server.Requests.Count);
        Assert.False(app.Session.IsAuthenticated);
    }
}
