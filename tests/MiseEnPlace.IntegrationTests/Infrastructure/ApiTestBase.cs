using Xunit;

namespace MiseEnPlace.IntegrationTests.Infrastructure;

/// <summary>Una API (y una base) por clase de test; los clientes que se piden se liberan al terminar.</summary>
public abstract class ApiTestBase<TFactory>(TFactory factory) : IAsyncLifetime
    where TFactory : MiseEnPlaceApiFactory
{
    private readonly List<IDisposable> _ownedClients = [];

    protected TFactory Factory { get; } = factory;

    protected async Task<AuthenticatedClient> ChefAsync(string? chefHandle = null)
    {
        var client = await Factory.CreateChefAsync(chefHandle);
        _ownedClients.Add(client);
        return client;
    }

    protected HttpClient AnonymousClient()
    {
        var client = Factory.CreateClient();
        _ownedClients.Add(client);
        return client;
    }

    public Task InitializeAsync() => Task.CompletedTask;

    public virtual async Task DisposeAsync()
    {
        foreach (var client in _ownedClients)
        {
            client.Dispose();
        }

        await Factory.DisposeAsync();
    }
}

public abstract class ApiTestBase(PostgresFixture postgres)
    : ApiTestBase<MiseEnPlaceApiFactory>(new MiseEnPlaceApiFactory(postgres));
