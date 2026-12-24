namespace NotesApp.Api.DTOs;

public class NotesReportRowDto
{
    /// <summary>Nulo quando as notas estão sem pasta.</summary>
    public int? FolderId { get; set; }
    public string? FolderName { get; set; }

    /// <summary>Nula quando as notas não têm tag.</summary>
    public string? Tag { get; set; }

    public int NoteCount { get; set; }
    public int PinnedCount { get; set; }

    /// <summary>Última criação ou edição entre as notas da linha.</summary>
    public DateTime LastActivityAt { get; set; }
}
