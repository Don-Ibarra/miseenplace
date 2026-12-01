using FluentValidation;
using MiseEnPlace.Domain.Common;

namespace MiseEnPlace.Application.Sessions.Commands.CreateKitchenSession;

public sealed class CreateKitchenSessionCommandValidator : AbstractValidator<CreateKitchenSessionCommand>
{
    public CreateKitchenSessionCommandValidator(TimeProvider timeProvider)
    {
        ArgumentNullException.ThrowIfNull(timeProvider);

        RuleFor(x => x.RecipeId).NotEmpty();
        RuleFor(x => x.TargetServeTimeUtc).NotEmpty()
            .WithMessage("Indicá la hora de servicio en ISO 8601 con offset.")
            .Must(target => target <= timeProvider.GetUtcNow().AddDays(DomainLimits.MaxServeHorizonDays))
            .WithMessage($"La hora de servicio no puede estar a más de {DomainLimits.MaxServeHorizonDays} días.");
    }
}
