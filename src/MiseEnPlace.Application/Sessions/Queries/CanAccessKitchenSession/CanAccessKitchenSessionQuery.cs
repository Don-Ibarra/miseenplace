using MediatR;

namespace MiseEnPlace.Application.Sessions.Queries.CanAccessKitchenSession;

/// <param name="ChefId">Lo provee el hub desde <c>Context.User</c>: ahí no hay <c>ICurrentUser</c> por request HTTP.</param>
public sealed record CanAccessKitchenSessionQuery(Guid SessionId, Guid ChefId) : IRequest<bool>;
