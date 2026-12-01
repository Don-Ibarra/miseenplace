using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using MiseEnPlace.Domain.Common;
using MiseEnPlace.Domain.Plating;
using MiseEnPlace.Domain.Recipes;
using MiseEnPlace.Infrastructure.Identity;

namespace MiseEnPlace.Infrastructure.Persistence;

/// <summary>Siembra el Caso Dorado A (SPEC §3.6) con su plano de emplatado (SPEC §6.3) para el chef <c>demo</c>.</summary>
public sealed partial class DemoDataSeeder(
    MiseEnPlaceDbContext dbContext,
    TimeProvider timeProvider,
    ILogger<DemoDataSeeder> logger)
{
    public const string DemoChefHandle = "demo";

    public async Task SeedAsync(CancellationToken ct)
    {
        var chefId = DeterministicGuid.ForChefHandle(DemoChefHandle);
        if (await dbContext.Recipes.AnyAsync(r => r.OwnerId == chefId, ct))
        {
            return;
        }

        var recipe = BuildGoldenCaseA(chefId, timeProvider.GetUtcNow());
        dbContext.Recipes.Add(recipe);
        await dbContext.SaveChangesAsync(ct);
        LogSeeded(logger, recipe.Id, chefId);
    }

    internal static Recipe BuildGoldenCaseA(Guid chefId, DateTimeOffset nowUtc)
    {
        var recipe = Recipe.Create(chefId, "Lomo, puré y demi-glace",
            "Caso dorado A: lomo en medallones con puré de papa y demi-glace.", 2, nowUtc);

        CookingStep Step(string code, string name, KitchenStation station, int duration, int holding) =>
            recipe.AddStep(new CookingStepDefinition(code, name, station, duration, holding, null, null), nowUtc);

        var s1 = Step("S1", "Reducir demi-glace", KitchenStation.Sauce, 1800, 900);
        var s2 = Step("S2", "Hervir papas", KitchenStation.Hot, 1200, 600);
        var s3 = Step("S3", "Montar puré con manteca", KitchenStation.Hot, 300, 300);
        var s4 = Step("S4", "Sellar lomo", KitchenStation.Hot, 240, 120);
        var s5 = Step("S5", "Terminar lomo en horno", KitchenStation.Hot, 480, 60);
        var s6 = Step("S6", "Reposar lomo", KitchenStation.Pass, 300, 120);
        var s7 = Step("S7", "Emplatar", KitchenStation.Pass, 120, 60);

        recipe.AddDependency(s2.Id, s3.Id, nowUtc);
        recipe.AddDependency(s4.Id, s5.Id, nowUtc);
        recipe.AddDependency(s5.Id, s6.Id, nowUtc);
        recipe.AddDependency(s1.Id, s7.Id, nowUtc);
        recipe.AddDependency(s3.Id, s7.Id, nowUtc);
        recipe.AddDependency(s6.Id, s7.Id, nowUtc);

        recipe.UpsertBlueprint(PlateShape.Round, 280, null,
        [
            new PlatingElementDefinition(s1.Id, "Demi-glace", 0.0m, -40.0m, 0, 30.0m, 90.0m,
                ElementShape.Swoosh, 20, PlatingTool.Spoon),
            new PlatingElementDefinition(s3.Id, "Puré de papa", -35.0m, 10.0m, 1, 120.0m, 60.0m,
                ElementShape.Quenelle, 45, PlatingTool.Spoon),
            new PlatingElementDefinition(s6.Id, "Lomo en medallones", 25.0m, 5.0m, 2, 180.0m, 70.0m,
                ElementShape.Circle, 0, PlatingTool.Tweezers),
            new PlatingElementDefinition(s7.Id, "Brotes", 30.0m, 15.0m, 3, 2.0m, 15.0m,
                ElementShape.Dot, 0, PlatingTool.Tweezers),
        ], nowUtc);

        return recipe;
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Receta demo {RecipeId} sembrada para el chef {ChefId}")]
    private static partial void LogSeeded(ILogger logger, Guid recipeId, Guid chefId);
}
