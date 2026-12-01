using System.Reflection;
using Microsoft.AspNetCore.Mvc.ApplicationParts;
using Microsoft.AspNetCore.Mvc.Controllers;
using MiseEnPlace.Presentation.Controllers;

namespace MiseEnPlace.Presentation.Auth;

/// <summary>
/// Con <c>Auth:DemoTokenEndpointEnabled = false</c> el <see cref="AuthController"/> no se registra: la ruta no existe
/// (404) y tampoco aparece en OpenAPI. La configuración se lee al construir los endpoints y no al registrar servicios,
/// para respetar los valores que inyectan los tests de integración.
/// </summary>
internal sealed class DemoTokenEndpointFeatureProvider(IConfiguration configuration)
    : IApplicationFeatureProvider<ControllerFeature>
{
    public const string EnabledKey = "Auth:DemoTokenEndpointEnabled";

    public void PopulateFeature(IEnumerable<ApplicationPart> parts, ControllerFeature feature)
    {
        if (!configuration.GetValue<bool>(EnabledKey))
        {
            feature.Controllers.Remove(typeof(AuthController).GetTypeInfo());
        }
    }
}
