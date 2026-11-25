using Microsoft.EntityFrameworkCore;
using Testcontainers.PostgreSql;
using WpcErp.Infrastructure.Persistencia;

namespace WpcErp.IntegrationTests;

/// <summary>PostgreSQL real em contêiner descartável, com todas as migrations aplicadas.</summary>
public sealed class BancoFixture : IAsyncLifetime
{
    private readonly PostgreSqlContainer _container = new PostgreSqlBuilder()
        .WithImage("postgres:17-alpine")
        .Build();

    public string ConnectionString => _container.GetConnectionString();

    public AppDbContext CriarContexto() =>
        new(new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(ConnectionString).Options, TimeProvider.System);

    public async Task InitializeAsync()
    {
        await _container.StartAsync();
        await using var db = CriarContexto();
        await db.Database.MigrateAsync();
    }

    public Task DisposeAsync() => _container.DisposeAsync().AsTask();
}

[CollectionDefinition(Nome)]
public sealed class BancoCollection : ICollectionFixture<BancoFixture>
{
    public const string Nome = "Banco";
}
