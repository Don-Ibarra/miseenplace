using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace MiseEnPlace.Infrastructure.Persistence.Configurations;

internal static class ConcurrencyTokenExtensions
{
    /// <summary>
    /// Concurrencia optimista con la columna de sistema <c>xmin</c> de PostgreSQL: cambia en cada UPDATE de la
    /// fila, así que no hace falta una columna de versión propia.
    /// </summary>
    public static void HasXminConcurrencyToken<TEntity>(this EntityTypeBuilder<TEntity> builder)
        where TEntity : class =>
        builder.Property<uint>("xmin")
            .HasColumnName("xmin")
            .HasColumnType("xid")
            .ValueGeneratedOnAddOrUpdate()
            .IsConcurrencyToken();
}
