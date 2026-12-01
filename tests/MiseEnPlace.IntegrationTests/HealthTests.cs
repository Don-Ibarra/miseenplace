using System.Net;
using FluentAssertions;
using MiseEnPlace.IntegrationTests.Infrastructure;
using Xunit;

namespace MiseEnPlace.IntegrationTests;

[Collection(PostgresTestGroup.Name)]
public class HealthTests(PostgresFixture postgres) : ApiTestBase(postgres)
{
    [Fact]
    public async Task Ready_WithDatabase_Returns200()
    {
        var client = AnonymousClient();

        using var ready = await client.GetAsync(new Uri("/health/ready", UriKind.Relative));
        using var live = await client.GetAsync(new Uri("/health/live", UriKind.Relative));

        ready.StatusCode.Should().Be(HttpStatusCode.OK);
        (await ready.Content.ReadAsStringAsync()).Should().Be("Healthy");
        live.StatusCode.Should().Be(HttpStatusCode.OK);
    }
}
