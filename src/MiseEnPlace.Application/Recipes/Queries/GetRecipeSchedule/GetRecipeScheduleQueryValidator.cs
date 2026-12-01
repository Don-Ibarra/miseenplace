using FluentValidation;

namespace MiseEnPlace.Application.Recipes.Queries.GetRecipeSchedule;

public sealed class GetRecipeScheduleQueryValidator : AbstractValidator<GetRecipeScheduleQuery>
{
    public GetRecipeScheduleQueryValidator()
    {
        RuleFor(x => x.TargetServeTimeUtc).NotEmpty()
            .WithMessage("Indicá la hora de servicio en ISO 8601 con offset.");
    }
}
