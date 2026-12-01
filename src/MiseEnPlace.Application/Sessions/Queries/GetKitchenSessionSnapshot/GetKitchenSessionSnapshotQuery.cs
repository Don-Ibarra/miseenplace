using MediatR;
using MiseEnPlace.Application.Sessions.Dtos;

namespace MiseEnPlace.Application.Sessions.Queries.GetKitchenSessionSnapshot;

/// <summary>
/// Snapshot para <c>KitchenPassHub.JoinSession</c>. El chef viaja explícito porque en una invocación del hub no hay
/// request HTTP en curso (con long polling o SSE) y <c>ICurrentUser</c> no tiene de dónde leerlo.
/// </summary>
/// <returns><c>null</c> si la sesión no existe o es de otro chef: el hub responde igual en ambos casos.</returns>
public sealed record GetKitchenSessionSnapshotQuery(Guid SessionId, Guid ChefId) : IRequest<KitchenSessionDto?>;
