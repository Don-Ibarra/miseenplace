using Microsoft.EntityFrameworkCore;
using MiseEnPlace.Domain.Recipes;
using MiseEnPlace.Domain.Sessions;

namespace MiseEnPlace.Infrastructure.Persistence;

public sealed class MiseEnPlaceDbContext(DbContextOptions<MiseEnPlaceDbContext> options) : DbContext(options)
{
    public const string MigrationsHistoryTable = "__ef_migrations_history";

    public DbSet<Recipe> Recipes => Set<Recipe>();

    public DbSet<KitchenSession> KitchenSessions => Set<KitchenSession>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        ArgumentNullException.ThrowIfNull(modelBuilder);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(MiseEnPlaceDbContext).Assembly);
    }
}
