using System.Net;
using NotesApp.Api.Tests;
using NotesApp.Blazor.Models;
using NotesApp.Blazor.Services;
using Xunit;

namespace NotesApp.Blazor.Tests;

// O cliente Blazor contra a API de verdade (em memória). Os modelos do front são uma cópia dos DTOs da API:
// se alguém renomear um campo ou mudar uma rota de um lado só, é aqui que quebra.
// A lista de tags e o filtro por tag usam unnest do Postgres, que o provider em memória não traduz: ficam de fora.
public class ApiContractTests(InMemoryApiFactory factory) : IClassFixture<InMemoryApiFactory>
{
    private const string Password = "senha-segura-123";

    private readonly FakeSessionStorage _storage = new();

    private static string NewEmail() => $"user-{Guid.NewGuid():N}@teste.com";

    private async Task<ClientStack> RegisterAsync()
    {
        var app = new ClientStack(factory.Server.CreateHandler(), _storage);
        await app.Auth.RegisterAsync(NewEmail(), Password);
        return app;
    }

    [Fact]
    public async Task Register_StartsACompleteSession()
    {
        var email = NewEmail();
        var app = new ClientStack(factory.Server.CreateHandler(), _storage);

        await app.Auth.RegisterAsync(email, Password);

        var session = app.Session.Current!;
        Assert.True(app.Session.IsAuthenticated);
        Assert.Equal(email, session.User.Email);
        Assert.NotEqual(Guid.Empty, session.User.Id);
        Assert.NotEmpty(session.RefreshToken);
        Assert.True(session.AccessTokenExpiresAt > DateTime.UtcNow);
    }

    [Fact]
    public async Task Demo_BringsTheDeadline()
    {
        var app = new ClientStack(factory.Server.CreateHandler(), _storage);

        await app.Auth.StartDemoAsync();

        Assert.True(app.Session.Current!.User.IsDemo);
        Assert.True(app.Session.Current.User.DemoExpiresAt > DateTime.UtcNow);
    }

    [Fact]
    public async Task Notes_FullCycle()
    {
        var app = await RegisterAsync();
        var folder = await app.Notes.CreateFolderAsync("Trabalho");

        var created = await app.Notes.CreateNoteAsync(new NoteInput("Título", "", folder.Id, ["Urgente"], true));
        Assert.Equal(("Título", "", folder.Id, "Trabalho", true),
            (created.Title, created.Content, created.FolderId, created.Folder, created.IsPinned));

        var page = await app.Notes.GetNotesAsync(new NotesQuery(1, folder.Id));
        Assert.Equal(created.Id, Assert.Single(page.Items).Id);
        Assert.Equal(new Pagination(1, NotesApi.PageSize, 1, 1), page.Pagination);
        Assert.Equal(["Urgente"], page.Items[0].Tags);
        Assert.Equal(1, Assert.Single(await app.Notes.GetFoldersAsync()).NoteCount);

        var updated = await app.Notes.UpdateNoteAsync(created.Id, NoteInput.From(created) with { Title = "Novo", FolderId = null });
        Assert.Equal(("Novo", null), (updated.Title, updated.FolderId));

        await app.Notes.DeleteNoteAsync(created.Id);
        Assert.Empty((await app.Notes.GetNotesAsync(new NotesQuery())).Items);
    }

    [Fact]
    public async Task Folders_RenameConflictAndDelete()
    {
        var app = await RegisterAsync();
        var folder = await app.Notes.CreateFolderAsync("Casa");

        var error = await Assert.ThrowsAsync<ApiException>(() => app.Notes.CreateFolderAsync("casa"));
        Assert.Equal((HttpStatusCode.Conflict, "Já existe uma pasta com esse nome"), (error.Status!.Value, error.Message));

        Assert.Equal("Lar", (await app.Notes.RenameFolderAsync(folder.Id, "Lar")).Name);
        await app.Notes.DeleteFolderAsync(folder.Id);
        Assert.Empty(await app.Notes.GetFoldersAsync());
    }

    [Fact]
    public async Task InvalidAccessToken_IsRenewedByTheRealApi()
    {
        var app = await RegisterAsync();
        var before = app.Session.Current!;
        await app.Session.SetAsync(before with { AccessToken = "token-invalido" });

        await Task.WhenAll(app.Notes.GetFoldersAsync(), app.Notes.GetFoldersAsync(), app.Notes.GetNotesAsync(new NotesQuery()));

        Assert.True(app.Session.IsAuthenticated);
        Assert.NotEqual(before.RefreshToken, app.Session.Current!.RefreshToken);
    }

    [Fact]
    public async Task Logout_RevokesTheRefreshTokenOnTheServer()
    {
        var app = await RegisterAsync();
        var old = app.Session.Current!;

        await app.Auth.LogoutAsync();
        await app.Session.SetAsync(old with { AccessToken = "token-invalido" });

        await Assert.ThrowsAsync<ApiException>(() => app.Notes.GetFoldersAsync());
        Assert.False(app.Session.IsAuthenticated);
    }

    [Fact]
    public async Task ResetPassword_WithAnUnknownToken_BringsTheCodeTheScreenExpects()
    {
        var app = new ClientStack(factory.Server.CreateHandler(), _storage);

        var error = await Assert.ThrowsAsync<ApiException>(() => app.Auth.ResetPasswordAsync("nao-existe", Password));

        Assert.Equal("invalid_reset_token", error.Code);
    }

    [Fact]
    public async Task ForgotPassword_ReachesTheApi()
    {
        var app = new ClientStack(factory.Server.CreateHandler(), _storage);

        // Sem servidor de e-mail configurado nos testes: o 503 prova que a rota e o corpo estão certos
        var error = await Assert.ThrowsAsync<ApiException>(() => app.Auth.RequestPasswordResetAsync(NewEmail()));

        Assert.Equal(HttpStatusCode.ServiceUnavailable, error.Status);
    }
}
