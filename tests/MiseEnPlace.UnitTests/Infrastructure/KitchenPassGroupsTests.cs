using FluentAssertions;
using MiseEnPlace.Domain.Common;
using MiseEnPlace.Infrastructure.RealTime;
using Xunit;

namespace MiseEnPlace.UnitTests.Infrastructure;

public class KitchenPassGroupsTests
{
    private static readonly Guid SessionId = Guid.Parse("01938f2e-7c1a-7b3e-9f00-1234567890ab");

    [Fact]
    public void Session_UsesCompactGuid()
    {
        KitchenPassGroups.Session(SessionId).Should().Be("kitchen-session:01938f2e7c1a7b3e9f001234567890ab");
    }

    [Fact]
    public void Station_AppendsStationName()
    {
        KitchenPassGroups.Station(SessionId, KitchenStation.Sauce)
            .Should().Be("kitchen-session:01938f2e7c1a7b3e9f001234567890ab:station:Sauce");
    }

    [Fact]
    public void StationAndPass_RegularStation_TargetsStationAndPass()
    {
        KitchenPassGroups.StationAndPass(SessionId, KitchenStation.Hot).Should().Equal(
            KitchenPassGroups.Station(SessionId, KitchenStation.Hot),
            KitchenPassGroups.Station(SessionId, KitchenStation.Pass));
    }

    [Fact]
    public void StationAndPass_PassStation_DoesNotDuplicateGroup()
    {
        KitchenPassGroups.StationAndPass(SessionId, KitchenStation.Pass)
            .Should().ContainSingle().Which.Should().Be(KitchenPassGroups.Station(SessionId, KitchenStation.Pass));
    }
}
