using MiseEnPlace.Domain.Sessions;

namespace MiseEnPlace.Application.Common.Options;

/// <summary>Sección <c>KitchenPass</c> de la configuración.</summary>
public sealed class KitchenPassOptions
{
    public const string SectionName = "KitchenPass";

    /// <summary>Cada cuánto el ticker despacha alertas.</summary>
    public int TickIntervalSeconds { get; set; } = 5;

    /// <summary>Anticipación del aviso "se viene" antes del inicio planificado.</summary>
    public int UpcomingLeadSeconds { get; set; } = 120;

    /// <summary>Retraso tolerado en un paso crítico antes de avisar que se atrasa el servicio.</summary>
    public int DelayToleranceSeconds { get; set; } = 60;

    public KitchenAlertSettings ToAlertSettings() => new(UpcomingLeadSeconds, DelayToleranceSeconds);
}
