using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using NotesApp.Api.Data;
using NotesApp.Api.Repositories;
using Xunit;

namespace NotesApp.Api.Tests;

public class DatabaseSetupTests
{
    private static IConfiguration Configuration(string? provider) => new ConfigurationBuilder()
        .AddInMemoryCollection(new Dictionary<string, string?>
        {
            [DatabaseSetup.ProviderKey] = provider,
            ["ConnectionStrings:DefaultConnection"] = provider == "Oracle" ? "Data Source=unused" : "Database=unused"
        })
        .Build();

    // Produção não define a variável: tem de continuar no PostgreSQL
    [Theory]
    [InlineData(null, DatabaseProvider.Postgres)]
    [InlineData("", DatabaseProvider.Postgres)]
    [InlineData("postgres", DatabaseProvider.Postgres)]
    [InlineData("SqlServer", DatabaseProvider.SqlServer)]
    [InlineData(" sqlserver ", DatabaseProvider.SqlServer)]
    [InlineData("oracle", DatabaseProvider.Oracle)]
    public void Provider_DefaultsToPostgres(string? value, DatabaseProvider expected)
        => Assert.Equal(expected, Configuration(value).GetDatabaseProvider());

    [Theory]
    [InlineData("mysql")]
    [InlineData("1")]
    public void UnknownProvider_StopsTheStartup(string value)
        => Assert.Throws<InvalidOperationException>(() => new ServiceCollection().AddNotesDatabase(Configuration(value)));

    [Theory]
    [InlineData(null, "Npgsql.EntityFrameworkCore.PostgreSQL", typeof(NoteRepository), typeof(ReportRepository))]
    [InlineData("SqlServer", "Microsoft.EntityFrameworkCore.SqlServer", typeof(NoteRepository), typeof(SqlServerReportRepository))]
    [InlineData("Oracle", "Oracle.EntityFrameworkCore", typeof(OracleNoteRepository), typeof(OracleReportRepository))]
    public void Provider_ChoosesContextAndRepositories(string? value, string providerName, Type noteType, Type reportType)
    {
        using var provider = new ServiceCollection().AddNotesDatabase(Configuration(value)).BuildServiceProvider();
        using var scope = provider.CreateScope();

        Assert.Equal(providerName, scope.ServiceProvider.GetRequiredService<AppDbContext>().Database.ProviderName);
        Assert.IsType(noteType, scope.ServiceProvider.GetRequiredService<INoteRepository>());
        Assert.IsType(reportType, scope.ServiceProvider.GetRequiredService<IReportRepository>());
    }

    // As migrations atuais do PostgreSQL não podem ser misturadas com as dos outros bancos
    [Fact]
    public void Migrations_AreSeparatedByDatabase()
    {
        static string[] MigrationsOf(string? value)
        {
            using var provider = new ServiceCollection().AddNotesDatabase(Configuration(value)).BuildServiceProvider();
            using var scope = provider.CreateScope();
            return scope.ServiceProvider.GetRequiredService<AppDbContext>().Database.GetMigrations().ToArray();
        }

        var postgres = MigrationsOf(null);
        var sqlServer = MigrationsOf("SqlServer");
        var oracle = MigrationsOf("Oracle");

        Assert.Equal("20260305141253_InitialCreate", postgres[0]);
        Assert.Contains(sqlServer, m => m.EndsWith("_InitialSqlServer"));
        Assert.Contains(oracle, m => m.EndsWith("_InitialOracle"));
        Assert.Empty(postgres.Intersect(sqlServer.Concat(oracle)));
        Assert.Empty(sqlServer.Intersect(oracle));
    }

    // A interface é covariante: uma fábrica do SqlServerAppDbContext também atenderia por AppDbContext, e o
    // "dotnet ef database update --context AppDbContext" usaria as migrations do SQL Server
    [Fact]
    public void NoDesignTimeFactory_CanHijackThePostgresContext()
        => Assert.DoesNotContain(typeof(AppDbContext).Assembly.GetTypes(),
            type => typeof(IDesignTimeDbContextFactory<AppDbContext>).IsAssignableFrom(type));
}
