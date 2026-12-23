using NotesApp.Api.Models;

namespace NotesApp.Api.Repositories;

public interface IReportRepository
{
    /// <summary>Notas do usuário criadas em [from, toExclusive), agrupadas por pasta e tag.</summary>
    Task<IReadOnlyList<NotesReportRow>> GetNotesByFolderAndTagAsync(Guid userId, DateTime? from, DateTime? toExclusive);
}
