using NotesApp.Api.Models;

namespace NotesApp.Api.Services;

public interface IReportService
{
    /// <summary>Período em dias (UTC), com o primeiro e o último incluídos. Sem datas, considera todas as notas.</summary>
    Task<IReadOnlyList<NotesReportRow>> GetNotesByFolderAndTagAsync(Guid userId, DateOnly? from, DateOnly? to);
}
