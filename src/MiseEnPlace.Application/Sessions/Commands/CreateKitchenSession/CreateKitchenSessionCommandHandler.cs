using MediatR;
using MiseEnPlace.Application.Abstractions;
using MiseEnPlace.Application.Common.Exceptions;
using MiseEnPlace.Application.Sessions.Dtos;
using MiseEnPlace.Domain.Recipes;
using MiseEnPlace.Domain.Sessions;

namespace MiseEnPlace.Application.Sessions.Commands.CreateKitchenSession;

public sealed class CreateKitchenSessionCommandHandler(
    IRecipeRepository recipes,
    IKitchenSessionRepository sessions,
    IUnitOfWork unitOfWork,
    ICurrentUser currentUser,
    TimeProvider timeProvider)
    : IRequestHandler<CreateKitchenSessionCommand, KitchenSessionDto>
{
    public async Task<KitchenSessionDto> Handle(CreateKitchenSessionCommand request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        var recipe = await recipes.GetForOwnerAsync(request.RecipeId, currentUser.ChefId, asTracking: false,
                cancellationToken)
            ?? throw new NotFoundException(nameof(Recipe));
        var session = KitchenSession.Create(recipe, request.TargetServeTimeUtc.ToUniversalTime(),
            timeProvider.GetUtcNow());
        sessions.Add(session);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return session.ToDto();
    }
}
