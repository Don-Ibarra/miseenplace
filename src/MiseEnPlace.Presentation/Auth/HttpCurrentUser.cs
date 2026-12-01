using MiseEnPlace.Application.Abstractions;

namespace MiseEnPlace.Presentation.Auth;

public sealed class HttpCurrentUser(IHttpContextAccessor httpContextAccessor) : ICurrentUser
{
    public Guid ChefId => httpContextAccessor.HttpContext is { } httpContext
        ? httpContext.User.GetChefId()
        : throw new UnauthorizedAccessException("No hay un request HTTP en curso.");
}
