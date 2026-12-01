using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using MiseEnPlace.Domain.Common;
using MiseEnPlace.Domain.Plating;
using MiseEnPlace.Domain.Recipes;

namespace MiseEnPlace.Infrastructure.Persistence.Configurations;

internal sealed class PlatingElementConfiguration : IEntityTypeConfiguration<PlatingElement>
{
    public void Configure(EntityTypeBuilder<PlatingElement> builder)
    {
        builder.ToTable("plating_elements");

        builder.HasKey(e => e.Id).HasName("pk_plating_elements");
        builder.Property(e => e.Id).HasColumnName("id").ValueGeneratedNever();
        builder.Property(e => e.BlueprintId).HasColumnName("blueprint_id");
        builder.Property(e => e.SourceStepId).HasColumnName("source_step_id");
        builder.Property(e => e.Label).HasColumnName("label").HasMaxLength(DomainLimits.ElementLabelMaxLength);
        builder.ComplexProperty(e => e.Position, position =>
        {
            position.Property(p => p.XMm).HasColumnName("x_mm").HasPrecision(6, 1);
            position.Property(p => p.YMm).HasColumnName("y_mm").HasPrecision(6, 1);
        });
        builder.Property(e => e.Layer).HasColumnName("layer");
        builder.Property(e => e.WeightGrams).HasColumnName("weight_grams").HasPrecision(7, 1);
        builder.Property(e => e.FootprintMm).HasColumnName("footprint_mm").HasPrecision(5, 1);
        builder.Property(e => e.Shape).HasColumnName("shape").HasConversion<string>().HasMaxLength(16);
        builder.Property(e => e.RotationDegrees).HasColumnName("rotation_degrees");
        builder.Property(e => e.Tool).HasColumnName("tool").HasConversion<string>().HasMaxLength(24);
        builder.Property(e => e.SortOrder).HasColumnName("sort_order");

        builder.HasIndex(e => new { e.BlueprintId, e.Layer, e.SortOrder })
            .HasDatabaseName("ix_plating_elements_blueprint_id_layer");
        builder.HasIndex(e => e.SourceStepId).HasDatabaseName("ix_plating_elements_source_step_id");

        // RESTRICT: un paso que alimenta el emplatado no se puede borrar (el dominio ya lo impide).
        builder.HasOne<CookingStep>()
            .WithMany()
            .HasForeignKey(e => e.SourceStepId)
            .HasConstraintName("fk_plating_elements_cooking_steps_source_step_id")
            .OnDelete(DeleteBehavior.Restrict);
    }
}
