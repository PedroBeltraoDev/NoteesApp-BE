using System.Data;
using System.Data.Common;
using Microsoft.EntityFrameworkCore;
using NotesApp.Api.Data;
using NotesApp.Api.Models;
using Oracle.ManagedDataAccess.Client;

namespace NotesApp.Api.Repositories;

// Oracle: chama a procedure criada na migration AddNotesReportProcedure.
// Diferente do SQL Server, uma procedure em PL/SQL não devolve linhas por si só: ela abre um cursor e o entrega
// num parâmetro de saída (SYS_REFCURSOR). Por isso a chamada é feita direto no driver.
public class OracleReportRepository : IReportRepository
{
    private readonly AppDbContext _context;

    public OracleReportRepository(AppDbContext context)
    {
        _context = context;
    }

    public async Task<IReadOnlyList<NotesReportRow>> GetNotesByFolderAndTagAsync(
        Guid userId, DateTime? from, DateTime? toExclusive)
    {
        await _context.Database.OpenConnectionAsync();
        try
        {
            await using var command = CreateCommand(userId, from, toExclusive);

            var rows = new List<NotesReportRow>();
            await using var reader = await command.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                rows.Add(new NotesReportRow
                {
                    FolderId = reader.IsDBNull(0) ? null : reader.GetInt32(0),
                    FolderName = reader.IsDBNull(1) ? null : reader.GetString(1),
                    Tag = reader.IsDBNull(2) ? null : reader.GetString(2),
                    NoteCount = reader.GetInt32(3),
                    PinnedCount = reader.GetInt32(4),
                    LastActivityAt = DateTime.SpecifyKind(reader.GetDateTime(5), DateTimeKind.Utc)
                });
            }

            return rows;
        }
        finally
        {
            await _context.Database.CloseConnectionAsync();
        }
    }

    // Os tipos do Oracle ficam só neste método. Dentro do método async eles virariam campos da máquina de estados, e a API
    // carregaria o driver (13 MB) na partida mesmo usando PostgreSQL.
    private DbCommand CreateCommand(Guid userId, DateTime? from, DateTime? toExclusive)
    {
        var command = (OracleCommand)_context.Database.GetDbConnection().CreateCommand();
        command.CommandText = "SP_NOTES_BY_FOLDER_TAG";
        command.CommandType = CommandType.StoredProcedure;
        command.BindByName = true;

        // Os bytes na mesma ordem em que o EF grava o Guid na coluna RAW(16)
        command.Parameters.Add("p_user_id", OracleDbType.Raw, userId.ToByteArray(), ParameterDirection.Input);
        command.Parameters.Add("p_from", OracleDbType.TimeStamp, from, ParameterDirection.Input);
        command.Parameters.Add("p_to_exclusive", OracleDbType.TimeStamp, toExclusive, ParameterDirection.Input);
        command.Parameters.Add("p_result", OracleDbType.RefCursor, ParameterDirection.Output);

        return command;
    }
}
