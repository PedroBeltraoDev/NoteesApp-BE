using System.Net;
using System.Net.Http.Json;
using NotesApp.Blazor.Models;
using NotesApp.Blazor.Services;

namespace NotesApp.Blazor.Tests;

public static class TestData
{
    public static readonly DateTime Now = new(2026, 12, 23, 12, 0, 0, DateTimeKind.Utc);

    public static Session Session(string access = "access-1", string refresh = "refresh-1", DateTime? expires = null) => new(
        access, Now.AddMinutes(15), refresh, expires ?? DateTime.UtcNow.AddDays(14),
        new SessionUser(Guid.Parse("11111111-1111-1111-1111-111111111111"), "ana@teste.com"));

    public static Note Note(int id = 1, string title = "Comprar café", string content = "Do bom", bool pinned = false,
        int? folderId = null, string? folder = null, params string[] tags)
        => new(id, title, content, Now, null, folderId, folder, tags, pinned);

    public static Folder Folder(int id = 1, string name = "Trabalho", int count = 0) => new(id, name, count, Now);

    public static NotesPage Page(IReadOnlyList<Note> notes, int page = 1, int totalPages = 1)
        => new(notes, new Pagination(page, NotesApi.PageSize, notes.Count, totalPages));

    public static HttpResponseMessage Ok(object? data, object? pagination = null)
        => Json(HttpStatusCode.OK, new { success = true, message = "ok", data, pagination });

    public static HttpResponseMessage Fail(HttpStatusCode status, string message, string? code = null) => Json(status, new
    {
        success = false,
        message,
        errors = code is null ? null : new Dictionary<string, string[]> { ["code"] = [code] }
    });

    private static HttpResponseMessage Json(HttpStatusCode status, object body)
        => new(status) { Content = JsonContent.Create(body) };
}

/// <summary>localStorage de mentira. Duas SessionStore sobre a mesma instância simulam duas abas.</summary>
public sealed class FakeSessionStorage : ISessionStorage
{
    private readonly SemaphoreSlim _lock = new(1, 1);

    public Session? Stored { get; set; }
    public Func<Task>? OnChanged { get; private set; }

    public Task<Session?> ReadAsync() => Task.FromResult(Stored);

    public Task WriteAsync(Session? session)
    {
        Stored = session;
        return Task.CompletedTask;
    }

    public async Task RunExclusiveAsync(Func<Task> work)
    {
        await _lock.WaitAsync();
        try { await work(); }
        finally { _lock.Release(); }
    }

    public Task WatchAsync(Func<Task> onChanged)
    {
        OnChanged = onChanged;
        return Task.CompletedTask;
    }
}

public sealed record SentRequest(HttpMethod Method, string PathAndQuery, string? Token, string? Body);

/// <summary>Servidor de mentira: grava o que recebeu e responde com a função informada.</summary>
public sealed class StubServer(Func<SentRequest, Task<HttpResponseMessage>> respond) : HttpMessageHandler
{
    private readonly List<SentRequest> _requests = [];

    public StubServer(Func<SentRequest, HttpResponseMessage> respond) : this(r => Task.FromResult(respond(r))) { }

    public IReadOnlyList<SentRequest> Requests { get { lock (_requests) return [.. _requests]; } }

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var sent = new SentRequest(
            request.Method,
            request.RequestUri!.PathAndQuery,
            request.Headers.Authorization?.Parameter,
            request.Content is null ? null : await request.Content.ReadAsStringAsync(cancellationToken));

        lock (_requests) _requests.Add(sent);
        return await respond(sent);
    }
}

/// <summary>Os serviços do front montados como em produção, trocando só o navegador e a rede.</summary>
public sealed class ClientStack
{
    public ClientStack(HttpMessageHandler server, FakeSessionStorage storage)
    {
        Session = new SessionStore(storage, TimeProvider.System);
        var publicApi = new ApiClient(Client(server));
        var refresher = new TokenRefresher(publicApi, Session, storage);

        Auth = new AuthService(publicApi, Session);
        Notes = new NotesApi(new ApiClient(Client(new AuthHeaderHandler(Session, refresher) { InnerHandler = server })));
    }

    public SessionStore Session { get; }
    public AuthService Auth { get; }
    public NotesApi Notes { get; }

    public static async Task<ClientStack> CreateAsync(HttpMessageHandler server, FakeSessionStorage storage)
    {
        var stack = new ClientStack(server, storage);
        await stack.Session.InitializeAsync();
        return stack;
    }

    private static HttpClient Client(HttpMessageHandler handler)
        => new(handler, disposeHandler: false) { BaseAddress = new Uri("http://localhost/") };
}
