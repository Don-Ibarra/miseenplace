using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using MiseEnPlace.Application;
using MiseEnPlace.Application.Abstractions;
using MiseEnPlace.Infrastructure;
using MiseEnPlace.Infrastructure.Persistence;
using MiseEnPlace.Infrastructure.RealTime;
using MiseEnPlace.Presentation.Auth;
using MiseEnPlace.Presentation.ErrorHandling;
using MiseEnPlace.Presentation.Hubs;
using MiseEnPlace.Presentation.OpenApi;
using MiseEnPlace.Presentation.Security;

var builder = WebApplication.CreateBuilder(args);
var configuration = builder.Configuration;

builder.Services.AddApplication(configuration);
builder.Services.AddInfrastructure(configuration);
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<ICurrentUser, HttpCurrentUser>();
builder.Services.AddScoped<IKitchenPassNotifier, SignalRKitchenPassNotifier<KitchenPassHub>>();

builder.Services.AddControllers(options =>
    {
        var messages = options.ModelBindingMessageProvider;
        messages.SetMissingBindRequiredValueAccessor(name => $"Falta el parámetro '{name}'.");
        messages.SetAttemptedValueIsInvalidAccessor((value, name) => $"El valor '{value}' no es válido para '{name}'.");
        messages.SetValueIsInvalidAccessor(value => $"El valor '{value}' no es válido.");
        messages.SetMissingRequestBodyRequiredValueAccessor(() => "Falta el cuerpo del request.");
    })
    .ConfigureApplicationPartManager(parts =>
        parts.FeatureProviders.Add(new DemoTokenEndpointFeatureProvider(configuration)))
    .AddJsonOptions(options => ConfigureJson(options.JsonSerializerOptions, rejectUnknownMembers: true))
    .ConfigureApiBehaviorOptions(options =>
        options.InvalidModelStateResponseFactory = InvalidModelStateResponse.Create);
// Serializador de los ProblemDetails que escribe IProblemDetailsService.
builder.Services.ConfigureHttpJsonOptions(options =>
    ConfigureJson(options.SerializerOptions, rejectUnknownMembers: false));

builder.Services.AddProblemDetails(options => options.CustomizeProblemDetails = ProblemFactory.Customize);
builder.Services.AddExceptionHandler<GlobalExceptionHandler>();

builder.Services.AddJwtAuthentication();
builder.Services.AddAuthorizationBuilder()
    .SetFallbackPolicy(new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build());

builder.Services.AddApiRateLimiting(configuration);
builder.Services.AddSignalR(options =>
    {
        options.MaximumReceiveMessageSize = 32 * 1024;
        options.EnableDetailedErrors = builder.Environment.IsDevelopment();
        options.ClientTimeoutInterval = TimeSpan.FromSeconds(30);
        options.KeepAliveInterval = TimeSpan.FromSeconds(15);
    })
    .AddJsonProtocol(options => ConfigureJson(options.PayloadSerializerOptions, rejectUnknownMembers: false));

builder.Services.AddOpenApi("v1", options =>
{
    options.AddDocumentTransformer<BearerSecuritySchemeTransformer>();
    options.AddOperationTransformer<BearerSecuritySchemeTransformer>();
});
builder.Services.AddHealthChecks();

builder.WebHost.ConfigureKestrel(kestrel =>
{
    kestrel.Limits.MaxRequestBodySize = 262_144;
    kestrel.AddServerHeader = false;
});

var app = builder.Build();

app.UseExceptionHandler();
app.UseStatusCodePages();
app.UseMiddleware<SecurityHeadersMiddleware>();
if (!app.Environment.IsDevelopment())
{
    // Efectivo solo detrÃ¡s de TLS.
    app.UseHsts();
}

if (app.Configuration.GetValue<bool>("Security:HttpsRedirection"))
{
    app.UseHttpsRedirection();
}

// El visor no contiene datos: se sirve sin autenticaciÃ³n.
app.UseDefaultFiles();
app.UseStaticFiles();

var openApiEnabled = app.Configuration.GetValue<bool>("OpenApi:Enabled");
if (openApiEnabled)
{
    // Antes de la autorizaciÃ³n: la FallbackPolicy tambiÃ©n alcanza a los requests sin endpoint, como los de Swagger UI.
    app.UseSwaggerUI(options => options.SwaggerEndpoint("/openapi/v1.json", "MiseEnPlace v1"));
}

app.UseRouting();
app.UseAuthentication();
app.UseAuthorization();
// DespuÃ©s de la autenticaciÃ³n: la polÃ­tica "api" particiona por el claim sub.
app.UseRateLimiter();

app.MapControllers().RequireApiRateLimiting();
app.MapHub<KitchenPassHub>(JwtAuthenticationSetup.KitchenPassHubPath);
if (openApiEnabled)
{
    app.MapOpenApi().AllowAnonymous();
}

// Liveness no ejecuta checks: solo confirma que el proceso responde.
app.MapHealthChecks("/health/live", new HealthCheckOptions { Predicate = _ => false }).AllowAnonymous();
// Readiness corre los checks etiquetados "ready" (la base de datos la registra Infrastructure).
app.MapHealthChecks("/health/ready", new HealthCheckOptions { Predicate = check => check.Tags.Contains("ready") })
    .AllowAnonymous();

await DatabaseInitializer.InitializeAsync(app.Services, app.Lifetime.ApplicationStopping);
await app.RunAsync();

static void ConfigureJson(JsonSerializerOptions options, bool rejectUnknownMembers)
{
    options.PropertyNamingPolicy = JsonNamingPolicy.CamelCase;
    options.Converters.Add(new JsonStringEnumConverter());
    options.MaxDepth = 32;
    if (rejectUnknownMembers)
    {
        // Propiedades desconocidas â†’ 400: mitiga mass assignment (OWASP API3).
        options.UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow;
    }
}

public partial class Program;
