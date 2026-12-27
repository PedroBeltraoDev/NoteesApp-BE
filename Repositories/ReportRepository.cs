using Microsoft.EntityFrameworkCore;
using NotesApp.Api.Data;
using NotesApp.Api.Models;

namespace NotesApp.Api.Repositories;

// PostgreSQL: a consulta é LINQ, para o relatório não exigir uma migration no banco de produção.
// As regras são as mesmas das procedures do SQL Server e do Oracle; os testes de integração rodam os mesmos casos nos três.
public class ReportRepository : IReportRepository
{
    private readonly AppDbContext _context;

    public ReportRepository(AppDbContext context)
    {
        _context = context;
    }

    public async Task<IReadOnlyList<NotesReportRow>> GetNotesByFolderAndTagAsync(
        Guid userId, DateTime? from, DateTime? toExclusive)
    {
        var notes = _context.Notes.Where(n => n.UserId == userId);

        if (from is not null)
            notes = notes.Where(n => n.CreatedAt >= from);

        if (toExclusive is not null)
            notes = notes.Where(n => n.CreatedAt < toExclusive);

        // DefaultIfEmpty mantém as notas sem tag (LEFT JOIN)
        var tagged = notes.SelectMany(
            n => n.Tags.Where(t => t.Trim() != "").DefaultIfEmpty(),
            (n, tag) => new
            {
                n.Id,
                n.FolderId,
                FolderName = n.Folder!.Name,
                Tag = tag!.Trim(),
                n.IsPinned,
                ActivityAt = n.UpdatedAt ?? n.CreatedAt
            });

        // Distinct: a mesma nota com "Casa" e "casa" conta uma vez só
        return await tagged
            .GroupBy(x => new { x.FolderId, x.FolderName, Tag = x.Tag.ToLower() })
            .OrderBy(g => g.Key.FolderId == null)
            .ThenBy(g => g.Key.FolderName!.ToLower())
            .ThenBy(g => g.Key.Tag == null)
            .ThenBy(g => g.Key.Tag)
            .Select(g => new NotesReportRow
            {
                FolderId = g.Key.FolderId,
                FolderName = g.Key.FolderName,
                Tag = g.Min(x => x.Tag),
                NoteCount = g.Select(x => x.Id).Distinct().Count(),
                PinnedCount = g.Where(x => x.IsPinned).Select(x => x.Id).Distinct().Count(),
                LastActivityAt = g.Max(x => x.ActivityAt)
            })
            .AsNoTracking()
            .ToListAsync();
    }
}
