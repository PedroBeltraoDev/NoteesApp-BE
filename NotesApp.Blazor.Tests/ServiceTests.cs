using System.Net;
using System.Security.Claims;
using NotesApp.Blazor.Models;
using NotesApp.Blazor.Services;
using Xunit;
using static NotesApp.Blazor.Tests.TestData;

namespace NotesApp.Blazor.Tests;

public class ApiClientTests
{
    private static ApiClient Client(StubServer server) => new(new HttpClient(server) { BaseAddress = new Uri("http://localhost/") });

    [Fact]
    public async Task ApiError_KeepsStatusMessageAndCode()
    {
        var client = Client(new StubServer(_ => Fail(HttpStatusCode.Conflict, "Já existe uma pasta com esse nome", "dup")));

        var error = await Assert.ThrowsAsync<ApiException>(() => client.SendAsync<object>(HttpMethod.Get, "x"));

        Assert.Equal((HttpStatusCode.Conflict, "Já existe uma pasta com esse nome", "dup"), (error.Status!.Value, error.Message, error.Code));
    }

    [Fact]
    public async Task HtmlErrorPage_BecomesAReadableMessage()
    {
        var client = Client(new StubServer(_ => new HttpResponseMessage(HttpStatusCode.BadGateway) { Content = new StringContent("<html>") }));

        var error = await Assert.ThrowsAsync<ApiException>(() => client.SendAsync<object>(HttpMethod.Get, "x"));

        Assert.Equal("Erro no servidor. Tente novamente em instantes.", error.Message);
    }

    [Fact]
    public async Task ServerUnreachable_HasNoStatus()
    {
        var client = Client(new StubServer((Func<SentRequest, HttpResponseMessage>)(_ => throw new HttpRequestException("offline"))));

        var error = await Assert.ThrowsAsync<ApiException>(() => client.SendAsync<object>(HttpMethod.Get, "x"));

        Assert.Null(error.Status);
    }

    [Fact]
    public async Task CancelledByTheCaller_IsNotReportedAsAnError()
    {
        var client = Client(new StubServer(_ => Ok(null)));

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => client.SendAsync<object>(HttpMethod.Get, "x", cancellationToken: new CancellationToken(true)));
    }
}

public class NotesApiTests
{
    [Fact]
    public async Task GetNotes_EscapesTheTagAndSendsOnlyTheFiltersInUse()
    {
        var server = new StubServer(_ => Ok(Array.Empty<object>(), new { page = 1, pageSize = 12, totalItems = 0, totalPages = 0 }));
        var api = new NotesApi(new ApiClient(new HttpClient(server) { BaseAddress = new Uri("http://localhost/") }));

        await api.GetNotesAsync(new NotesQuery(2, 7, "a&b c"));
        await api.GetNotesAsync(new NotesQuery());

        Assert.Equal("/api/notes?page=2&pageSize=12&folderId=7&tag=a%26b%20c", server.Requests[0].PathAndQuery);
        Assert.Equal("/api/notes?page=1&pageSize=12", server.Requests[1].PathAndQuery);
    }
}

public class SessionTests
{
    private readonly FakeSessionStorage _storage = new();

    [Fact]
    public async Task ExpiredRefreshToken_MeansLoggedOut()
    {
        _storage.Stored = Session(expires: DateTime.UtcNow.AddMinutes(-1));
        var session = new SessionStore(_storage, TimeProvider.System);

        await session.InitializeAsync();

        Assert.False(session.IsAuthenticated);
    }

    [Fact]
    public async Task LogoutInAnotherTab_LogsOutHere()
    {
        _storage.Stored = Session();
        var session = new SessionStore(_storage, TimeProvider.System);
        await session.InitializeAsync();
        using var provider = new SessionAuthenticationStateProvider(session);
        var notified = 0;
        provider.AuthenticationStateChanged += _ => notified++;

        _storage.Stored = null;
        await _storage.OnChanged!();

        Assert.Equal(1, notified);
        Assert.False((await provider.GetAuthenticationStateAsync()).User.Identity!.IsAuthenticated);
    }

    [Fact]
    public async Task AuthenticationState_ExposesTheUser()
    {
        _storage.Stored = Session();
        var session = new SessionStore(_storage, TimeProvider.System);
        await session.InitializeAsync();
        using var provider = new SessionAuthenticationStateProvider(session);

        var user = (await provider.GetAuthenticationStateAsync()).User;

        Assert.True(user.Identity!.IsAuthenticated);
        Assert.Equal("ana@teste.com", user.Identity.Name);
        Assert.Equal("11111111-1111-1111-1111-111111111111", user.FindFirstValue(ClaimTypes.NameIdentifier));
    }

    [Fact]
    public async Task Logout_WorksEvenWithTheServerDown()
    {
        _storage.Stored = Session();
        var app = await ClientStack.CreateAsync(new StubServer(_ => Fail(HttpStatusCode.ServiceUnavailable, "fora")), _storage);

        await app.Auth.LogoutAsync();

        Assert.False(app.Session.IsAuthenticated);
        Assert.Null(_storage.Stored);
    }

    [Fact]
    public async Task WrongPassword_DoesNotTryToRefresh()
    {
        var server = new StubServer(_ => Fail(HttpStatusCode.Unauthorized, "E-mail ou senha inválidos"));
        var app = await ClientStack.CreateAsync(server, _storage);

        var error = await Assert.ThrowsAsync<ApiException>(() => app.Auth.LoginAsync("a@b.com", "errada"));

        Assert.Equal("E-mail ou senha inválidos", error.Message);
        Assert.Single(server.Requests);
    }
}

public class ReturnUrlTests
{
    [Theory]
    [InlineData(null, "http://localhost/")]
    [InlineData("", "http://localhost/")]
    [InlineData("?pasta=3", "http://localhost/?pasta=3")]
    [InlineData("https://malicioso.com", "http://localhost/")]
    [InlineData("//malicioso.com", "http://localhost/")]
    [InlineData("http://localhost.malicioso.com/", "http://localhost/")]
    [InlineData("javascript:alert(1)", "http://localhost/")]
    public void OnlyAcceptsPathsInsideTheApp(string? returnUrl, string expected)
        => Assert.Equal(expected, ReturnUrl.Sanitize(returnUrl, "http://localhost/"));

    // Navegadores leem "\" como "/": o resultado pode ser uma página inexistente, mas nunca outro site
    [Theory]
    [InlineData("/\\malicioso.com")]
    [InlineData("\\\\malicioso.com")]
    [InlineData("/\t/malicioso.com")]
    public void DisguisedAddresses_NeverLeaveTheSite(string returnUrl)
        => Assert.Equal("localhost", new Uri(ReturnUrl.Sanitize(returnUrl, "http://localhost/")).Host);
}

public class FolderColorTests
{
    // Valores gerados pelo noteColor.ts do front Vue: a mesma pasta tem a mesma cor nos dois
    [Theory]
    [InlineData("Trabalho", "amber")]
    [InlineData("Exemplos", "green")]
    [InlineData("Família", "amber")]
    [InlineData("  familia ", "amber")]
    [InlineData("Receitas & Compras de Dezembro", "sky")]
    [InlineData("Ideias 💡", "amber")]
    [InlineData(null, "none")]
    [InlineData("  ", "none")]
    public void Name_MatchesTheVueFrontend(string? folder, string expected)
        => Assert.Equal(expected, FolderColor.Name(folder));
}
