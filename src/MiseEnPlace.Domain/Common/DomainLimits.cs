namespace MiseEnPlace.Domain.Common;

/// <summary>Límites compartidos por los validadores de Application y las invariantes del dominio.</summary>
public static class DomainLimits
{
    public const int RecipeNameMinLength = 3;
    public const int RecipeNameMaxLength = 120;
    public const int RecipeDescriptionMaxLength = 1000;
    public const int ServingsMin = 1;
    public const int ServingsMax = 50;
    public const int MaxStepsPerRecipe = 200;
    public const int MaxDependenciesPerRecipe = 500;
    public const string StepCodePattern = "^[A-Z0-9][A-Z0-9_-]{0,15}$";
    public const int StepNameMaxLength = 120;
    public const int StepInstructionsMaxLength = 2000;
    public const int StepDurationMinSeconds = 1;
    public const int StepDurationMaxSeconds = 86_400;
    public const int HoldingWindowMinSeconds = 0;
    public const int HoldingWindowMaxSeconds = 7_200;
    public const decimal TemperatureMinCelsius = -40.0m;
    public const decimal TemperatureMaxCelsius = 400.0m;
    public const int PlateDiameterMinMm = 150;
    public const int PlateDiameterMaxMm = 400;
    public const int BlueprintNotesMaxLength = 500;
    public const int MaxPlatingElements = 100;
    public const int ElementLabelMaxLength = 60;
    public const decimal CoordinateMinMm = -200.0m;
    public const decimal CoordinateMaxMm = 200.0m;
    public const int LayerMin = 0;
    public const int LayerMax = 20;
    public const decimal WeightGramsMin = 0.1m;
    public const decimal WeightGramsMax = 2000.0m;
    public const decimal FootprintMinMm = 2.0m;
    public const decimal FootprintMaxMm = 200.0m;
    public const int RotationMinDegrees = 0;
    public const int RotationMaxDegrees = 359;
    public const int MaxServeHorizonDays = 7;
}
