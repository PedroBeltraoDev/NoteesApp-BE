using Microsoft.EntityFrameworkCore;
using NotesApp.Api.Repositories;

namespace NotesApp.Api.Data;

public enum DatabaseProvider
{
    Postgres,
    SqlServer
}

public static class DatabaseSetup
{
    public const string ProviderKey = "Database:Provider";

    // Sem a configuração, PostgreSQL: é o banco de produção, que não precisa de variável nova.
    // Valor desconhecido derruba a partida, em vez de cair no banco errado em silêncio.
    public static DatabaseProvider GetDatabaseProvider(this IConfiguration configuration)
    {
        var value = configuration[ProviderKey];

        if (string.IsNullOrWhiteSpace(value))
            return DatabaseProvider.Postgres;

        // Comparação pelo nome: Enum.TryParse também aceitaria números, como "7"
        foreach (var provider in Enum.GetValues<DatabaseProvider>())
        {
            if (string.Equals(provider.ToString(), value.Trim(), StringComparison.OrdinalIgnoreCase))
                return provider;
        }

        throw new InvalidOperationException(
            $"{ProviderKey} inválido: '{value}'. Use {string.Join(" ou ", Enum.GetNames<DatabaseProvider>())}.");
    }

    public static IServiceCollection AddNotesDatabase(this IServiceCollection services, IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString("DefaultConnection");

        if (configuration.GetDatabaseProvider() == DatabaseProvider.SqlServer)
        {
            // Quem pede AppDbContext recebe o SqlServerAppDbContext: os repositórios não sabem qual é o banco
            services.AddDbContext<AppDbContext, SqlServerAppDbContext>(options => options.UseSqlServer(connectionString));
            services.AddScoped<IReportRepository, SqlServerReportRepository>();
        }
        else
        {
            services.AddDbContext<AppDbContext>(options => options.UseNpgsql(connectionString));
            services.AddScoped<IReportRepository, ReportRepository>();
        }

        return services;
    }
}
