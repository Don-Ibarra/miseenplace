using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using MiseEnPlace.Domain.Recipes;

namespace MiseEnPlace.Infrastructure.Persistence.Configurations;

internal sealed class StepDependencyConfiguration : IEntityTypeConfiguration<StepDependency>
{
    public void Configure(EntityTypeBuilder<StepDependency> builder)
    {
        builder.ToTable("step_dependencies", t => t.HasCheckConstraint("ck_step_dependencies_not_self",
            "predecessor_step_id <> successor_step_id"));

        builder.HasKey(d => d.Id).HasName("pk_step_dependencies");
        builder.Property(d => d.Id).HasColumnName("id").ValueGeneratedNever();
        builder.Property(d => d.RecipeId).HasColumnName("recipe_id");
        builder.Property(d => d.PredecessorStepId).HasColumnName("predecessor_step_id");
        builder.Property(d => d.SuccessorStepId).HasColumnName("successor_step_id");

        builder.HasIndex(d => new { d.RecipeId, d.PredecessorStepId, d.SuccessorStepId })
            .HasDatabaseName("ux_step_dependencies_edge")
            .IsUnique();
        builder.HasIndex(d => d.PredecessorStepId).HasDatabaseName("ix_step_dependencies_predecessor_step_id");
        builder.HasIndex(d => d.SuccessorStepId).HasDatabaseName("ix_step_dependencies_successor_step_id");

        builder.HasOne<CookingStep>()
            .WithMany()
            .HasForeignKey(d => d.PredecessorStepId)
            .HasConstraintName("fk_step_dependencies_cooking_steps_predecessor_step_id")
            .OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<CookingStep>()
            .WithMany()
            .HasForeignKey(d => d.SuccessorStepId)
            .HasConstraintName("fk_step_dependencies_cooking_steps_successor_step_id")
            .OnDelete(DeleteBehavior.Cascade);
    }
}
