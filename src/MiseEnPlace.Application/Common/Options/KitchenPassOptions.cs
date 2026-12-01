using MiseEnPlace.Domain.Sessions;

namespace MiseEnPlace.Application.Common.Options;

/// <summary>Sección <c>KitchenPass</c> de la configuración.</summary>
public sealed class KitchenPassOptions
{
    public const string SectionName = "KitchenPass";

    /// <summary>Cada cuánto el ticker despacha alertas.</summary>
    public int TickIntervalMilliseconds { get; set; } = 1000;

    /// <summary>En <c>false</c> el ticker no se registra (tests de integración que controlan el tiempo).</summary>
    public bool TickerEnabled { get; set; } = true;

    /// <summary>Anticipación del aviso "se viene" antes del inicio planificado.</summary>
    public int UpcomingLeadSeconds { get; set; } = 60;

    /// <summary>Retraso tolerado en un paso crítico antes de avisar que se atrasa el servicio.</summary>
    public int DelayToleranceSeconds { get; set; } = 30;

    public KitchenAlertSettings ToAlertSettings() => new(UpcomingLeadSeconds, DelayToleranceSeconds);
}
