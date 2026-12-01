using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using MiseEnPlace.Domain.Common;
using MiseEnPlace.Domain.Sessions;

namespace MiseEnPlace.Infrastructure.Persistence.Configurations;

internal sealed class ScheduledStepConfiguration : IEntityTypeConfiguration<ScheduledStep>
{
    public void Configure(EntityTypeBuilder<ScheduledStep> builder)
    {
        builder.ToTable("scheduled_steps");

        builder.HasKey(s => s.Id).HasName("pk_scheduled_steps");
        builder.Property(s => s.Id).HasColumnName("id").ValueGeneratedNever();
        builder.Property(s => s.SessionId).HasColumnName("session_id");
        builder.Property(s => s.StepId).HasColumnName("step_id");
        builder.Property(s => s.Code).HasColumnName("code").HasMaxLength(16);
        builder.Property(s => s.Name).HasColumnName("name").HasMaxLength(DomainLimits.StepNameMaxLength);
        builder.Property(s => s.Station).HasColumnName("station").HasConversion<string>().HasMaxLength(16);
        builder.Property(s => s.DurationSeconds).HasColumnName("duration_seconds");
        builder.Property(s => s.HoldingWindowSeconds).HasColumnName("holding_window_seconds");
        builder.Property(s => s.StartOffsetSeconds).HasColumnName("start_offset_seconds");
        builder.Property(s => s.PlannedStartUtc).HasColumnName("planned_start_utc").HasColumnType("timestamptz");
        builder.Property(s => s.PlannedEndUtc).HasColumnName("planned_end_utc").HasColumnType("timestamptz");
        builder.Property(s => s.IsCritical).HasColumnName("is_critical");
        builder.Property(s => s.PredecessorStepIds).HasColumnName("predecessor_step_ids").HasColumnType("uuid[]");
        builder.Property(s => s.Status).HasColumnName("status").HasConversion<string>().HasMaxLength(16);
        builder.Property(s => s.ActualStartUtc).HasColumnName("actual_start_utc").HasColumnType("timestamptz");
        builder.Property(s => s.ActualEndUtc).HasColumnName("actual_end_utc").HasColumnType("timestamptz");
        builder.Property(s => s.UpcomingNotifiedAtUtc).HasColumnName("upcoming_notified_at_utc")
            .HasColumnType("timestamptz");
        builder.Property(s => s.DueNotifiedAtUtc).HasColumnName("due_notified_at_utc").HasColumnType("timestamptz");
        builder.Property(s => s.DelayNotifiedAtUtc).HasColumnName("delay_notified_at_utc")
            .HasColumnType("timestamptz");
        builder.Property(s => s.HoldingExceededNotifiedAtUtc).HasColumnName("holding_exceeded_notified_at_utc")
            .HasColumnType("timestamptz");

        builder.HasIndex(s => new { s.SessionId, s.StepId })
            .HasDatabaseName("ux_scheduled_steps_session_id_step_id")
            .IsUnique();
    }
}
