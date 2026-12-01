using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.Extensions.DependencyInjection;

namespace MiseEnPlace.IntegrationTests.Infrastructure;

/// <summary>
/// La API sobre Kestrel real: el TestServer no aplica <c>MaxRequestBodySize</c>, así que el 413 de los 256 KB
/// solo se puede comprobar con el servidor de producción.
/// </summary>
public sealed class KestrelApiFactory : MiseEnPlaceApiFactory
{
    public KestrelApiFactory(PostgresFixture postgres)
        : base(postgres)
    {
        UseKestrel(0);
    }

    public HttpClient CreateKestrelClient()
    {
        StartServer();
        var address = Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!
            .Addresses.First();
        return new HttpClient { BaseAddress = new Uri(address) };
    }
}
