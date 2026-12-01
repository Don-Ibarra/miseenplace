using Npgsql;
using Testcontainers.PostgreSql;
using Xunit;

namespace MiseEnPlace.IntegrationTests.Infrastructure;

/// <summary>Un único contenedor PostgreSQL para toda la suite; cada factory usa su propia base.</summary>
public sealed class PostgresFixture : IAsyncLifetime
{
    private readonly PostgreSqlContainer _container = new PostgreSqlBuilder("postgres:17-alpine").Build();

    /// <summary>Cadena hacia una base nueva: las migraciones de EF Core la crean al arrancar la API.</summary>
    public string CreateDatabaseConnectionString()
    {
        var builder = new NpgsqlConnectionStringBuilder(_container.GetConnectionString())
        {
            Database = $"miseenplace_{Guid.NewGuid():N}",
        };
        return builder.ConnectionString;
    }

    public Task InitializeAsync() => _container.StartAsync();

    public Task DisposeAsync() => _container.DisposeAsync().AsTask();
}

/// <summary>Las clases de la colección corren en serie y comparten el contenedor.</summary>
[CollectionDefinition(Name)]
public sealed class PostgresTestGroup : ICollectionFixture<PostgresFixture>
{
    public const string Name = "postgres";
}
