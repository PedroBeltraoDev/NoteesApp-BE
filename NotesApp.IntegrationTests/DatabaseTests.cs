using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using NotesApp.Api.Models;
using Xunit;

namespace NotesApp.IntegrationTests;

// Os mesmos casos nos três bancos: se um deles se comportar diferente, o teste dele falha.
public sealed class SqlServerTests(SqlServerFixture fixture) : DatabaseTests(fixture), IClassFixture<SqlServerFixture>
{
    // Se alguém voltar a cascata para SET NULL, a migration falha com o erro 1785; aqui fica dito o que se espera
    [Fact]
    public async Task FolderForeignKey_IsNoAction()
    {
        var action = await Fixture.WithDatabaseAsync(db => db.Database
            .SqlQuery<string>($"SELECT delete_referential_action_desc AS Value FROM sys.foreign_keys WHERE name = 'FK_Notes_Folders_FolderId'")
            .SingleAsync());

        Assert.Equal("NO_ACTION", action);
    }
}

public sealed class OracleTests(OracleFixture fixture) : DatabaseTests(fixture), IClassFixture<OracleFixture>;

public sealed class PostgresTests(PostgresFixture fixture) : DatabaseTests(fixture), IClassFixture<PostgresFixture>;

public abstract class DatabaseTests(DatabaseFixture fixture)
{
    private const string Password = "senha-segura-123";

    protected DatabaseFixture Fixture { get; } = fixture;

    // ---------- Esquema

    [Fact]
    public async Task Migrations_MatchTheModel()
    {
        // Mudou o modelo e esqueceu a migration deste banco? Falha aqui
        Assert.False(await Fixture.WithDatabaseAsync(db => Task.FromResult(db.Database.HasPendingModelChanges())));
        Assert.Empty(await Fixture.WithDatabaseAsync(db => db.Database.GetPendingMigrationsAsync()));
    }

    [Fact]
    public async Task Readiness_IsHealthy()
    {
        var response = await Fixture.CreateClient().GetAsync("/api/health/ready");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    // ---------- Datas

    [Fact]
    public async Task Dates_ComeBackAsUtc()
    {
        var account = await RegisterAsync();
        await CreateNoteAsync(account, "Com data");

        var note = (await GetDataAsync(account, "/api/notes")).EnumerateArray().Single();
        var text = note.GetProperty("createdAt").GetString()!;

        Assert.EndsWith("Z", text);
        Assert.InRange(DateTimeOffset.Parse(text), DateTimeOffset.UtcNow.AddMinutes(-2), DateTimeOffset.UtcNow.AddMinutes(2));
    }

    // ---------- Tags

    [Fact]
    public async Task Tags_AreStoredFilteredAndListedIgnoringCase()
    {
        var account = await RegisterAsync();
        await CreateNoteAsync(account, "Primeira", tags: ["Casa", "urgente"]);
        await CreateNoteAsync(account, "Segunda", tags: ["casa"]);
        await CreateNoteAsync(account, "Terceira", tags: ["café"]);
        await CreateNoteAsync(account, "Sem tag");

        var byTag = await GetDataAsync(account, "/api/notes?tag=CASA&page=1&pageSize=10");
        Assert.Equal(["Segunda", "Primeira"], byTag.EnumerateArray().Select(n => n.GetProperty("title").GetString()));
        Assert.Equal(["Casa", "urgente"], byTag[1].GetProperty("tags").EnumerateArray().Select(t => t.GetString()));

        // Acento diferencia: "cafe" não encontra "café"
        Assert.Empty((await GetDataAsync(account, "/api/notes?tag=cafe")).EnumerateArray());

        var tags = await GetDataAsync(account, "/api/notes/tags");
        Assert.Equal(["café", "casa", "urgente"], tags.EnumerateArray().Select(t => t.GetString()!.ToLowerInvariant()));
    }

    [Fact]
    public async Task Tags_AcceptTheLargestListTheApiAllows()
    {
        // 20 tags de 50 letras acentuadas: no JSON cada letra vira "\u00E9", 6 vezes o tamanho
        var account = await RegisterAsync();
        var tags = Enumerable.Range(10, 20).Select(i => new string('é', 48) + i).ToArray();
        await CreateNoteAsync(account, "Cheia de tags", tags: tags);

        var note = (await GetDataAsync(account, $"/api/notes?tag={tags[^1].ToUpperInvariant()}")).EnumerateArray().Single();
        Assert.Equal(tags, note.GetProperty("tags").EnumerateArray().Select(t => t.GetString()));
    }

    // ---------- Conteúdo

    [Fact]
    public async Task EmptyContent_ComesBackAsEmptyText()
    {
        // A nota pode ter só o título. No Oracle, texto vazio é NULL: não pode dar erro nem virar null na resposta
        var account = await RegisterAsync();
        await CreateNoteAsync(account, "Só o título", content: "");

        var note = (await GetDataAsync(account, "/api/notes")).EnumerateArray().Single();
        Assert.Equal("", note.GetProperty("content").GetString());
    }

    // ---------- Paginação

    [Fact]
    public async Task Pages_KeepTheOrderAndTheTotal()
    {
        var account = await RegisterAsync();
        await CreateNoteAsync(account, "Fixada", pinned: true, tags: ["lista"]);
        foreach (var title in new[] { "Um A", "Dois", "Três" })
            await CreateNoteAsync(account, title, tags: ["lista"]);

        async Task<string[]> TitlesAsync(int page) => (await GetDataAsync(account, $"/api/notes?tag=lista&page={page}&pageSize=3"))
            .EnumerateArray().Select(n => n.GetProperty("title").GetString()!).ToArray();

        Assert.Equal(["Fixada", "Três", "Dois"], await TitlesAsync(1));
        Assert.Equal(["Um A"], await TitlesAsync(2));

        var body = await account.Client.GetFromJsonAsync<JsonElement>("/api/notes?tag=lista&page=2&pageSize=3");
        Assert.Equal(4, body.GetProperty("pagination").GetProperty("totalItems").GetInt32());
    }

    // ---------- Pastas

    [Fact]
    public async Task FolderName_IsUniquePerUserIgnoringCaseButNotAccents()
    {
        var account = await RegisterAsync();
        await CreateFolderAsync(account, "Ideias");

        // Direto no banco, sem a checagem do serviço: quem barra é o índice
        await Assert.ThrowsAsync<DbUpdateException>(() => AddFolderDirectlyAsync(account.Id, "IDEIAS"));
        await AddFolderDirectlyAsync(account.Id, "Idéias");

        var other = await RegisterAsync();
        await AddFolderDirectlyAsync(other.Id, "ideias");
    }

    [Fact]
    public async Task SimultaneousFolderCreation_CreatesOnlyOne()
    {
        var account = await RegisterAsync();

        var responses = await Task.WhenAll(Enumerable.Range(0, 6)
            .Select(i => account.Client.PostAsJsonAsync("/api/folders", new { name = i % 2 == 0 ? "Corrida" : "CORRIDA" })));

        Assert.Single(responses, r => r.StatusCode == HttpStatusCode.Created);
        Assert.Equal(5, responses.Count(r => r.StatusCode == HttpStatusCode.Conflict));
    }

    [Fact]
    public async Task DeletingFolder_KeepsItsNotesWithoutFolder()
    {
        var account = await RegisterAsync();
        await CreateNoteAsync(account, "Fica", folder: "Temporária");
        var folderId = (await GetDataAsync(account, "/api/folders"))[0].GetProperty("id").GetInt32();

        var response = await account.Client.DeleteAsync($"/api/folders/{folderId}");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var note = (await GetDataAsync(account, "/api/notes")).EnumerateArray().Single();
        Assert.Equal("Fica", note.GetProperty("title").GetString());
        Assert.Equal(JsonValueKind.Null, note.GetProperty("folderId").ValueKind);
    }

    // ---------- Exclusão em cascata

    [Fact]
    public async Task DeletingAccount_RemovesEverythingOfItAndNothingElse()
    {
        var account = await RegisterAsync();
        var other = await RegisterAsync();
        await CreateNoteAsync(account, "Na pasta", folder: "Trabalho");
        await CreateNoteAsync(account, "Solta");
        await CreateNoteAsync(other, "De outra pessoa", folder: "Trabalho");

        var response = await account.Client.PostAsJsonAsync("/api/auth/delete-account", new { password = Password });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        Assert.Equal((0, 0, 0, 0), await CountRowsAsync(account.Id));
        Assert.Equal((1, 1, 1, 1), await CountRowsAsync(other.Id));
    }

    [Fact]
    public async Task ExpiredDemo_IsRemovedWhenAnotherStarts()
    {
        var expired = new User { Email = $"{Guid.NewGuid():N}@demo.teste", PasswordHash = "x", IsDemo = true, DemoExpiresAt = DateTime.UtcNow.AddMinutes(-1) };
        await Fixture.WithDatabaseAsync(db =>
        {
            db.Add(new Folder
            {
                User = expired,
                Name = "Exemplos",
                Notes = [new Note { User = expired, Title = "Demo", Content = "Conteúdo de exemplo", Tags = ["demo"] }]
            });
            return db.SaveChangesAsync();
        });

        var response = await Fixture.CreateClient().PostAsync("/api/auth/demo", null);
        Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());

        Assert.Equal((0, 0, 0, 0), await CountRowsAsync(expired.Id));
    }

    // ---------- Recuperação de senha

    [Fact]
    public async Task ResetLink_WorksOnceEvenWithSimultaneousRequests()
    {
        // As duas contas ficam sem link em aberto (NULL): o índice único precisa aceitar as duas
        var account = await RegisterAsync();
        await RegisterAsync();

        var client = Fixture.CreateClient();
        await client.PostAsJsonAsync("/api/auth/forgot-password", new { email = account.Email });
        var token = Fixture.Emails.LastTokenFor(account.Email);

        var responses = await Task.WhenAll(Enumerable.Range(0, 8)
            .Select(i => client.PostAsJsonAsync("/api/auth/reset-password", new { token, password = $"senha-nova-{i}-123" })));

        Assert.Single(responses, r => r.StatusCode == HttpStatusCode.OK);
        Assert.Equal(7, responses.Count(r => r.StatusCode == HttpStatusCode.BadRequest));
    }

    // ---------- Relatório por pasta e tag

    [Fact]
    public async Task Report_GroupsByFolderAndTag()
    {
        var account = await RegisterAsync();
        var other = await RegisterAsync();
        await CreateNoteAsync(other, "De outra pessoa", folder: "Casa", tags: ["contas"]);

        await CreateNoteAsync(account, "Luz", folder: "Casa", tags: ["contas", "urgente"], pinned: true);
        await CreateNoteAsync(account, "Água", folder: "Casa", tags: ["Contas"]);
        await CreateNoteAsync(account, "Pintura", folder: "Casa");
        await CreateNoteAsync(account, "Solta", tags: ["contas"]);
        await CreateNoteAsync(account, "Solta sem tag");

        Assert.Equal(
            [
                ("Casa", "contas", 2, 1),
                ("Casa", "urgente", 1, 1),
                ("Casa", null, 1, 0),
                (null, "contas", 1, 0),
                (null, null, 1, 0)
            ],
            await ReportAsync(account));
    }

    [Fact]
    public async Task Report_CountsANoteOncePerTagAndIgnoresBlankTags()
    {
        // A API já limpa as tags; estas simulam dados antigos gravados sem essa limpeza
        var account = await RegisterAsync();
        await AddNoteDirectlyAsync(account.Id, "Repetida", DateTime.UtcNow, ["Casa", " casa "]);
        await AddNoteDirectlyAsync(account.Id, "Em branco", DateTime.UtcNow, ["  ", ""]);

        Assert.Equal([(null, "casa", 1, 0), (null, null, 1, 0)], await ReportAsync(account));
    }

    [Fact]
    public async Task Report_PeriodIncludesBothDays()
    {
        var account = await RegisterAsync();
        await AddNoteDirectlyAsync(account.Id, "Antes", Utc(2026, 1, 9, 23, 59), ["antes"]);
        await AddNoteDirectlyAsync(account.Id, "Início", Utc(2026, 1, 10, 0, 0), ["inicio"]);
        await AddNoteDirectlyAsync(account.Id, "Fim", Utc(2026, 1, 12, 23, 59), ["fim"]);
        await AddNoteDirectlyAsync(account.Id, "Depois", Utc(2026, 1, 13, 0, 0), ["depois"]);

        Assert.Equal([(null, "fim", 1, 0), (null, "inicio", 1, 0)], await ReportAsync(account, "?from=2026-01-10&to=2026-01-12"));
        Assert.Equal([(null, "antes", 1, 0)], await ReportAsync(account, "?to=2026-01-09"));
        Assert.Equal([(null, "depois", 1, 0)], await ReportAsync(account, "?from=2026-01-13&to=9999-12-31"));
        Assert.Empty(await ReportAsync(account, "?from=2027-01-01"));

        var row = (await GetDataAsync(account, "/api/reports/notes-by-folder-tag?to=2026-01-09"))[0];
        Assert.Equal("2026-01-09T23:59:00Z", row.GetProperty("lastActivityAt").GetString());
    }

    // ---------- Apoio

    protected sealed record Account(Guid Id, string Email, HttpClient Client);

    private static DateTime Utc(int year, int month, int day, int hour, int minute)
        => new(year, month, day, hour, minute, 0, DateTimeKind.Utc);

    private async Task<Account> RegisterAsync()
    {
        var email = $"user-{Guid.NewGuid():N}@teste.com";
        var client = Fixture.CreateClient();
        var response = await client.PostAsJsonAsync("/api/auth/register", new { email, password = Password });
        Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());

        var data = (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("data");
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", data.GetProperty("accessToken").GetString());
        return new Account(data.GetProperty("user").GetProperty("id").GetGuid(), email, client);
    }

    private static async Task CreateNoteAsync(Account account, string title, string? folder = null, string[]? tags = null, bool pinned = false,
        string content = "Conteúdo da nota")
    {
        var response = await account.Client.PostAsJsonAsync("/api/notes",
            new { title, content, folder, tags = tags ?? [], isPinned = pinned });
        Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
    }

    private static async Task CreateFolderAsync(Account account, string name)
    {
        var response = await account.Client.PostAsJsonAsync("/api/folders", new { name });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    }

    private static async Task<JsonElement> GetDataAsync(Account account, string url)
    {
        var response = await account.Client.GetAsync(url);
        var body = await response.Content.ReadAsStringAsync();
        Assert.True(response.IsSuccessStatusCode, $"{url}: {body}");
        return JsonDocument.Parse(body).RootElement.GetProperty("data");
    }

    // A grafia da tag no resultado pode variar entre os bancos ("Contas"/"contas"); o que importa é o grupo
    private static async Task<(string? Folder, string? Tag, int Notes, int Pinned)[]> ReportAsync(Account account, string query = "")
        => (await GetDataAsync(account, "/api/reports/notes-by-folder-tag" + query)).EnumerateArray()
            .Select(r => (
                r.GetProperty("folderName").GetString(),
                r.GetProperty("tag").GetString()?.ToLowerInvariant(),
                r.GetProperty("noteCount").GetInt32(),
                r.GetProperty("pinnedCount").GetInt32()))
            .ToArray();

    private Task<int> AddFolderDirectlyAsync(Guid userId, string name) => Fixture.WithDatabaseAsync(db =>
    {
        db.Folders.Add(new Folder { UserId = userId, Name = name });
        return db.SaveChangesAsync();
    });

    private Task<int> AddNoteDirectlyAsync(Guid userId, string title, DateTime createdAt, List<string> tags) => Fixture.WithDatabaseAsync(db =>
    {
        db.Notes.Add(new Note { UserId = userId, Title = title, Content = "Conteúdo da nota", CreatedAt = createdAt, Tags = tags });
        return db.SaveChangesAsync();
    });

    private Task<(int Users, int Folders, int Notes, int Tokens)> CountRowsAsync(Guid userId) => Fixture.WithDatabaseAsync(async db => (
        await db.Users.CountAsync(u => u.Id == userId),
        await db.Folders.CountAsync(f => f.UserId == userId),
        await db.Notes.CountAsync(n => n.UserId == userId),
        await db.RefreshTokens.CountAsync(t => t.UserId == userId)));
}
