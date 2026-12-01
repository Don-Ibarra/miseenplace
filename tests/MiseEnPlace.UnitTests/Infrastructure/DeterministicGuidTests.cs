using FluentAssertions;
using MiseEnPlace.Infrastructure.Identity;
using Xunit;

namespace MiseEnPlace.UnitTests.Infrastructure;

public class DeterministicGuidTests
{
    [Fact]
    public void ForChefHandle_SameHandle_ReturnsSameGuid()
    {
        DeterministicGuid.ForChefHandle("demo").Should().Be(DeterministicGuid.ForChefHandle("demo"));
    }

    [Fact]
    public void ForChefHandle_DifferentHandles_ReturnDifferentGuids()
    {
        DeterministicGuid.ForChefHandle("demo").Should().NotBe(DeterministicGuid.ForChefHandle("chef-ana"));
    }

    // Valores de referencia calculados con uuid.uuid5 de Python sobre el mismo namespace.
    [Theory]
    [InlineData("demo", "081d1a25-2606-52d3-bfa1-54bdc0c90b5f")]
    [InlineData("chef-ana", "25b19a0e-49e1-5a70-8fcf-a33874feffdf")]
    public void ForChefHandle_MatchesRfc9562UuidV5(string handle, string expected)
    {
        var chefId = DeterministicGuid.ForChefHandle(handle);

        chefId.Should().Be(Guid.Parse(expected));
        chefId.Version.Should().Be(5);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void ForChefHandle_BlankHandle_Throws(string handle)
    {
        var act = () => DeterministicGuid.ForChefHandle(handle);

        act.Should().Throw<ArgumentException>();
    }
}
