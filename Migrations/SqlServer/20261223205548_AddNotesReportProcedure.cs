using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace NotesApp.Api.Migrations.SqlServer
{
    /// <inheritdoc />
    public partial class AddNotesReportProcedure : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Tags é um array JSON: OPENJSON o abre em linhas e OUTER APPLY mantém as notas sem tag.
            // COUNT(DISTINCT) conta uma vez só a nota que tem "Casa" e "casa".
            // As collations são explícitas para o agrupamento não depender da configuração do servidor;
            // a binária no MIN deixa sempre a mesma grafia no resultado.
            migrationBuilder.Sql(@"
CREATE OR ALTER PROCEDURE dbo.usp_NotesByFolderAndTag
    @UserId      uniqueidentifier,
    @From        datetime2 = NULL,
    @ToExclusive datetime2 = NULL
AS
BEGIN
    SET NOCOUNT ON;

    SELECT
        f.Id AS FolderId,
        f.Name AS FolderName,
        MIN(t.Tag COLLATE Latin1_General_100_BIN2) AS Tag,
        COUNT(DISTINCT n.Id) AS NoteCount,
        COUNT(DISTINCT CASE WHEN n.IsPinned = 1 THEN n.Id END) AS PinnedCount,
        MAX(COALESCE(n.UpdatedAt, n.CreatedAt)) AS LastActivityAt
    FROM dbo.Notes AS n
    LEFT JOIN dbo.Folders AS f ON f.Id = n.FolderId
    OUTER APPLY (
        SELECT TRIM(j.[value]) COLLATE Latin1_General_100_CI_AS AS Tag
        FROM OPENJSON(n.Tags) WITH ([value] nvarchar(max) '$') AS j
        WHERE TRIM(j.[value]) <> N''
    ) AS t
    WHERE n.UserId = @UserId
      AND (@From IS NULL OR n.CreatedAt >= @From)
      AND (@ToExclusive IS NULL OR n.CreatedAt < @ToExclusive)
    GROUP BY f.Id, f.Name, t.Tag
    ORDER BY
        CASE WHEN f.Id IS NULL THEN 1 ELSE 0 END, f.Name,
        CASE WHEN t.Tag IS NULL THEN 1 ELSE 0 END, t.Tag;
END");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("DROP PROCEDURE IF EXISTS dbo.usp_NotesByFolderAndTag;");
        }
    }
}
