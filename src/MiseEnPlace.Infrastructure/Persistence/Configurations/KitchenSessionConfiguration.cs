using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using MiseEnPlace.Domain.Common;
using MiseEnPlace.Domain.Sessions;

namespace MiseEnPlace.Infrastructure.Persistence.Configurations;

internal sealed class KitchenSessionConfiguration : IEntityTypeConfiguration<KitchenSession>
{
    public void Configure(EntityTypeBuilder<KitchenSession> builder)
    {
        builder.ToTable("kitchen_sessions");

        builder.HasKey(s => s.Id).HasName("pk_kitchen_sessions");
        builder.Property(s => s.Id).HasColumnName("id").ValueGeneratedNever();
        builder.Property(s => s.OwnerId).HasColumnName("owner_id");
        builder.Property(s => s.RecipeId).HasColumnName("recipe_id");
        builder.Property(s => s.RecipeName).HasColumnName("recipe_name")
            .HasMaxLength(DomainLimits.RecipeNameMaxLength);
        builder.Property(s => s.Status).HasColumnName("status").HasConversion<string>().HasMaxLength(16);
        builder.Property(s => s.TargetServeTimeUtc).HasColumnName("target_serve_time_utc")
            .HasColumnType("timestamptz");
        builder.Property(s => s.PlanStartUtc).HasColumnName("plan_start_utc").HasColumnType("timestamptz");
        builder.Property(s => s.MakespanSeconds).HasColumnName("makespan_seconds");
        builder.Property(s => s.CreatedAtUtc).HasColumnName("created_at_utc").HasColumnType("timestamptz");
        builder.Property(s => s.StartedAtUtc).HasColumnName("started_at_utc").HasColumnType("timestamptz");
        builder.Property(s => s.CompletedAtUtc).HasColumnName("completed_at_utc").HasColumnType("timestamptz");
        builder.Property(s => s.CancelledAtUtc).HasColumnName("cancelled_at_utc").HasColumnType("timestamptz");
        builder.HasXminConcurrencyToken();

        builder.HasIndex(s => s.OwnerId).HasDatabaseName("ix_kitchen_sessions_owner_id");
        builder.HasIndex(s => s.RecipeId).HasDatabaseName("ix_kitchen_sessions_recipe_id");
        // Índice parcial: el ticker busca sesiones Running cada segundo y son muy pocas frente al total.
        builder.HasIndex(s => s.Status)
            .HasDatabaseName("ix_kitchen_sessions_running")
            .HasFilter($"status = '{nameof(KitchenSessionStatus.Running)}'");

        builder.HasMany(s => s.Steps)
            .WithOne()
            .HasForeignKey(st => st.SessionId)
            .HasConstraintName("fk_scheduled_steps_kitchen_sessions_session_id")
            .OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(s => s.Steps).UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}
