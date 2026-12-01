using System.Net;
using System.Net.Http.Headers;
using System.Text;
using FluentAssertions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using MiseEnPlace.Application.Sessions.Dtos;
using MiseEnPlace.Domain.Common;
using MiseEnPlace.Infrastructure.Identity;
using MiseEnPlace.IntegrationTests.Infrastructure;
using Xunit;

namespace MiseEnPlace.IntegrationTests;

[Collection(PostgresTestGroup.Name)]
public class SecurityTests(PostgresFixture postgres) : ApiTestBase(postgres)
{
    private readonly PostgresFixture _postgres = postgres;

    public static TheoryData<string, string> ProtectedEndpoints => new()
    {
        { "GET", "/api/v1/recipes" },
        { "GET", $"/api/v1/recipes/{Guid.NewGuid()}" },
        { "GET", $"/api/v1/recipes/{Guid.NewGuid()}/blueprint" },
        { "POST", "/api/v1/recipes" },
        { "POST", "/api/v1/kitchen-sessions" },
        { "POST", $"/api/v1/kitchen-sessions/{Guid.NewGuid()}/start" },
    };

    [Theory]
    [MemberData(nameof(ProtectedEndpoints))]
    public async Task AnyApiEndpoint_WithoutToken_Returns401ProblemDetails(string method, string path)
    {
        var client = AnonymousClient();
        using var request = new HttpRequestMessage(new HttpMethod(method), new Uri(path, UriKind.Relative));
        if (method == "POST")
        {
            request.Content = new StringContent("{}", Encoding.UTF8, "application/json");
        }

        using var response = await client.SendAsync(request);

        await response.ShouldBeProblemAsync(HttpStatusCode.Unauthorized, "unauthorized");
        response.Headers.WwwAuthenticate.Should().Contain(h => h.Scheme == "Bearer");
    }

    [Fact]
    public async Task GetRecipe_OfAnotherChef_Returns404()
    {
        var owner = await ChefAsync();
        var intruder = await ChefAsync();
        var recipe = await owner.CreateGoldenCaseAAsync();

        using var response = await intruder.GetAsync($"/api/v1/recipes/{recipe.Id}");
        using var missing = await intruder.GetAsync($"/api/v1/recipes/{Guid.NewGuid()}");

        // Ajeno e inexistente responden igual: no se revela que el recurso existe.
        await response.ShouldBeProblemAsync(HttpStatusCode.NotFound, "resource-not-found");
        await missing.ShouldBeProblemAsync(HttpStatusCode.NotFound, "resource-not-found");
    }

    [Fact]
    public async Task StartSession_OfAnotherChef_Returns404()
    {
        var owner = await ChefAsync();
        var intruder = await ChefAsync();
        var recipe = await owner.CreateGoldenCaseAAsync();
        var session = await owner.CreateSessionAsync(recipe.Id, GoldenCases.ServeInOneHour());

        using var response = await intruder.PostAsync($"/api/v1/kitchen-sessions/{session.Id}/start");

        await response.ShouldBeProblemAsync(HttpStatusCode.NotFound, "resource-not-found");
        var unchanged = await owner.GetOkAsync<KitchenSessionDto>($"/api/v1/kitchen-sessions/{session.Id}");
        unchanged.Status.Should().Be(KitchenSessionStatus.Planned);
    }

    [Fact]
    public async Task Responses_IncludeSecurityHeaders()
    {
        var chef = await ChefAsync();

        using var api = await chef.GetAsync("/api/v1/recipes");
        using var viewer = await AnonymousClient().GetAsync(new Uri("/", UriKind.Relative));

        api.StatusCode.Should().Be(HttpStatusCode.OK);
        api.Headers.CacheControl!.NoStore.Should().BeTrue();
        viewer.StatusCode.Should().Be(HttpStatusCode.OK, "el visor estático se sirve sin autenticación");
        viewer.Content.Headers.ContentType!.MediaType.Should().Be("text/html");
        foreach (var response in new[] { api, viewer })
        {
            Header(response, "X-Content-Type-Options").Should().Be("nosniff");
            Header(response, "X-Frame-Options").Should().Be("DENY");
            Header(response, "Referrer-Policy").Should().Be("no-referrer");
            Header(response, "Cross-Origin-Opener-Policy").Should().Be("same-origin");
            Header(response, "Permissions-Policy").Should().Contain("camera=()");
            Header(response, "Content-Security-Policy").Should().Contain("script-src 'self';")
                .And.Contain("frame-ancestors 'none'").And.NotContain("unsafe-inline");
            response.Headers.Contains("Server").Should().BeFalse();
        }
    }

    [Fact]
    public async Task RateLimit_ExceedsPermit_Returns429WithRetryAfter()
    {
        await using var factory = new RateLimitingApiFactory(_postgres);
        using var chef = await factory.CreateChefAsync();

        for (var i = 0; i < RateLimitingApiFactory.ApiPermitLimit; i++)
        {
            using var allowed = await chef.GetAsync("/api/v1/recipes");
            allowed.StatusCode.Should().Be(HttpStatusCode.OK, $"el request {i + 1} está dentro del cupo");
        }

        using var rejected = await chef.GetAsync("/api/v1/recipes");

        await rejected.ShouldBeProblemAsync(HttpStatusCode.TooManyRequests, "rate-limit-exceeded");
        rejected.Headers.RetryAfter.Should().NotBeNull();
        rejected.Headers.RetryAfter!.Delta.Should().BePositive();
    }

    [Fact]
    public async Task Body_Over256KB_Returns413()
    {
        await using var factory = new KestrelApiFactory(_postgres);
        using var http = factory.CreateKestrelClient();
        using var chef = await AuthenticatedClient.CreateAsync(http, AuthenticatedClient.NewHandle());
        var description = new string('a', 300 * 1024);
        using var content = new StringContent(
            $$"""{"name":"Receta enorme","description":"{{description}}","servings":2}""",
            Encoding.UTF8, "application/json");
        content.Headers.ContentLength.Should().BeGreaterThan(262_144);

        using var response = await chef.Http.PostAsync(new Uri("/api/v1/recipes", UriKind.Relative), content);

        await response.ShouldBeProblemAsync(HttpStatusCode.RequestEntityTooLarge, "payload-too-large");
    }

    [Fact]
    public async Task DemoToken_WhenDisabled_Returns404()
    {
        var disabled = Factory.WithWebHostBuilder(builder =>
            builder.UseSetting("Auth:DemoTokenEndpointEnabled", "false"));
        using var client = disabled.CreateClient();
        // Con token válido: sin él la FallbackPolicy respondería 401 antes de descubrir que la ruta no existe.
        var token = disabled.Services.GetRequiredService<DemoTokenIssuer>().Issue("chef-sin-endpoint").AccessToken;
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        using var body = new StringContent("""{"chefHandle":"demo"}""", Encoding.UTF8, "application/json");

        using var response = await client.PostAsync(new Uri("/api/v1/auth/demo-token", UriKind.Relative), body);

        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    private static string Header(HttpResponseMessage response, string name) =>
        response.Headers.TryGetValues(name, out var values) ? string.Join(",", values) : string.Empty;
}
