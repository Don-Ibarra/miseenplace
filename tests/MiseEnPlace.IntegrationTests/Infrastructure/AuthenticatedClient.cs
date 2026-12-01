using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using FluentAssertions;
using MiseEnPlace.Application.Plating.Dtos;
using MiseEnPlace.Application.Recipes.Dtos;
using MiseEnPlace.Application.Sessions.Dtos;
using MiseEnPlace.Domain.Common;
using MiseEnPlace.Presentation.Contracts;

namespace MiseEnPlace.IntegrationTests.Infrastructure;

/// <summary>Cliente HTTP con el token demo de un chef y atajos para armar recetas por la API.</summary>
public sealed class AuthenticatedClient : IDisposable
{
    private AuthenticatedClient(HttpClient http, string chefHandle, string accessToken, Guid chefId)
    {
        Http = http;
        ChefHandle = chefHandle;
        AccessToken = accessToken;
        ChefId = chefId;
    }

    public HttpClient Http { get; }

    public string ChefHandle { get; }

    public string AccessToken { get; }

    public Guid ChefId { get; }

    /// <summary>Handle único por test: aísla los datos sin limpiar la base.</summary>
    public static string NewHandle() => $"chef-{Guid.NewGuid():N}"[..20];

    public static async Task<AuthenticatedClient> CreateAsync(HttpClient http, string chefHandle)
    {
        ArgumentNullException.ThrowIfNull(http);

        using var response = await http.PostAsJsonAsync(new Uri("/api/v1/auth/demo-token", UriKind.Relative),
            new DemoTokenRequest(chefHandle), ApiJson.Options);
        var token = await ReadAsync<DemoTokenResponse>(response, HttpStatusCode.OK);

        http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token.AccessToken);
        return new AuthenticatedClient(http, chefHandle, token.AccessToken, token.ChefId);
    }

    public Task<HttpResponseMessage> GetAsync(string path) => Http.GetAsync(new Uri(path, UriKind.Relative));

    public Task<HttpResponseMessage> PostAsync<T>(string path, T body) =>
        Http.PostAsJsonAsync(new Uri(path, UriKind.Relative), body, ApiJson.Options);

    public Task<HttpResponseMessage> PostAsync(string path) =>
        Http.PostAsync(new Uri(path, UriKind.Relative), content: null);

    public Task<HttpResponseMessage> PutAsync<T>(string path, T body) =>
        Http.PutAsJsonAsync(new Uri(path, UriKind.Relative), body, ApiJson.Options);

    public Task<HttpResponseMessage> DeleteAsync(string path) => Http.DeleteAsync(new Uri(path, UriKind.Relative));

    /// <summary>GET que exige 200 y deserializa la respuesta.</summary>
    public async Task<T> GetOkAsync<T>(string path)
    {
        using var response = await GetAsync(path);
        return await ReadAsync<T>(response, HttpStatusCode.OK);
    }

    public static async Task<T> ReadAsync<T>(HttpResponseMessage response, HttpStatusCode expected)
    {
        ArgumentNullException.ThrowIfNull(response);
        response.StatusCode.Should().Be(expected, await response.Content.ReadAsStringAsync());
        return (await response.Content.ReadFromJsonAsync<T>(ApiJson.Options))!;
    }

    public async Task<RecipeDetailDto> CreateRecipeAsync(string name = "Receta de integración", int servings = 2)
    {
        using var response = await PostAsync("/api/v1/recipes", new RecipeRequest(name, null, servings));
        return await ReadAsync<RecipeDetailDto>(response, HttpStatusCode.Created);
    }

    public async Task<CookingStepDto> AddStepAsync(Guid recipeId, string code, int durationSeconds,
        int holdingWindowSeconds, KitchenStation station = KitchenStation.Hot, string? name = null)
    {
        using var response = await PostAsync($"/api/v1/recipes/{recipeId}/steps",
            new CookingStepRequest(code, name ?? $"Paso {code}", station, durationSeconds, holdingWindowSeconds,
                null, null));
        return await ReadAsync<CookingStepDto>(response, HttpStatusCode.Created);
    }

    public async Task<StepDependencyDto> AddDependencyAsync(Guid recipeId, Guid predecessorStepId,
        Guid successorStepId)
    {
        using var response = await PostAsync($"/api/v1/recipes/{recipeId}/dependencies",
            new StepDependencyRequest(predecessorStepId, successorStepId));
        return await ReadAsync<StepDependencyDto>(response, HttpStatusCode.Created);
    }

    /// <summary>Arma la receta paso a paso; cada paso declara sus predecesores por código.</summary>
    public async Task<TestRecipe> CreateRecipeAsync(string name, IEnumerable<StepSpec> steps)
    {
        ArgumentNullException.ThrowIfNull(steps);

        var recipe = await CreateRecipeAsync(name);
        var specs = steps.ToList();
        var ids = new Dictionary<string, Guid>(StringComparer.Ordinal);
        foreach (var spec in specs)
        {
            var step = await AddStepAsync(recipe.Id, spec.Code, spec.DurationSeconds, spec.HoldingWindowSeconds,
                spec.Station, spec.Name);
            ids[spec.Code] = step.Id;
        }

        foreach (var spec in specs)
        {
            foreach (var predecessor in spec.Predecessors)
            {
                await AddDependencyAsync(recipe.Id, ids[predecessor], ids[spec.Code]);
            }
        }

        return new TestRecipe(recipe.Id, ids);
    }

    public Task<TestRecipe> CreateGoldenCaseAAsync() =>
        CreateRecipeAsync("Lomo, puré y demi-glace", GoldenCases.A);

    public async Task<KitchenSessionDto> CreateSessionAsync(Guid recipeId, DateTimeOffset targetServeTimeUtc)
    {
        using var response = await PostAsync("/api/v1/kitchen-sessions",
            new CreateKitchenSessionRequest(recipeId, targetServeTimeUtc));
        return await ReadAsync<KitchenSessionDto>(response, HttpStatusCode.Created);
    }

    public async Task<KitchenSessionDto> StartSessionAsync(Guid sessionId)
    {
        using var response = await PostAsync($"/api/v1/kitchen-sessions/{sessionId}/start");
        return await ReadAsync<KitchenSessionDto>(response, HttpStatusCode.OK);
    }

    /// <summary>Caso dorado A con una sesión ya iniciada y despacho dentro de una hora.</summary>
    public async Task<(TestRecipe Recipe, KitchenSessionDto Session)> CreateRunningGoldenSessionAsync()
    {
        var recipe = await CreateGoldenCaseAAsync();
        var session = await CreateSessionAsync(recipe.Id, GoldenCases.ServeInOneHour());
        return (recipe, await StartSessionAsync(session.Id));
    }

    public async Task<ScheduledStepDto> StepActionAsync(Guid sessionId, Guid stepId, string action)
    {
        using var response = await PostAsync($"/api/v1/kitchen-sessions/{sessionId}/steps/{stepId}/{action}");
        return await ReadAsync<ScheduledStepDto>(response, HttpStatusCode.OK);
    }

    public async Task<PlatingBlueprintDto> PutBlueprintAsync(Guid recipeId, PlatingBlueprintRequest request)
    {
        using var response = await PutAsync($"/api/v1/recipes/{recipeId}/blueprint", request);
        return await ReadAsync<PlatingBlueprintDto>(response, HttpStatusCode.OK);
    }

    public void Dispose() => Http.Dispose();
}

public sealed record StepSpec(string Code, string Name, KitchenStation Station, int DurationSeconds,
    int HoldingWindowSeconds, params string[] Predecessors);

public sealed record TestRecipe(Guid Id, IReadOnlyDictionary<string, Guid> StepIds)
{
    public Guid Step(string code) => StepIds[code];
}

/// <summary>Casos dorados de SPEC §3.6: los mismos que siembra <c>DemoDataSeeder</c> y usan los tests unitarios.</summary>
public static class GoldenCases
{
    public const int AMakespanSeconds = 1920;

    public static IReadOnlyList<StepSpec> A { get; } =
    [
        new("S1", "Reducir demi-glace", KitchenStation.Sauce, 1800, 900),
        new("S2", "Hervir papas", KitchenStation.Hot, 1200, 600),
        new("S3", "Montar puré con manteca", KitchenStation.Hot, 300, 300, "S2"),
        new("S4", "Sellar lomo", KitchenStation.Hot, 240, 120),
        new("S5", "Terminar lomo en horno", KitchenStation.Hot, 480, 60, "S4"),
        new("S6", "Reposar lomo", KitchenStation.Pass, 300, 120, "S5"),
        new("S7", "Emplatar", KitchenStation.Pass, 120, 60, "S1", "S3", "S6"),
    ];

    /// <summary>Orden en que el plan devuelve los pasos: por inicio más temprano y código.</summary>
    public static IReadOnlyList<string> AScheduleOrder { get; } = ["S1", "S2", "S4", "S5", "S3", "S6", "S7"];

    public static IReadOnlyList<StepSpec> B(int holdingWindowSeconds) =>
    [
        new("P", "Base de salsa", KitchenStation.Sauce, 600, holdingWindowSeconds),
        new("Q", "Glasear", KitchenStation.Hot, 60, 60, "P"),
        new("R", "Emplatar", KitchenStation.Pass, 120, 60, "P", "Q"),
    ];

    public static DateTimeOffset ServeInOneHour() => WholeSeconds(DateTimeOffset.UtcNow.AddHours(1));

    /// <summary>Sin fracciones de segundo: PostgreSQL guarda microsegundos y las comparaciones serían frágiles.</summary>
    public static DateTimeOffset WholeSeconds(DateTimeOffset value) =>
        new(value.UtcTicks - (value.UtcTicks % TimeSpan.TicksPerSecond), TimeSpan.Zero);
}
