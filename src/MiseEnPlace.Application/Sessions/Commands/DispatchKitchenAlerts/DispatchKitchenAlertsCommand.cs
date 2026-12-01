using MediatR;

namespace MiseEnPlace.Application.Sessions.Commands.DispatchKitchenAlerts;

/// <summary>Lo despacha el ticker, no un usuario: devuelve la cantidad de alertas emitidas.</summary>
public sealed record DispatchKitchenAlertsCommand : IRequest<int>;
