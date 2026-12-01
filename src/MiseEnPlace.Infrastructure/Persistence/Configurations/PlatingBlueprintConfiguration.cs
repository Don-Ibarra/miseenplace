using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using MiseEnPlace.Domain.Common;
using MiseEnPlace.Domain.Plating;

namespace MiseEnPlace.Infrastructure.Persistence.Configurations;

internal sealed class PlatingBlueprintConfiguration : IEntityTypeConfiguration<PlatingBlueprint>
{
    public void Configure(EntityTypeBuilder<PlatingBlueprint> builder)
    {
        builder.ToTable("plating_blueprints", t => t.HasCheckConstraint("ck_plating_blueprints_plate_diameter_mm",
            $"plate_diameter_mm BETWEEN {DomainLimits.PlateDiameterMinMm} AND {DomainLimits.PlateDiameterMaxMm}"));

        builder.HasKey(b => b.Id).HasName("pk_plating_blueprints");
        builder.Property(b => b.Id).HasColumnName("id").ValueGeneratedNever();
        builder.Property(b => b.RecipeId).HasColumnName("recipe_id");
        builder.Property(b => b.PlateShape).HasColumnName("plate_shape").HasConversion<string>().HasMaxLength(16);
        builder.Property(b => b.PlateDiameterMm).HasColumnName("plate_diameter_mm");
        builder.Property(b => b.Notes).HasColumnName("notes").HasMaxLength(DomainLimits.BlueprintNotesMaxLength);
        builder.Property(b => b.UpdatedAtUtc).HasColumnName("updated_at_utc").HasColumnType("timestamptz");

        builder.HasIndex(b => b.RecipeId).HasDatabaseName("ux_plating_blueprints_recipe_id").IsUnique();

        builder.HasMany(b => b.Elements)
            .WithOne()
            .HasForeignKey(e => e.BlueprintId)
            .HasConstraintName("fk_plating_elements_plating_blueprints_blueprint_id")
            .OnDelete(DeleteBehavior.Cascade);
        // La propiedad devuelve una copia ordenada: EF tiene que leer y escribir la lista privada.
        builder.Navigation(b => b.Elements).HasField("_elements").UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}
