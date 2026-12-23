using System.Net;
using NotesApp.Blazor.Models;

namespace NotesApp.Blazor.Services;

public interface INotesApi
{
    Task<NotesPage> GetNotesAsync(NotesQuery query, CancellationToken cancellationToken = default);
    Task<Note> CreateNoteAsync(NoteInput note);
    Task<Note> UpdateNoteAsync(int id, NoteInput note);
    Task DeleteNoteAsync(int id);
    Task<IReadOnlyList<string>> GetTagsAsync();
    Task<IReadOnlyList<Folder>> GetFoldersAsync();
    Task<Folder> CreateFolderAsync(string name);
    Task<Folder> RenameFolderAsync(int id, string name);
    Task DeleteFolderAsync(int id);
}

public sealed class NotesApi(ApiClient api) : INotesApi
{
    public const int PageSize = 12;

    public async Task<NotesPage> GetNotesAsync(NotesQuery query, CancellationToken cancellationToken = default)
    {
        var path = $"api/notes?page={query.Page}&pageSize={PageSize}";
        if (query.FolderId is { } folderId)
            path += $"&folderId={folderId}";
        if (!string.IsNullOrWhiteSpace(query.Tag))
            path += $"&tag={Uri.EscapeDataString(query.Tag)}";

        var response = await api.SendAsync<List<Note>>(HttpMethod.Get, path, cancellationToken: cancellationToken);

        if (response is not { Data: { } items, Pagination: { } pagination })
            throw new ApiException(HttpStatusCode.OK, "Erro no servidor. Tente novamente em instantes.");

        return new NotesPage(items, pagination);
    }

    public Task<Note> CreateNoteAsync(NoteInput note) => api.SendForDataAsync<Note>(HttpMethod.Post, "api/notes", note);

    public Task<Note> UpdateNoteAsync(int id, NoteInput note)
        => api.SendForDataAsync<Note>(HttpMethod.Put, $"api/notes/{id}", note);

    public Task DeleteNoteAsync(int id) => api.SendAsync<object>(HttpMethod.Delete, $"api/notes/{id}");

    public async Task<IReadOnlyList<string>> GetTagsAsync()
        => await api.SendForDataAsync<List<string>>(HttpMethod.Get, "api/notes/tags");

    public async Task<IReadOnlyList<Folder>> GetFoldersAsync()
        => await api.SendForDataAsync<List<Folder>>(HttpMethod.Get, "api/folders");

    public Task<Folder> CreateFolderAsync(string name)
        => api.SendForDataAsync<Folder>(HttpMethod.Post, "api/folders", new { name });

    public Task<Folder> RenameFolderAsync(int id, string name)
        => api.SendForDataAsync<Folder>(HttpMethod.Put, $"api/folders/{id}", new { name });

    public Task DeleteFolderAsync(int id) => api.SendAsync<object>(HttpMethod.Delete, $"api/folders/{id}");
}
