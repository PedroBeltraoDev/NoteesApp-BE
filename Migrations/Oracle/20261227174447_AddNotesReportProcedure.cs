using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace NotesApp.Api.Migrations.Oracle
{
    /// <inheritdoc />
    public partial class AddNotesReportProcedure : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Tags é um array JSON: JSON_TABLE o abre em linhas e OUTER APPLY mantém as notas sem tag.
            // COUNT(DISTINCT) conta uma vez só a nota que tem "Casa" e "casa".
            // As linhas saem por p_result: em PL/SQL, o SELECT de uma procedure precisa de um cursor para chegar a quem chama.
            migrationBuilder.Sql(@"
CREATE OR REPLACE PROCEDURE SP_NOTES_BY_FOLDER_TAG (
    p_user_id      IN  RAW,
    p_from         IN  TIMESTAMP DEFAULT NULL,
    p_to_exclusive IN  TIMESTAMP DEFAULT NULL,
    p_result       OUT SYS_REFCURSOR
) AS
BEGIN
    OPEN p_result FOR
        SELECT
            f.""Id"" AS folder_id,
            f.""Name"" AS folder_name,
            MIN(t.tag) AS tag,
            COUNT(DISTINCT n.""Id"") AS note_count,
            COUNT(DISTINCT CASE WHEN n.""IsPinned"" THEN n.""Id"" END) AS pinned_count,
            MAX(COALESCE(n.""UpdatedAt"", n.""CreatedAt"")) AS last_activity_at
        FROM ""Notes"" n
        LEFT JOIN ""Folders"" f ON f.""Id"" = n.""FolderId""
        OUTER APPLY (
            SELECT TRIM(j.tag) AS tag
            FROM JSON_TABLE(n.""Tags"", '$[*]' COLUMNS (tag VARCHAR2(4000) PATH '$')) j
            WHERE TRIM(j.tag) IS NOT NULL
        ) t
        WHERE n.""UserId"" = p_user_id
          AND (p_from IS NULL OR n.""CreatedAt"" >= p_from)
          AND (p_to_exclusive IS NULL OR n.""CreatedAt"" < p_to_exclusive)
        GROUP BY f.""Id"", f.""Name"", LOWER(t.tag)
        ORDER BY LOWER(f.""Name"") NULLS LAST, LOWER(t.tag) NULLS LAST;
END;");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("DROP PROCEDURE SP_NOTES_BY_FOLDER_TAG");
        }
    }
}
