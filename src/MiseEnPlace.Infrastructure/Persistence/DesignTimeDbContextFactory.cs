using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace MiseEnPlace.Infrastructure.Persistence;

/// <summary>
/// Solo para <c>dotnet ef</c>: generar una migración no abre conexión, así que no hace falta cadena de conexión
/// ni levantar el host de Presentation. Para <c>database update</c> se pasa <c>--connection</c>.
/// </summary>
internal sealed class DesignTimeDbContextFactory : IDesignTimeDbContextFactory<MiseEnPlaceDbContext>
{
    public MiseEnPlaceDbContext CreateDbContext(string[] args)
    {
        var options = new DbContextOptionsBuilder<MiseEnPlaceDbContext>()
            .UseNpgsql(npgsql => npgsql.MigrationsHistoryTable(MiseEnPlaceDbContext.MigrationsHistoryTable))
            .Options;
        return new MiseEnPlaceDbContext(options);
    }
}
