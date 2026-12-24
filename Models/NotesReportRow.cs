namespace NotesApp.Api.Models;

// Uma linha do relatório por pasta e tag. FolderId nulo = notas sem pasta; Tag nula = notas sem tag
public record NotesReportRow
{
    public int? FolderId { get; init; }
    public string? FolderName { get; init; }
    public string? Tag { get; init; }
    public int NoteCount { get; init; }
    public int PinnedCount { get; init; }
    public DateTime LastActivityAt { get; init; }
}
