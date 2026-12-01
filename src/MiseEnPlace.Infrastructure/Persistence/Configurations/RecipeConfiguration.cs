using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using MiseEnPlace.Domain.Common;
using MiseEnPlace.Domain.Plating;
using MiseEnPlace.Domain.Recipes;

namespace MiseEnPlace.Infrastructure.Persistence.Configurations;

internal sealed class RecipeConfiguration : IEntityTypeConfiguration<Recipe>
{
    public void Configure(EntityTypeBuilder<Recipe> builder)
    {
        builder.ToTable("recipes", t => t.HasCheckConstraint("ck_recipes_servings",
            $"servings BETWEEN {DomainLimits.ServingsMin} AND {DomainLimits.ServingsMax}"));

        builder.HasKey(r => r.Id).HasName("pk_recipes");
        // El Id lo genera el dominio: sin esto EF trataría como existentes las entidades nuevas con Id cargado.
        builder.Property(r => r.Id).HasColumnName("id").ValueGeneratedNever();
        builder.Property(r => r.OwnerId).HasColumnName("owner_id");
        builder.Property(r => r.Name).HasColumnName("name").HasMaxLength(DomainLimits.RecipeNameMaxLength);
        builder.Property(r => r.Description).HasColumnName("description")
            .HasMaxLength(DomainLimits.RecipeDescriptionMaxLength);
        builder.Property(r => r.Servings).HasColumnName("servings");
        builder.Property(r => r.CreatedAtUtc).HasColumnName("created_at_utc").HasColumnType("timestamptz");
        builder.Property(r => r.UpdatedAtUtc).HasColumnName("updated_at_utc").HasColumnType("timestamptz");
        builder.HasXminConcurrencyToken();

        builder.HasIndex(r => new { r.OwnerId, r.CreatedAtUtc })
            .HasDatabaseName("ix_recipes_owner_id_created_at_utc")
            .IsDescending(false, true);

        builder.HasMany(r => r.Steps)
            .WithOne()
            .HasForeignKey(s => s.RecipeId)
            .HasConstraintName("fk_cooking_steps_recipes_recipe_id")
            .OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(r => r.Steps).UsePropertyAccessMode(PropertyAccessMode.Field);

        builder.HasMany(r => r.Dependencies)
            .WithOne()
            .HasForeignKey(d => d.RecipeId)
            .HasConstraintName("fk_step_dependencies_recipes_recipe_id")
            .OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(r => r.Dependencies).UsePropertyAccessMode(PropertyAccessMode.Field);

        builder.HasOne(r => r.Blueprint)
            .WithOne()
            .HasForeignKey<PlatingBlueprint>(b => b.RecipeId)
            .HasConstraintName("fk_plating_blueprints_recipes_recipe_id")
            .OnDelete(DeleteBehavior.Cascade);
    }
}
