namespace NotesApp.Blazor.Models;

// Contrato da API visto pelo cliente. É uma cópia proposital dos DTOs: referenciar o projeto da API levaria
// ASP.NET Core e EF para o navegador. Os testes de contrato (ApiContractTests) acusam se os dois lados divergirem.

public sealed record ApiResponse<T>(
    bool Success,
    string? Message,
    T? Data,
    Dictionary<string, string[]>? Errors,
    Pagination? Pagination);

public sealed record Pagination(int Page, int PageSize, int TotalItems, int TotalPages);

public sealed record SessionUser(Guid Id, string Email, bool IsDemo = false, DateTime? DemoExpiresAt = null);

public sealed record Session(
    string AccessToken,
    DateTime AccessTokenExpiresAt,
    string RefreshToken,
    DateTime RefreshTokenExpiresAt,
    SessionUser User);

public sealed record Note(
    int Id,
    string Title,
    string Content,
    DateTime CreatedAt,
    DateTime? UpdatedAt,
    int? FolderId,
    string? Folder,
    IReadOnlyList<string> Tags,
    bool IsPinned);

public sealed record Folder(int Id, string Name, int NoteCount, DateTime CreatedAt);

public sealed record NoteInput(string Title, string Content, int? FolderId, IReadOnlyList<string> Tags, bool IsPinned)
{
    public static NoteInput From(Note note) => new(note.Title, note.Content, note.FolderId, note.Tags, note.IsPinned);
}

public sealed record NotesQuery(int Page = 1, int? FolderId = null, string? Tag = null);

public sealed record NotesPage(IReadOnlyList<Note> Items, Pagination Pagination);
