using FluentAssertions;
using MiseEnPlace.Application.Sessions.Queries.GetKitchenSessionSnapshot;
using MiseEnPlace.Domain.Sessions;
using MiseEnPlace.UnitTests.Builders;
using MiseEnPlace.UnitTests.Fakes;
using Xunit;

namespace MiseEnPlace.UnitTests.Application;

public class GetKitchenSessionSnapshotQueryHandlerTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 10, 20, 0, 0, TimeSpan.Zero);

    private readonly KitchenSession _session =
        KitchenSession.Create(RecipeBuilder.GoldenCaseA(), RecipeBuilder.GoldenTargetUtc, Now);

    private GetKitchenSessionSnapshotQueryHandler Handler() => new(new InMemoryKitchenSessionRepository(_session));

    [Fact]
    public async Task Handle_OwnSession_ReturnsSnapshot()
    {
        var dto = await Handler().Handle(new GetKitchenSessionSnapshotQuery(_session.Id, RecipeBuilder.OwnerId),
            CancellationToken.None);

        dto.Should().NotBeNull();
        dto!.Id.Should().Be(_session.Id);
        dto.Steps.Should().HaveCount(7);
    }

    [Fact]
    public async Task Handle_OtherChefsSession_ReturnsNull()
    {
        var otherChef = Guid.Parse("0193a1b2-0000-7000-8000-000000000099");

        var dto = await Handler().Handle(new GetKitchenSessionSnapshotQuery(_session.Id, otherChef),
            CancellationToken.None);

        dto.Should().BeNull();
    }
}
