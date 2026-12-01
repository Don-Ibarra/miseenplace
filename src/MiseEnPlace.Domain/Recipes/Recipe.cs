using MiseEnPlace.Domain.Common;
using MiseEnPlace.Domain.Plating;
using MiseEnPlace.Domain.Recipes.Exceptions;
using MiseEnPlace.Domain.Scheduling;

namespace MiseEnPlace.Domain.Recipes;

public sealed class Recipe : Entity, IAggregateRoot
{
    private readonly List<CookingStep> _steps = [];
    private readonly List<StepDependency> _dependencies = [];

    private Recipe(Guid ownerId, string name, string? description, int servings, DateTimeOffset createdAtUtc)
    {
        OwnerId = ownerId;
        Name = name;
        Description = description;
        Servings = servings;
        CreatedAtUtc = createdAtUtc;
        UpdatedAtUtc = createdAtUtc;
    }

    public Guid OwnerId { get; private set; }

    public string Name { get; private set; }

    public string? Description { get; private set; }

    public int Servings { get; private set; }

    public DateTimeOffset CreatedAtUtc { get; private set; }

    public DateTimeOffset UpdatedAtUtc { get; private set; }

    public IReadOnlyCollection<CookingStep> Steps => _steps.AsReadOnly();

    public IReadOnlyCollection<StepDependency> Dependencies => _dependencies.AsReadOnly();

    public PlatingBlueprint? Blueprint { get; private set; }

    public static Recipe Create(Guid ownerId, string name, string? description, int servings, DateTimeOffset nowUtc)
    {
        if (ownerId == Guid.Empty)
        {
            throw new DomainValidationException(nameof(OwnerId), "La receta necesita un dueño.");
        }

        var (validName, validDescription, validServings) = ValidateDetails(name, description, servings);
        Guard.AgainstNonUtc(nowUtc, nameof(nowUtc));
        return new Recipe(ownerId, validName, validDescription, validServings, nowUtc);
    }

    public void UpdateDetails(string name, string? description, int servings, DateTimeOffset nowUtc)
    {
        var (validName, validDescription, validServings) = ValidateDetails(name, description, servings);
        Guard.AgainstNonUtc(nowUtc, nameof(nowUtc));
        Name = validName;
        Description = validDescription;
        Servings = validServings;
        UpdatedAtUtc = nowUtc;
    }

    public CookingStep AddStep(CookingStepDefinition definition, DateTimeOffset nowUtc)
    {
        var step = new CookingStep(Id, definition);
        EnsureCodeIsFree(step.Code, exceptStepId: null);
        if (_steps.Count >= DomainLimits.MaxStepsPerRecipe)
        {
            throw new RecipeLimitExceededException(nameof(DomainLimits.MaxStepsPerRecipe),
                DomainLimits.MaxStepsPerRecipe);
        }

        _steps.Add(step);
        UpdatedAtUtc = nowUtc;
        return step;
    }

    public CookingStep UpdateStep(Guid stepId, CookingStepDefinition definition, DateTimeOffset nowUtc)
    {
        ArgumentNullException.ThrowIfNull(definition);
        var step = FindStep(stepId);
        EnsureCodeIsFree(CookingStep.NormalizeCode(definition.Code), exceptStepId: stepId);
        step.Apply(definition);
        UpdatedAtUtc = nowUtc;
        return step;
    }

    public void RemoveStep(Guid stepId, DateTimeOffset nowUtc)
    {
        var step = FindStep(stepId);
        var referencingLabels = Blueprint?.Elements
            .Where(e => e.SourceStepId == stepId)
            .Select(e => e.Label)
            .ToList() ?? [];
        if (referencingLabels.Count > 0)
        {
            throw new StepReferencedByPlatingElementException(stepId, referencingLabels);
        }

        _dependencies.RemoveAll(d => d.PredecessorStepId == stepId || d.SuccessorStepId == stepId);
        _steps.Remove(step);
        UpdatedAtUtc = nowUtc;
    }

    public StepDependency AddDependency(Guid predecessorStepId, Guid successorStepId, DateTimeOffset nowUtc)
    {
        var predecessor = FindStep(predecessorStepId);
        FindStep(successorStepId);
        if (predecessorStepId == successorStepId)
        {
            throw new SelfDependencyException(predecessorStepId);
        }

        if (_dependencies.Exists(d =>
                d.PredecessorStepId == predecessorStepId && d.SuccessorStepId == successorStepId))
        {
            throw new DuplicateDependencyException(predecessorStepId, successorStepId);
        }

        if (_dependencies.Count >= DomainLimits.MaxDependenciesPerRecipe)
        {
            throw new RecipeLimitExceededException(nameof(DomainLimits.MaxDependenciesPerRecipe),
                DomainLimits.MaxDependenciesPerRecipe);
        }

        // La arista u → v cierra un ciclo si ya existe un camino v → … → u.
        var path = DagValidator.FindPathOrNull(_steps, _dependencies, successorStepId, predecessorStepId);
        if (path is not null)
        {
            var codesById = _steps.ToDictionary(s => s.Id, s => s.Code);
            var cycle = path.Select(id => codesById[id]).Prepend(predecessor.Code).ToList();
            throw new DependencyCycleException(DagValidator.Canonicalize(cycle));
        }

        var dependency = new StepDependency(Id, predecessorStepId, successorStepId);
        _dependencies.Add(dependency);
        UpdatedAtUtc = nowUtc;
        return dependency;
    }

    public void RemoveDependency(Guid dependencyId, DateTimeOffset nowUtc)
    {
        var dependency = _dependencies.Find(d => d.Id == dependencyId)
            ?? throw new UnknownStepReferenceException(dependencyId);
        _dependencies.Remove(dependency);
        UpdatedAtUtc = nowUtc;
    }

    public PlatingBlueprint UpsertBlueprint(PlateShape shape, int plateDiameterMm, string? notes,
        IReadOnlyList<PlatingElementDefinition> elements, DateTimeOffset nowUtc)
    {
        ArgumentNullException.ThrowIfNull(elements);
        if (elements.Count > DomainLimits.MaxPlatingElements)
        {
            throw new RecipeLimitExceededException(nameof(DomainLimits.MaxPlatingElements),
                DomainLimits.MaxPlatingElements);
        }

        foreach (var element in elements)
        {
            FindStep(element.SourceStepId);
        }

        if (Blueprint is null)
        {
            Blueprint = new PlatingBlueprint(Id, shape, plateDiameterMm, notes, elements, nowUtc);
        }
        else
        {
            Blueprint.Replace(shape, plateDiameterMm, notes, elements, nowUtc);
        }

        UpdatedAtUtc = nowUtc;
        return Blueprint;
    }

    public ScheduleResult BuildSchedule(DateTimeOffset targetServeTimeUtc) =>
        CriticalPathScheduler.Compute(_steps, _dependencies, targetServeTimeUtc);

    private CookingStep FindStep(Guid stepId) =>
        _steps.Find(s => s.Id == stepId) ?? throw new UnknownStepReferenceException(stepId);

    private void EnsureCodeIsFree(string code, Guid? exceptStepId)
    {
        if (_steps.Exists(s => s.Id != exceptStepId && string.Equals(s.Code, code, StringComparison.Ordinal)))
        {
            throw new DuplicateStepCodeException(code);
        }
    }

    private static (string Name, string? Description, int Servings) ValidateDetails(
        string name, string? description, int servings) =>
    (
        Guard.AgainstNullOrWhiteSpace(name, nameof(Name), DomainLimits.RecipeNameMaxLength,
            DomainLimits.RecipeNameMinLength),
        Guard.AgainstTooLong(description, nameof(Description), DomainLimits.RecipeDescriptionMaxLength),
        Guard.AgainstOutOfRange(servings, DomainLimits.ServingsMin, DomainLimits.ServingsMax, nameof(Servings))
    );
}
