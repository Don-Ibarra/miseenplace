using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using MiseEnPlace.Domain.Common;
using MiseEnPlace.Domain.Recipes;

namespace MiseEnPlace.Infrastructure.Persistence.Configurations;

internal sealed class CookingStepConfiguration : IEntityTypeConfiguration<CookingStep>
{
    public void Configure(EntityTypeBuilder<CookingStep> builder)
    {
        builder.ToTable("cooking_steps", t =>
        {
            t.HasCheckConstraint("ck_cooking_steps_duration_seconds",
                $"duration_seconds BETWEEN {DomainLimits.StepDurationMinSeconds} AND {DomainLimits.StepDurationMaxSeconds}");
            t.HasCheckConstraint("ck_cooking_steps_holding_window_seconds",
                $"holding_window_seconds BETWEEN {DomainLimits.HoldingWindowMinSeconds} AND {DomainLimits.HoldingWindowMaxSeconds}");
        });

        builder.HasKey(s => s.Id).HasName("pk_cooking_steps");
        builder.Property(s => s.Id).HasColumnName("id").ValueGeneratedNever();
        builder.Property(s => s.RecipeId).HasColumnName("recipe_id");
        builder.Property(s => s.Code).HasColumnName("code").HasMaxLength(16);
        builder.Property(s => s.Name).HasColumnName("name").HasMaxLength(DomainLimits.StepNameMaxLength);
        builder.Property(s => s.Station).HasColumnName("station").HasConversion<string>().HasMaxLength(16);
        builder.Property(s => s.DurationSeconds).HasColumnName("duration_seconds");
        builder.Property(s => s.HoldingWindowSeconds).HasColumnName("holding_window_seconds");
        builder.Property(s => s.TargetTemperatureCelsius).HasColumnName("target_temperature_celsius")
            .HasPrecision(5, 1);
        builder.Property(s => s.Instructions).HasColumnName("instructions")
            .HasMaxLength(DomainLimits.StepInstructionsMaxLength);

        builder.HasIndex(s => new { s.RecipeId, s.Code })
            .HasDatabaseName("ux_cooking_steps_recipe_id_code")
            .IsUnique();
    }
}
