using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using NotesApp.Api.Models;

namespace NotesApp.Api.Data;

/// <summary>
/// O mesmo modelo do <see cref="AppDbContext"/>, com o que muda no SQL Server.
/// É um contexto separado porque o EF guarda um conjunto de migrations por contexto (Migrations/SqlServer).
/// Não crie um IDesignTimeDbContextFactory para ele: a interface é covariante, e "dotnet ef --context AppDbContext"
/// passaria a usar este contexto (e as migrations erradas).
/// </summary>
public class SqlServerAppDbContext : AppDbContext
{
    // Ignora maiúsculas (CI), mas não acentos (AS), como o lower(Name) do PostgreSQL.
    // Explícita para não depender da collation do servidor.
    private const string CaseInsensitive = "Latin1_General_100_CI_AS";

    public SqlServerAppDbContext(DbContextOptions<SqlServerAppDbContext> options) : base(options) { }

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        base.ConfigureConventions(configurationBuilder);

        // datetime2 não guarda o fuso: sem isto a data voltaria sem Kind e o JSON sairia sem o "Z"
        configurationBuilder.Properties<DateTime>().HaveConversion<UtcDateTimeConverter>();
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        // O SQL Server recusa dois caminhos de cascata até a mesma tabela (erro 1785), e SET NULL também conta:
        // Users -> Notes e Users -> Folders -> Notes. Este vira NO ACTION no banco, e quem solta as notas da pasta
        // é o EF (FolderRepository.DeleteAsync já as carrega).
        modelBuilder.Entity<Note>()
            .HasOne(e => e.Folder)
            .WithMany(f => f.Notes)
            .HasForeignKey(e => e.FolderId)
            .OnDelete(DeleteBehavior.ClientSetNull);

        // No PostgreSQL é um índice em lower(Name), escrito à mão na migration; aqui a collation resolve
        modelBuilder.Entity<Folder>(entity =>
        {
            entity.Property(e => e.Name).UseCollation(CaseInsensitive);
            entity.HasIndex(e => new { e.UserId, e.Name }).IsUnique();
        });

        // O índice único de PasswordResetTokenHash não precisa de ajuste: o provider já põe "IS NOT NULL" no filtro
        // (o SQL Server só aceita um NULL em índice único)
        modelBuilder.Entity<User>()
            .HasIndex(e => e.DemoExpiresAt)
            .HasFilter("[IsDemo] = 1");
    }

    private sealed class UtcDateTimeConverter() : ValueConverter<DateTime, DateTime>(
        value => value,
        value => DateTime.SpecifyKind(value, DateTimeKind.Utc));
}
