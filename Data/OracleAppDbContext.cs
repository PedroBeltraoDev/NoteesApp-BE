using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using NotesApp.Api.Models;

namespace NotesApp.Api.Data;

/// <summary>
/// O mesmo modelo do <see cref="AppDbContext"/>, com o que muda no Oracle (23ai ou mais novo: as colunas bool são BOOLEAN).
/// Contexto separado pelo mesmo motivo do <see cref="SqlServerAppDbContext"/>: um conjunto de migrations por contexto
/// (Migrations/Oracle). Também não pode ter um IDesignTimeDbContextFactory.
/// </summary>
public class OracleAppDbContext : AppDbContext
{
    public OracleAppDbContext(DbContextOptions<OracleAppDbContext> options) : base(options) { }

    protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
        => optionsBuilder.AddInterceptors(EmptyContentInterceptor.Instance);

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        base.ConfigureConventions(configurationBuilder);
        configurationBuilder.Properties<DateTime>().HaveConversion<UtcDateTimeConverter>();
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<Note>(entity =>
        {
            // No Oracle, texto vazio É NULL: com NOT NULL, a nota só com título seria recusada (ORA-01400).
            // Na leitura, o EmptyContentInterceptor devolve o texto vazio.
            entity.Property(e => e.Content).IsRequired(false);

            // As tags são um array JSON. O padrão, NVARCHAR2(2000), não comporta o limite da API (20 tags de 50
            // caracteres): cada letra acentuada ocupa 6 no JSON ("\u00E9")
            entity.PrimitiveCollection(e => e.Tags).HasColumnType("CLOB");
        });

        // O Oracle não tem índice filtrado; mas ele já não indexa as linhas em que a coluna é NULL (as contas comuns).
        // O nome único da pasta é um índice em LOWER("Name"), escrito à mão na migration, como no PostgreSQL.
        modelBuilder.Entity<User>()
            .HasIndex(e => e.DemoExpiresAt)
            .HasFilter(null);
    }

    private sealed class EmptyContentInterceptor : IMaterializationInterceptor
    {
        public static readonly EmptyContentInterceptor Instance = new();

        public object InitializedInstance(MaterializationInterceptionData materializationData, object entity)
        {
            if (entity is Note note)
                note.Content ??= string.Empty;

            return entity;
        }
    }
}
