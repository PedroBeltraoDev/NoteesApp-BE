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
            ["ConnectionStrings:DefaultConnection"] = "Database=unused"
        })
        .Build();

    // Produção não define a variável: tem de continuar no PostgreSQL
    [Theory]
    [InlineData(null, DatabaseProvider.Postgres)]
    [InlineData("", DatabaseProvider.Postgres)]
    [InlineData("postgres", DatabaseProvider.Postgres)]
    [InlineData("SqlServer", DatabaseProvider.SqlServer)]
    [InlineData(" sqlserver ", DatabaseProvider.SqlServer)]
    public void Provider_DefaultsToPostgres(string? value, DatabaseProvider expected)
        => Assert.Equal(expected, Configuration(value).GetDatabaseProvider());

    [Theory]
    [InlineData("oracle")]
    [InlineData("1")]
    public void UnknownProvider_StopsTheStartup(string value)
        => Assert.Throws<InvalidOperationException>(() => new ServiceCollection().AddNotesDatabase(Configuration(value)));

    [Theory]
    [InlineData(null, "Npgsql.EntityFrameworkCore.PostgreSQL", typeof(ReportRepository))]
    [InlineData("SqlServer", "Microsoft.EntityFrameworkCore.SqlServer", typeof(SqlServerReportRepository))]
    public void Provider_ChoosesContextAndReport(string? value, string providerName, Type reportType)
    {
        using var provider = new ServiceCollection().AddNotesDatabase(Configuration(value)).BuildServiceProvider();
        using var scope = provider.CreateScope();

        Assert.Equal(providerName, scope.ServiceProvider.GetRequiredService<AppDbContext>().Database.ProviderName);
        Assert.IsType(reportType, scope.ServiceProvider.GetRequiredService<IReportRepository>());
    }

    // As migrations atuais do PostgreSQL não podem ser misturadas com as do SQL Server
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

        Assert.Equal("20260305141253_InitialCreate", postgres[0]);
        Assert.Contains(sqlServer, m => m.EndsWith("_InitialSqlServer"));
        Assert.Empty(postgres.Intersect(sqlServer));
    }

    // A interface é covariante: uma fábrica do SqlServerAppDbContext também atenderia por AppDbContext, e o
    // "dotnet ef database update --context AppDbContext" usaria as migrations do SQL Server
    [Fact]
    public void NoDesignTimeFactory_CanHijackThePostgresContext()
        => Assert.DoesNotContain(typeof(AppDbContext).Assembly.GetTypes(),
            type => typeof(IDesignTimeDbContextFactory<AppDbContext>).IsAssignableFrom(type));
}
