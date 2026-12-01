using MiseEnPlace.Domain.Common;
using MiseEnPlace.Domain.Recipes;

namespace MiseEnPlace.UnitTests.Builders;

public sealed class RecipeBuilder
{
    public static readonly Guid OwnerId = Guid.Parse("0193a1b2-0000-7000-8000-000000000001");
    public static readonly DateTimeOffset CreatedAtUtc = new(2026, 12, 1, 12, 0, 0, TimeSpan.Zero);
    public static readonly DateTimeOffset GoldenTargetUtc = new(2026, 12, 10, 21, 0, 0, TimeSpan.Zero);

    private readonly List<(CookingStepDefinition Definition, string[] Predecessors)> _steps = [];
    private string _name = "Receta de prueba";

    public RecipeBuilder Named(string name)
    {
        _name = name;
        return this;
    }

    public RecipeBuilder WithStep(string code, string name, KitchenStation station, int durationSeconds,
        int holdingWindowSeconds, params string[] predecessors)
    {
        _steps.Add((new CookingStepDefinition(code, name, station, durationSeconds, holdingWindowSeconds, null, null),
            predecessors));
        return this;
    }

    public RecipeBuilder WithStep(string code, int durationSeconds, int holdingWindowSeconds = 600,
        params string[] predecessors) =>
        WithStep(code, $"Paso {code}", KitchenStation.Hot, durationSeconds, holdingWindowSeconds, predecessors);

    public Recipe Build()
    {
        var recipe = Recipe.Create(OwnerId, _name, null, 2, CreatedAtUtc);
        foreach (var (definition, _) in _steps)
        {
            recipe.AddStep(definition, CreatedAtUtc);
        }

        foreach (var (definition, predecessors) in _steps)
        {
            foreach (var predecessor in predecessors)
            {
                recipe.AddDependency(StepIdOf(recipe, predecessor), StepIdOf(recipe, definition.Code), CreatedAtUtc);
            }
        }

        return recipe;
    }

    public static Guid StepIdOf(Recipe recipe, string code) =>
        recipe.Steps.Single(s => s.Code == code).Id;

    /// <summary>Caso A de la SPEC §3.6: "Lomo, puré y demi-glace".</summary>
    public static Recipe GoldenCaseA() =>
        new RecipeBuilder()
            .Named("Lomo, puré y demi-glace")
            .WithStep("S1", "Reducir demi-glace", KitchenStation.Sauce, 1800, 900)
            .WithStep("S2", "Hervir papas", KitchenStation.Hot, 1200, 600)
            .WithStep("S3", "Montar puré con manteca", KitchenStation.Hot, 300, 300, "S2")
            .WithStep("S4", "Sellar lomo", KitchenStation.Hot, 240, 120)
            .WithStep("S5", "Terminar lomo en horno", KitchenStation.Hot, 480, 60, "S4")
            .WithStep("S6", "Reposar lomo", KitchenStation.Pass, 300, 120, "S5")
            .WithStep("S7", "Emplatar", KitchenStation.Pass, 120, 60, "S1", "S3", "S6")
            .Build();

    /// <summary>Caso B de la SPEC §3.6 (con 30 s) y su variante B' (con 60 s).</summary>
    public static Recipe GoldenCaseB(int holdingWindowSeconds) =>
        new RecipeBuilder()
            .Named("Bifurcación con salsa")
            .WithStep("P", "Base de salsa", KitchenStation.Sauce, 600, holdingWindowSeconds)
            .WithStep("Q", "Glasear", KitchenStation.Hot, 60, 60, "P")
            .WithStep("R", "Emplatar", KitchenStation.Pass, 120, 60, "P", "Q")
            .Build();
}
