using FluentAssertions;
using FluentValidation;
using MiseEnPlace.Application.Common.Behaviors;
using MiseEnPlace.Application.Common.Paging;
using MiseEnPlace.Application.Recipes.Dtos;
using MiseEnPlace.Application.Recipes.Queries.ListRecipes;
using Xunit;

namespace MiseEnPlace.UnitTests.Application;

public class ValidationBehaviorTests
{
    private static readonly PagedResult<RecipeSummaryDto> EmptyPage = new([], 1, 20, 0);

    private readonly ValidationBehavior<ListRecipesQuery, PagedResult<RecipeSummaryDto>> _behavior =
        new([new ListRecipesQueryValidator()]);

    [Fact]
    public async Task Handle_InvalidRequest_ThrowsBeforeHandler()
    {
        var handlerCalled = false;

        var act = () => _behavior.Handle(new ListRecipesQuery(0, 51), _ =>
        {
            handlerCalled = true;
            return Task.FromResult(EmptyPage);
        }, CancellationToken.None);

        var thrown = await act.Should().ThrowAsync<ValidationException>();
        thrown.Which.Errors.Select(e => e.PropertyName).Should().BeEquivalentTo("Page", "PageSize");
        handlerCalled.Should().BeFalse();
    }

    [Fact]
    public async Task Handle_ValidRequest_CallsNext()
    {
        var handlerCalled = false;

        var result = await _behavior.Handle(new ListRecipesQuery(1, 20), _ =>
        {
            handlerCalled = true;
            return Task.FromResult(EmptyPage);
        }, CancellationToken.None);

        handlerCalled.Should().BeTrue();
        result.Should().BeSameAs(EmptyPage);
    }
}
