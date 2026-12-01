using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;
using MiseEnPlace.Application.Common.Exceptions;
using MiseEnPlace.Application.Sessions.Dtos;
using MiseEnPlace.Application.Sessions.Events;
using MiseEnPlace.Application.Sessions.Queries.CanAccessKitchenSession;
using MiseEnPlace.Application.Sessions.Queries.GetKitchenSession;
using MiseEnPlace.Domain.Common;
using MiseEnPlace.Infrastructure.RealTime;
using MiseEnPlace.Presentation.Auth;

namespace MiseEnPlace.Presentation.Hubs;

/// <summary>
/// Canal de fan-out del Modo Pase (ADR-004): no muta estado, solo suscribe la conexión a los grupos de la sesión.
/// </summary>
[Authorize]
public sealed class KitchenPassHub(ISender sender) : Hub<IKitchenPassClient>
{
    /// <summary>Suscribe la conexión a la sesión y a una estación; devuelve el snapshot para resincronizar.</summary>
    public async Task<KitchenSessionDto> JoinSession(Guid sessionId, KitchenStation station)
    {
        if (!Enum.IsDefined(station))
        {
            throw new HubException("validation-failed");
        }

        // Misma respuesta para "no existe" y "es de otro chef" (anti-BOLA).
        var chefId = Context.User.GetChefId();
        var canAccess = await sender.Send(new CanAccessKitchenSessionQuery(sessionId, chefId),
            Context.ConnectionAborted);
        if (!canAccess)
        {
            throw new HubException(NotFoundException.Code);
        }

        await Groups.AddToGroupAsync(Context.ConnectionId, KitchenPassGroups.Session(sessionId),
            Context.ConnectionAborted);
        await Groups.AddToGroupAsync(Context.ConnectionId, KitchenPassGroups.Station(sessionId, station),
            Context.ConnectionAborted);

        return await sender.Send(new GetKitchenSessionQuery(sessionId), Context.ConnectionAborted);
    }

    /// <summary>Quita la conexión de la sesión y de todas sus estaciones. Idempotente.</summary>
    public async Task LeaveSession(Guid sessionId)
    {
        await Groups.RemoveFromGroupAsync(Context.ConnectionId, KitchenPassGroups.Session(sessionId),
            Context.ConnectionAborted);
        foreach (var station in Enum.GetValues<KitchenStation>())
        {
            await Groups.RemoveFromGroupAsync(Context.ConnectionId, KitchenPassGroups.Station(sessionId, station),
                Context.ConnectionAborted);
        }
    }
}
