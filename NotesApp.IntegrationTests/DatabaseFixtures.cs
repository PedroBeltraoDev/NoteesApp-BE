using System.Collections.Concurrent;
using System.Text.RegularExpressions;
using DotNet.Testcontainers.Containers;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using NotesApp.Api.Data;
using NotesApp.Api.Services;
using Testcontainers.MsSql;
using Testcontainers.PostgreSql;
using Xunit;

namespace NotesApp.IntegrationTests;

/// <summary>
/// A API de verdade sobre um banco de verdade: um contêiner descartável, criado para a classe de testes,
/// com o esquema montado pelas migrations (as mesmas que vão para o banco real).
/// Os dados ficam em memória (tmpfs): são jogados fora no fim, e o SQL Server inicia em segundos em vez de minutos.
/// </summary>
public abstract class DatabaseFixture : WebApplicationFactory<Program>, IAsyncLifetime
{
    public CapturedEmails Emails { get; } = new();

    protected abstract DatabaseProvider Provider { get; }
    protected abstract IContainer Container { get; }
    protected abstract string ConnectionString { get; }

    public async Task InitializeAsync()
    {
        await Container.StartAsync();

        using var scope = Services.CreateScope();
        await scope.ServiceProvider.GetRequiredService<AppDbContext>().Database.MigrateAsync();
    }

    async Task IAsyncLifetime.DisposeAsync()
    {
        await base.DisposeAsync();
        await Container.DisposeAsync();
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.UseSetting(DatabaseSetup.ProviderKey, Provider.ToString());
        builder.UseSetting("ConnectionStrings:DefaultConnection", ConnectionString);
        builder.UseSetting("Jwt:Key", "chave-de-teste-com-mais-de-32-caracteres-0123456789");
        builder.UseSetting("Logging:LogLevel:Default", "Warning");
        builder.UseSetting("RateLimiting:AuthPermitLimit", "1000");
        builder.UseSetting("PasswordReset:Url", "https://front.teste/reset-password");
        builder.ConfigureServices(services => services.AddSingleton<IEmailSender>(Emails));
    }

    /// <summary>Acesso direto ao banco, para preparar ou conferir o que a API não expõe.</summary>
    public async Task<T> WithDatabaseAsync<T>(Func<AppDbContext, Task<T>> action)
    {
        using var scope = Services.CreateScope();
        return await action(scope.ServiceProvider.GetRequiredService<AppDbContext>());
    }
}

public sealed class SqlServerFixture : DatabaseFixture
{
    private readonly MsSqlContainer _container = new MsSqlBuilder("mcr.microsoft.com/mssql/server:2022-latest")
        // WithTmpfsMount criaria a pasta como root, e o SQL Server roda como o usuário mssql (10001)
        .WithCreateParameterModifier(parameters => parameters.HostConfig.Tmpfs =
            new Dictionary<string, string> { ["/var/opt/mssql"] = "uid=10001,gid=0,mode=0770" })
        .Build();

    protected override DatabaseProvider Provider => DatabaseProvider.SqlServer;
    protected override IContainer Container => _container;

    // Banco próprio, criado pelo MigrateAsync: o padrão do contêiner é o master
    protected override string ConnectionString
        => new SqlConnectionStringBuilder(_container.GetConnectionString()) { InitialCatalog = "noteesapp_test" }.ConnectionString;
}

public sealed class PostgresFixture : DatabaseFixture
{
    private readonly PostgreSqlContainer _container = new PostgreSqlBuilder("postgres:17-alpine")
        .WithTmpfsMount("/var/lib/postgresql/data")
        .Build();

    protected override DatabaseProvider Provider => DatabaseProvider.Postgres;
    protected override IContainer Container => _container;
    protected override string ConnectionString => _container.GetConnectionString();
}

public sealed class CapturedEmails : IEmailSender
{
    private readonly ConcurrentDictionary<string, string> _lastTokenByEmail = new();

    public bool IsAvailable => true;

    public Task SendAsync(string to, string subject, string text)
    {
        _lastTokenByEmail[to] = Regex.Match(text, "#token=([A-Za-z0-9_-]+)").Groups[1].Value;
        return Task.CompletedTask;
    }

    public string LastTokenFor(string email) => _lastTokenByEmail[email];
}
