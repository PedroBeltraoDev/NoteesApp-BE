using Microsoft.EntityFrameworkCore;
using NotesApp.Api.Data;
using NotesApp.Api.Models;

namespace NotesApp.Api.Repositories;

// SQL Server: chama a procedure criada na migration AddNotesReportProcedure
public class SqlServerReportRepository : IReportRepository
{
    private readonly AppDbContext _context;

    public SqlServerReportRepository(AppDbContext context)
    {
        _context = context;
    }

    public async Task<IReadOnlyList<NotesReportRow>> GetNotesByFolderAndTagAsync(
        Guid userId, DateTime? from, DateTime? toExclusive)
    {
        // A interpolação do SqlQuery vira parâmetro (@p0...), não texto concatenado: não há injeção de SQL
        var rows = await _context.Database
            .SqlQuery<NotesReportRow>(
                $"EXEC dbo.usp_NotesByFolderAndTag @UserId = {userId}, @From = {from}, @ToExclusive = {toExclusive}")
            .ToListAsync();

        // O conversor de UTC do SqlServerAppDbContext vale para as entidades, não para o resultado de SqlQuery
        return rows
            .Select(r => r with { LastActivityAt = DateTime.SpecifyKind(r.LastActivityAt, DateTimeKind.Utc) })
            .ToList();
    }
}
