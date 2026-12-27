using Microsoft.EntityFrameworkCore;
using NotesApp.Api.Data;
using NotesApp.Api.Models;

namespace NotesApp.Api.Repositories;

// Oracle: só as duas consultas de tags mudam. O provider da Oracle não traduz LINQ sobre a lista de tags,
// então o JSON é aberto em linhas com JSON_TABLE. O resto (paginação, ordenação, dono) continua em LINQ.
// Os valores interpolados viram parâmetros, não texto concatenado: não há injeção de SQL.
public class OracleNoteRepository(AppDbContext context) : NoteRepository(context)
{
    protected override IQueryable<Note> FilterByTag(IQueryable<Note> query, Guid userId, string lowerTag)
    {
        // Vira "Id IN (subconsulta)" na mesma ida ao banco. O dono também entra aqui, para o Oracle não abrir
        // o JSON das notas de todo mundo.
        var noteIds = _context.Database.SqlQuery<int>($"""
            SELECT n."Id" AS "Value"
            FROM "Notes" n
            WHERE n."UserId" = {userId}
              AND EXISTS (
                SELECT 1
                FROM JSON_TABLE(n."Tags", '$[*]' COLUMNS (tag VARCHAR2(4000) PATH '$')) t
                WHERE LOWER(t.tag) = {lowerTag})
            """);

        return query.Where(n => noteIds.Contains(n.Id));
    }

    // TRIM(...) IS NOT NULL também descarta as tags em branco: no Oracle, texto vazio é NULL
    internal override IQueryable<string> BuildDistinctTagsQuery(Guid userId)
        => _context.Database.SqlQuery<string>($"""
            SELECT MIN(TRIM(t.tag)) AS "Value"
            FROM "Notes" n
            CROSS APPLY JSON_TABLE(n."Tags", '$[*]' COLUMNS (tag VARCHAR2(4000) PATH '$')) t
            WHERE n."UserId" = {userId}
              AND TRIM(t.tag) IS NOT NULL
            GROUP BY LOWER(TRIM(t.tag))
            """)
            .OrderBy(tag => tag.ToLower());
}
