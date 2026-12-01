using MiseEnPlace.Application.Abstractions;

namespace MiseEnPlace.UnitTests.Fakes;

public sealed class FixedCurrentUser(Guid chefId) : ICurrentUser
{
    public Guid ChefId { get; } = chefId;
}
