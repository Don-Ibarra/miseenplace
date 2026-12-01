# SPEC-IMPLEMENTACION — Documento maestro de MiseEnPlace

> **Fuente única de verdad** para la fase de programación. Si el código y esta SPEC difieren, se corrige primero la SPEC (con un commit propio) y después el código. Las decisiones que justifican lo que sigue están en `docs/adrs/ADR-001` a `ADR-004`.

**Calendario:** día de trabajo 1 = 2026-12-02 · congelamiento de código = 2026-12-10 (día 9) · entrega = 2026-12-12.

---

## 0. Convenciones y glosario

| Término | Definición |
|---|---|
| **Chef** | Usuario autenticado. Se identifica con `ChefId` (`Guid`, claim `sub` del JWT). Es el `OwnerId` de sus recursos. |
| **Recipe** | Agregado raíz: receta con su grafo de pasos, dependencias y blueprint de emplatado. |
| **CookingStep** | Nodo del DAG. Tiene duración, estación, temperatura objetivo opcional y ventana térmica. |
| **StepDependency** | Arista dirigida `Predecessor → Successor`: el sucesor consume la salida del predecesor y no puede empezar hasta que este termine. |
| **HoldingWindow** | Ventana de estabilidad térmica: segundos máximos que la salida de un paso puede esperar, después de terminado, hasta que la consuma su sucesor. |
| **TargetServeTime (T)** | Instante UTC objetivo de despacho en el pase. |
| **PlanStart (T0)** | `T − Makespan`: instante en que debe arrancar el primer paso. |
| **Makespan (L)** | Duración del camino más largo del DAG (Ruta Crítica), en segundos. |
| **StartOffset** | Segundos desde `T0` en que arranca un paso según el plan ALAP (*As Late As Possible*). |
| **KitchenSession** | Agregado raíz: ejecución en vivo de un plan, con snapshot inmutable del schedule. |
| **Estación (`KitchenStation`)** | `Hot` (Fuegos), `Cold` (Cuarto frío), `Sauce` (Salsas), `Pastry` (Pastelería), `Pass` (Pase). |

**Convenciones de código**
- Nombres de código en inglés; documentación y mensajes de error (`title`, `detail`) en español.
- Todas las fechas son `DateTimeOffset` en UTC (`Offset == TimeSpan.Zero`); todas las duraciones son `int` en segundos con sufijo `Seconds`.
- Ids: `Guid.CreateVersion7()`. Desempate determinístico: `string.CompareOrdinal` sobre `Code`.
- `sealed` por defecto en clases concretas; `record` para DTOs, commands, queries y eventos.
- File-scoped namespaces; `Nullable` habilitado; warnings como errores.

---

## 1. Estructura de la solución

### 1.1 Árbol de carpetas (exacto)

```
MiseEnPlace/
├── MiseEnPlace.sln
├── global.json
├── Directory.Build.props
├── Directory.Packages.props
├── .editorconfig
├── .gitignore
├── .dockerignore
├── .env.example
├── docker-compose.yml
├── README.md
├── .config/
│   └── dotnet-tools.json                      # dotnet-ef 10.0.0
├── .github/
│   ├── dependabot.yml
│   └── workflows/
│       └── ci.yml
├── docs/
│   ├── 01-problema.md
│   ├── SPEC-IMPLEMENTACION.md
│   ├── plan-evolucion.md
│   ├── x-factor-comparativa.md
│   └── adrs/
│       ├── ADR-001-clean-architecture-cqrs.md
│       ├── ADR-002-contrato-http-openapi-problemdetails.md
│       ├── ADR-003-estrategia-tdd-xunit-ci.md
│       └── ADR-004-signalr-tiempo-real-modo-pase.md
├── src/
│   ├── MiseEnPlace.Domain/
│   │   ├── MiseEnPlace.Domain.csproj
│   │   ├── Common/
│   │   │   ├── Entity.cs
│   │   │   ├── IAggregateRoot.cs
│   │   │   ├── Guard.cs
│   │   │   ├── DomainException.cs
│   │   │   ├── DomainLimits.cs
│   │   │   └── KitchenStation.cs
│   │   ├── Recipes/
│   │   │   ├── Recipe.cs
│   │   │   ├── CookingStep.cs
│   │   │   ├── StepDependency.cs
│   │   │   ├── CookingStepDefinition.cs
│   │   │   └── Exceptions/
│   │   │       ├── DuplicateStepCodeException.cs
│   │   │       ├── UnknownStepReferenceException.cs
│   │   │       ├── SelfDependencyException.cs
│   │   │       ├── DuplicateDependencyException.cs
│   │   │       ├── DependencyCycleException.cs
│   │   │       ├── RecipeLimitExceededException.cs
│   │   │       └── StepReferencedByPlatingElementException.cs
│   │   ├── Plating/
│   │   │   ├── PlatingBlueprint.cs
│   │   │   ├── PlatingElement.cs
│   │   │   ├── PlatingElementDefinition.cs
│   │   │   ├── PlatePosition.cs
│   │   │   ├── PlateShape.cs
│   │   │   ├── ElementShape.cs
│   │   │   ├── PlatingTool.cs
│   │   │   └── Exceptions/
│   │   │       └── ElementOutsidePlateException.cs
│   │   ├── Scheduling/
│   │   │   ├── DagValidator.cs
│   │   │   ├── CriticalPathScheduler.cs
│   │   │   ├── ScheduleResult.cs
│   │   │   ├── StepSchedule.cs
│   │   │   ├── ThermalViolation.cs
│   │   │   └── Exceptions/
│   │   │       ├── EmptyRecipeGraphException.cs
│   │   │       └── ThermalWindowViolationException.cs
│   │   └── Sessions/
│   │       ├── KitchenSession.cs
│   │       ├── ScheduledStep.cs
│   │       ├── KitchenSessionStatus.cs
│   │       ├── ScheduledStepStatus.cs
│   │       ├── KitchenAlert.cs
│   │       ├── KitchenAlertType.cs
│   │       ├── KitchenAlertSettings.cs
│   │       ├── StepStartResult.cs
│   │       ├── StepCompletionResult.cs
│   │       └── Exceptions/
│   │           ├── TargetServeTimeTooSoonException.cs
│   │           ├── InvalidSessionStateException.cs
│   │           ├── InvalidStepStateException.cs
│   │           └── StepNotReadyException.cs
│   ├── MiseEnPlace.Application/
│   │   ├── MiseEnPlace.Application.csproj
│   │   ├── DependencyInjection.cs
│   │   ├── Abstractions/
│   │   │   ├── ICurrentUser.cs
│   │   │   ├── IUnitOfWork.cs
│   │   │   ├── IRecipeRepository.cs
│   │   │   ├── IKitchenSessionRepository.cs
│   │   │   └── IKitchenPassNotifier.cs
│   │   ├── Common/
│   │   │   ├── Behaviors/
│   │   │   │   ├── ValidationBehavior.cs
│   │   │   │   └── LoggingBehavior.cs
│   │   │   ├── Exceptions/
│   │   │   │   ├── NotFoundException.cs
│   │   │   │   ├── RecipeHasActiveSessionsException.cs
│   │   │   │   └── ConcurrencyConflictException.cs
│   │   │   ├── Paging/
│   │   │   │   └── PagedResult.cs
│   │   │   └── Options/
│   │   │       └── KitchenPassOptions.cs
│   │   ├── Recipes/
│   │   │   ├── Dtos/            # RecipeSummaryDto, RecipeDetailDto, CookingStepDto, StepDependencyDto, ScheduleDto, StepScheduleDto, ThermalViolationDto
│   │   │   ├── Mapping/RecipeMappings.cs
│   │   │   ├── Commands/
│   │   │   │   ├── CreateRecipe/        # CreateRecipeCommand.cs, CreateRecipeCommandHandler.cs, CreateRecipeCommandValidator.cs
│   │   │   │   ├── UpdateRecipe/
│   │   │   │   ├── DeleteRecipe/
│   │   │   │   ├── AddCookingStep/
│   │   │   │   ├── UpdateCookingStep/
│   │   │   │   ├── RemoveCookingStep/
│   │   │   │   ├── AddStepDependency/
│   │   │   │   └── RemoveStepDependency/
│   │   │   └── Queries/
│   │   │       ├── ListRecipes/
│   │   │       ├── GetRecipeById/
│   │   │       └── GetRecipeSchedule/
│   │   ├── Plating/
│   │   │   ├── Dtos/            # PlatingBlueprintDto, PlatingElementDto, PlatingElementInput
│   │   │   ├── Mapping/PlatingMappings.cs
│   │   │   ├── Commands/UpsertPlatingBlueprint/
│   │   │   └── Queries/GetPlatingBlueprint/
│   │   └── Sessions/
│   │       ├── Dtos/            # KitchenSessionDto, ScheduledStepDto
│   │       ├── Events/          # IKitchenPassClient.cs + 10 records de eventos (§7.5)
│   │       ├── Mapping/SessionMappings.cs
│   │       ├── Commands/
│   │       │   ├── CreateKitchenSession/
│   │       │   ├── StartKitchenSession/
│   │       │   ├── StartSessionStep/
│   │       │   ├── CompleteSessionStep/
│   │       │   ├── CancelKitchenSession/
│   │       │   └── DispatchKitchenAlerts/
│   │       └── Queries/
│   │           ├── GetKitchenSession/
│   │           └── GetKitchenSessionSnapshot/
│   ├── MiseEnPlace.Infrastructure/
│   │   ├── MiseEnPlace.Infrastructure.csproj
│   │   ├── DependencyInjection.cs
│   │   ├── Persistence/
│   │   │   ├── MiseEnPlaceDbContext.cs
│   │   │   ├── UnitOfWork.cs
│   │   │   ├── DatabaseInitializer.cs
│   │   │   ├── DemoDataSeeder.cs
│   │   │   ├── Configurations/
│   │   │   │   ├── RecipeConfiguration.cs
│   │   │   │   ├── CookingStepConfiguration.cs
│   │   │   │   ├── StepDependencyConfiguration.cs
│   │   │   │   ├── PlatingBlueprintConfiguration.cs
│   │   │   │   ├── PlatingElementConfiguration.cs
│   │   │   │   ├── KitchenSessionConfiguration.cs
│   │   │   │   └── ScheduledStepConfiguration.cs
│   │   │   ├── Repositories/
│   │   │   │   ├── RecipeRepository.cs
│   │   │   │   └── KitchenSessionRepository.cs
│   │   │   └── Migrations/          # generadas con dotnet-ef y commiteadas
│   │   ├── RealTime/
│   │   │   ├── KitchenPassGroups.cs
│   │   │   ├── SignalRKitchenPassNotifier.cs
│   │   │   └── KitchenPassTickerService.cs
│   │   └── Identity/
│   │       ├── JwtOptions.cs
│   │       ├── SigningKeyProvider.cs
│   │       ├── DemoTokenIssuer.cs
│   │       └── DeterministicGuid.cs
│   └── MiseEnPlace.Presentation/
│       ├── MiseEnPlace.Presentation.csproj
│       ├── Dockerfile
│       ├── Program.cs
│       ├── appsettings.json
│       ├── appsettings.Development.json
│       ├── appsettings.Demo.json
│       ├── Properties/launchSettings.json
│       ├── Controllers/
│       │   ├── DemoAuthController.cs
│       │   ├── RecipesController.cs
│       │   ├── CookingStepsController.cs
│       │   ├── StepDependenciesController.cs
│       │   ├── PlatingBlueprintsController.cs
│       │   └── KitchenSessionsController.cs
│       ├── Contracts/                # requests HTTP: CreateRecipeRequest, UpdateRecipeRequest, CookingStepRequest, AddStepDependencyRequest, UpsertPlatingBlueprintRequest, CreateKitchenSessionRequest, DemoTokenRequest, DemoTokenResponse
│       ├── Hubs/
│       │   └── KitchenPassHub.cs
│       ├── Auth/
│       │   ├── HttpCurrentUser.cs
│       │   └── ClaimsPrincipalExtensions.cs
│       ├── ErrorHandling/
│       │   ├── GlobalExceptionHandler.cs
│       │   ├── ProblemTypes.cs
│       │   └── ExceptionProblemMap.cs
│       ├── Security/
│       │   ├── SecurityHeadersMiddleware.cs
│       │   └── RateLimitingSetup.cs
│       ├── OpenApi/
│       │   └── BearerSecuritySchemeTransformer.cs
│       └── wwwroot/
│           ├── index.html
│           ├── app.js
│           ├── styles.css
│           └── lib/signalr/signalr.min.js   # @microsoft/signalr 10.0.0, servido localmente
└── tests/
    ├── MiseEnPlace.UnitTests/
    │   ├── MiseEnPlace.UnitTests.csproj
    │   ├── Builders/RecipeBuilder.cs
    │   ├── Fakes/                 # InMemoryRecipeRepository, InMemoryKitchenSessionRepository, FakeUnitOfWork, FixedCurrentUser, RecordingKitchenPassNotifier
    │   ├── Architecture/          # ArchitectureRulesTests, ProblemDetailsMappingTests
    │   ├── Domain/                # RecipeGraphTests, DagValidatorTests, CriticalPathSchedulerTests, PlatingBlueprintTests, KitchenSessionTests, KitchenSessionAlertsTests
    │   └── Application/           # handlers y validators (§8.2)
    └── MiseEnPlace.IntegrationTests/
        ├── MiseEnPlace.IntegrationTests.csproj
        ├── Infrastructure/        # PostgresFixture, MiseEnPlaceApiFactory, AuthenticatedClient, ProblemAssertions
        ├── Recipes/
        ├── Plating/
        ├── Sessions/
        ├── RealTime/
        └── Security/
```

> El enunciado habla de "5 proyectos" y agrupa los tests en el punto 5: la solución tiene **4 proyectos de producción + 2 de tests = 6 `.csproj`**.

### 1.2 Comandos de scaffolding (día 1)

```bash
dotnet new globaljson --sdk-version 10.0.100 --roll-forward latestFeature
dotnet new sln -n MiseEnPlace --format sln        # .NET 10 crea .slnx por defecto; el enunciado pide .sln
dotnet new classlib -n MiseEnPlace.Domain         -o src/MiseEnPlace.Domain
dotnet new classlib -n MiseEnPlace.Application    -o src/MiseEnPlace.Application
dotnet new classlib -n MiseEnPlace.Infrastructure -o src/MiseEnPlace.Infrastructure
dotnet new webapi   -n MiseEnPlace.Presentation   -o src/MiseEnPlace.Presentation --use-controllers
dotnet new xunit    -n MiseEnPlace.UnitTests        -o tests/MiseEnPlace.UnitTests
dotnet new xunit    -n MiseEnPlace.IntegrationTests -o tests/MiseEnPlace.IntegrationTests
dotnet sln add src/*/*.csproj tests/*/*.csproj
dotnet new tool-manifest && dotnet tool install dotnet-ef --version 10.0.0
```

Después de generar, se borran `Class1.cs`, `UnitTest1.cs`, `WeatherForecast*` y se reemplazan los `.csproj` por los de §1.4.

### 1.3 Archivos raíz

**`global.json`**
```json
{ "sdk": { "version": "10.0.100", "rollForward": "latestFeature" } }
```

**`Directory.Build.props`**
```xml
<Project>
  <PropertyGroup>
    <TargetFramework>net10.0</TargetFramework>
    <LangVersion>latest</LangVersion>
    <Nullable>enable</Nullable>
    <ImplicitUsings>enable</ImplicitUsings>
    <TreatWarningsAsErrors>true</TreatWarningsAsErrors>
    <AnalysisLevel>latest-recommended</AnalysisLevel>
    <EnforceCodeStyleInBuild>true</EnforceCodeStyleInBuild>
    <InvariantGlobalization>true</InvariantGlobalization>
    <RestorePackagesWithLockFile>true</RestorePackagesWithLockFile>
    <ManagePackageVersionsCentrally>true</ManagePackageVersionsCentrally>
  </PropertyGroup>
</Project>
```

**`Directory.Packages.props`** (versiones fijas; en el día 1 se ejecuta `dotnet restore` y se ajusta cualquier patch inexistente **dentro del mismo major**, actualizando esta tabla en la misma PR)

```xml
<Project>
  <ItemGroup>
    <!-- Application -->
    <PackageVersion Include="MediatR" Version="12.5.0" />                       <!-- última Apache-2.0; NO subir a >= 13 (ADR-001) -->
    <PackageVersion Include="FluentValidation" Version="12.0.0" />
    <PackageVersion Include="FluentValidation.DependencyInjectionExtensions" Version="12.0.0" />
    <PackageVersion Include="Microsoft.Extensions.Logging.Abstractions" Version="10.0.15" />
    <!-- Infrastructure -->
    <PackageVersion Include="Microsoft.EntityFrameworkCore" Version="10.0.15" />
    <PackageVersion Include="Microsoft.EntityFrameworkCore.Design" Version="10.0.15" />
    <PackageVersion Include="Npgsql.EntityFrameworkCore.PostgreSQL" Version="10.0.4" />
    <PackageVersion Include="Microsoft.Extensions.Diagnostics.HealthChecks.EntityFrameworkCore" Version="10.0.15" />
    <PackageVersion Include="Microsoft.AspNetCore.Authentication.JwtBearer" Version="10.0.15" />
    <!-- Presentation -->
    <PackageVersion Include="Microsoft.AspNetCore.OpenApi" Version="10.0.15" />
    <PackageVersion Include="Swashbuckle.AspNetCore.SwaggerUI" Version="9.0.0" />
    <!-- Tests -->
    <PackageVersion Include="Microsoft.NET.Test.Sdk" Version="17.14.1" />
    <PackageVersion Include="xunit" Version="2.9.3" />
    <PackageVersion Include="xunit.runner.visualstudio" Version="3.1.0" />
    <PackageVersion Include="FluentAssertions" Version="7.0.0" />               <!-- 7.x Apache-2.0; NO subir a >= 8 (ADR-003) -->
    <PackageVersion Include="Microsoft.Extensions.TimeProvider.Testing" Version="10.0.0" />
    <PackageVersion Include="coverlet.msbuild" Version="6.0.4" />
    <PackageVersion Include="Microsoft.AspNetCore.Mvc.Testing" Version="10.0.15" />
    <PackageVersion Include="Microsoft.AspNetCore.SignalR.Client" Version="10.0.15" />
    <PackageVersion Include="Testcontainers.PostgreSql" Version="4.17.0" />
  </ItemGroup>
</Project>
```

### 1.4 `.csproj` de cada proyecto

**`src/MiseEnPlace.Domain/MiseEnPlace.Domain.csproj`** — sin referencias.
```xml
<Project Sdk="Microsoft.NET.Sdk">
  <ItemGroup>
    <InternalsVisibleTo Include="MiseEnPlace.UnitTests" />
  </ItemGroup>
</Project>
```

**`src/MiseEnPlace.Application/MiseEnPlace.Application.csproj`**
```xml
<Project Sdk="Microsoft.NET.Sdk">
  <ItemGroup>
    <ProjectReference Include="..\MiseEnPlace.Domain\MiseEnPlace.Domain.csproj" />
  </ItemGroup>
  <ItemGroup>
    <PackageReference Include="MediatR" />
    <PackageReference Include="FluentValidation" />
    <PackageReference Include="FluentValidation.DependencyInjectionExtensions" />
    <PackageReference Include="Microsoft.Extensions.Logging.Abstractions" />
  </ItemGroup>
</Project>
```

**`src/MiseEnPlace.Infrastructure/MiseEnPlace.Infrastructure.csproj`**
```xml
<Project Sdk="Microsoft.NET.Sdk">
  <ItemGroup>
    <FrameworkReference Include="Microsoft.AspNetCore.App" />   <!-- SignalR (IHubContext), BackgroundService, JWT -->
  </ItemGroup>
  <ItemGroup>
    <ProjectReference Include="..\MiseEnPlace.Application\MiseEnPlace.Application.csproj" />
  </ItemGroup>
  <ItemGroup>
    <PackageReference Include="Microsoft.EntityFrameworkCore" />
    <PackageReference Include="Microsoft.EntityFrameworkCore.Design" PrivateAssets="all" />
    <PackageReference Include="Npgsql.EntityFrameworkCore.PostgreSQL" />
    <PackageReference Include="Microsoft.Extensions.Diagnostics.HealthChecks.EntityFrameworkCore" />
    <PackageReference Include="Microsoft.AspNetCore.Authentication.JwtBearer" />
  </ItemGroup>
</Project>
```

**`src/MiseEnPlace.Presentation/MiseEnPlace.Presentation.csproj`**
```xml
<Project Sdk="Microsoft.NET.Sdk.Web">
  <PropertyGroup>
    <GenerateDocumentationFile>true</GenerateDocumentationFile>
    <NoWarn>$(NoWarn);CS1591</NoWarn>
    <UserSecretsId>miseenplace-presentation</UserSecretsId>
  </PropertyGroup>
  <ItemGroup>
    <ProjectReference Include="..\MiseEnPlace.Application\MiseEnPlace.Application.csproj" />
    <ProjectReference Include="..\MiseEnPlace.Infrastructure\MiseEnPlace.Infrastructure.csproj" />
  </ItemGroup>
  <ItemGroup>
    <PackageReference Include="Microsoft.AspNetCore.OpenApi" />
    <PackageReference Include="Swashbuckle.AspNetCore.SwaggerUI" />
    <PackageReference Include="Microsoft.EntityFrameworkCore.Design" PrivateAssets="all" />
  </ItemGroup>
</Project>
```
`Program.cs` termina con `public partial class Program;` para `WebApplicationFactory<Program>`.

**`tests/MiseEnPlace.UnitTests/MiseEnPlace.UnitTests.csproj`**
```xml
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <IsPackable>false</IsPackable>
    <CollectCoverage>true</CollectCoverage>
    <Include>[MiseEnPlace.Domain]*</Include>
    <Threshold>90</Threshold>
    <ThresholdType>line</ThresholdType>
    <CoverletOutputFormat>cobertura</CoverletOutputFormat>
  </PropertyGroup>
  <ItemGroup>
    <ProjectReference Include="..\..\src\MiseEnPlace.Domain\MiseEnPlace.Domain.csproj" />
    <ProjectReference Include="..\..\src\MiseEnPlace.Application\MiseEnPlace.Application.csproj" />
    <ProjectReference Include="..\..\src\MiseEnPlace.Presentation\MiseEnPlace.Presentation.csproj" />  <!-- solo para ProblemDetailsMappingTests y ArchitectureRulesTests -->
  </ItemGroup>
  <ItemGroup>
    <PackageReference Include="Microsoft.NET.Test.Sdk" />
    <PackageReference Include="xunit" />
    <PackageReference Include="xunit.runner.visualstudio" PrivateAssets="all" />
    <PackageReference Include="FluentAssertions" />
    <PackageReference Include="Microsoft.Extensions.TimeProvider.Testing" />
    <PackageReference Include="coverlet.msbuild" PrivateAssets="all" />
  </ItemGroup>
</Project>
```

**`tests/MiseEnPlace.IntegrationTests/MiseEnPlace.IntegrationTests.csproj`**
```xml
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup><IsPackable>false</IsPackable></PropertyGroup>
  <ItemGroup>
    <ProjectReference Include="..\..\src\MiseEnPlace.Presentation\MiseEnPlace.Presentation.csproj" />
  </ItemGroup>
  <ItemGroup>
    <PackageReference Include="Microsoft.NET.Test.Sdk" />
    <PackageReference Include="xunit" />
    <PackageReference Include="xunit.runner.visualstudio" PrivateAssets="all" />
    <PackageReference Include="FluentAssertions" />
    <PackageReference Include="Microsoft.AspNetCore.Mvc.Testing" />
    <PackageReference Include="Microsoft.AspNetCore.SignalR.Client" />
    <PackageReference Include="Testcontainers.PostgreSql" />
  </ItemGroup>
</Project>
```

---

## 2. Dominio (`MiseEnPlace.Domain`)

### 2.1 Tipos base

```csharp
public abstract class Entity
{
    public Guid Id { get; protected init; } = Guid.CreateVersion7();
}

public interface IAggregateRoot;

public abstract class DomainException(string code, string message) : Exception(message)
{
    public string Code { get; } = code;                                     // slug del ProblemDetails.type
    public virtual IReadOnlyDictionary<string, object?> Extensions => new Dictionary<string, object?>();
}

public sealed class DomainValidationException(string field, string message)
    : DomainException("domain-validation", message)
{
    public string Field { get; } = field;
    public override IReadOnlyDictionary<string, object?> Extensions => new Dictionary<string, object?> { ["field"] = Field };
}
```

`Guard` (estático) lanza `DomainValidationException`: `AgainstNullOrWhiteSpace(value, field, maxLength)`, `AgainstOutOfRange(int|decimal value, min, max, field)`, `AgainstNonUtc(DateTimeOffset value, field)` (exige `Offset == TimeSpan.Zero`), `AgainstUndefinedEnum<TEnum>(value, field)`.

**`DomainLimits`** (constantes públicas, compartidas por FluentValidation y Domain):

| Constante | Valor |
|---|---|
| `RecipeNameMaxLength` | 120 (mínimo 3) |
| `RecipeDescriptionMaxLength` | 1000 |
| `ServingsMin` / `ServingsMax` | 1 / 50 |
| `MaxStepsPerRecipe` | 200 |
| `MaxDependenciesPerRecipe` | 500 |
| `StepCodePattern` | `^[A-Z0-9][A-Z0-9_-]{0,15}$` |
| `StepNameMaxLength` | 120 |
| `StepInstructionsMaxLength` | 2000 |
| `StepDurationMinSeconds` / `Max` | 1 / 86 400 |
| `HoldingWindowMinSeconds` / `Max` | 0 / 7 200 |
| `TemperatureMinCelsius` / `Max` | −40,0 / 400,0 |
| `PlateDiameterMinMm` / `Max` | 150 / 400 |
| `BlueprintNotesMaxLength` | 500 |
| `MaxPlatingElements` | 100 |
| `ElementLabelMaxLength` | 60 |
| `CoordinateMinMm` / `Max` | −200,0 / 200,0 |
| `LayerMin` / `LayerMax` | 0 / 20 |
| `WeightGramsMin` / `Max` | 0,1 / 2000,0 |
| `FootprintMinMm` / `Max` | 2,0 / 200,0 |
| `RotationMinDegrees` / `Max` | 0 / 359 |
| `MaxServeHorizonDays` | 7 |

**Enums** (persistidos como `string`):

```csharp
public enum KitchenStation { Hot, Cold, Sauce, Pastry, Pass }
public enum PlateShape { Round, Square }
public enum ElementShape { Dot, Circle, Quenelle, Swoosh }
public enum PlatingTool { Spoon, Tweezers, SqueezeBottle, RingMold, OffsetSpatula, Brush, Hand }
public enum KitchenSessionStatus { Planned, Running, Completed, Cancelled }
public enum ScheduledStepStatus { Pending, InProgress, Done }
public enum KitchenAlertType { StepUpcoming, StepDue, CriticalStepDelayed, HoldingWindowExceeded }
```

### 2.2 `Recipe` (agregado raíz)

| Propiedad | Tipo | Reglas |
|---|---|---|
| `Id` | `Guid` | v7 |
| `OwnerId` | `Guid` | ≠ `Guid.Empty`; inmutable |
| `Name` | `string` | 3..120, *trim* |
| `Description` | `string?` | ≤ 1000 |
| `Servings` | `int` | 1..50 |
| `CreatedAtUtc` | `DateTimeOffset` | UTC |
| `UpdatedAtUtc` | `DateTimeOffset` | UTC; se actualiza en cada mutación |
| `Steps` | `IReadOnlyCollection<CookingStep>` | backing field `_steps`; ≤ 200 |
| `Dependencies` | `IReadOnlyCollection<StepDependency>` | backing field `_dependencies`; ≤ 500 |
| `Blueprint` | `PlatingBlueprint?` | 0..1 |

Token de concurrencia: propiedad *shadow* `xmin` (`uint`) configurada en Infrastructure; el dominio no la conoce.

**Métodos** (todos reciben `DateTimeOffset nowUtc` cuando mutan):

| Método | Invariantes / efectos | Excepción |
|---|---|---|
| `static Recipe Create(Guid ownerId, string name, string? description, int servings, DateTimeOffset nowUtc)` | Valida con `Guard`. | `DomainValidationException` |
| `void UpdateDetails(string name, string? description, int servings, DateTimeOffset nowUtc)` | Ídem. | `DomainValidationException` |
| `CookingStep AddStep(CookingStepDefinition definition, DateTimeOffset nowUtc)` | `Code` único en la receta (ordinal, ya normalizado a mayúsculas); `Steps.Count < 200`. | `DuplicateStepCodeException` (409), `RecipeLimitExceededException` (422) |
| `CookingStep UpdateStep(Guid stepId, CookingStepDefinition definition, DateTimeOffset nowUtc)` | El paso existe; si cambia `Code`, sigue siendo único. | `UnknownStepReferenceException` (422), `DuplicateStepCodeException` (409) |
| `void RemoveStep(Guid stepId, DateTimeOffset nowUtc)` | El paso existe; ningún `PlatingElement.SourceStepId` lo referencia. Elimina en cascada las dependencias que lo involucran. | `UnknownStepReferenceException`, `StepReferencedByPlatingElementException` (409) |
| `StepDependency AddDependency(Guid predecessorStepId, Guid successorStepId, DateTimeOffset nowUtc)` | Ambos pasos existen; `pred ≠ succ`; la arista no existe; `Dependencies.Count < 500`; **no crea ciclo** (`DagValidator.FindPathOrNull(successor → predecessor)`; si hay camino, se lanza con el ciclo canónico, §3.2). | `UnknownStepReferenceException`, `SelfDependencyException` (422), `DuplicateDependencyException` (409), `RecipeLimitExceededException`, `DependencyCycleException` (422) |
| `void RemoveDependency(Guid dependencyId, DateTimeOffset nowUtc)` | Existe. | `UnknownStepReferenceException` |
| `PlatingBlueprint UpsertBlueprint(PlateShape shape, int plateDiameterMm, string? notes, IReadOnlyList<PlatingElementDefinition> elements, DateTimeOffset nowUtc)` | Reemplaza el blueprint completo. Cada `SourceStepId` pertenece a la receta; ≤ 100 elementos; cada elemento dentro del plato (§2.6). | `UnknownStepReferenceException`, `RecipeLimitExceededException`, `ElementOutsidePlateException` (422) |
| `ScheduleResult BuildSchedule(DateTimeOffset targetServeTimeUtc)` | Delegación a `CriticalPathScheduler.Compute(Steps, Dependencies, target)`. | `EmptyRecipeGraphException` (422) |

`CookingStepDefinition` es un `record` de entrada al dominio: `(string Code, string Name, KitchenStation Station, int DurationSeconds, int HoldingWindowSeconds, decimal? TargetTemperatureCelsius, string? Instructions)`.

### 2.3 `CookingStep` (entidad del agregado `Recipe`)

| Propiedad | Tipo | Reglas |
|---|---|---|
| `Id` | `Guid` | v7 |
| `RecipeId` | `Guid` | FK |
| `Code` | `string` | `^[A-Z0-9][A-Z0-9_-]{0,15}$`; se normaliza con `ToUpperInvariant()` antes de validar |
| `Name` | `string` | 1..120 |
| `Station` | `KitchenStation` | enum definido |
| `DurationSeconds` | `int` | 1..86 400 |
| `HoldingWindowSeconds` | `int` | 0..7 200 (0 = debe consumirse inmediatamente) |
| `TargetTemperatureCelsius` | `decimal?` | −40,0..400,0; 1 decimal |
| `Instructions` | `string?` | ≤ 2000 |

Constructor y `Apply(CookingStepDefinition)` son `internal`: solo `Recipe` crea y modifica pasos.

### 2.4 `StepDependency` (entidad del agregado `Recipe`)

| Propiedad | Tipo | Reglas |
|---|---|---|
| `Id` | `Guid` | v7 (necesario para `DELETE …/dependencies/{dependencyId}`) |
| `RecipeId` | `Guid` | FK |
| `PredecessorStepId` | `Guid` | ≠ `SuccessorStepId` |
| `SuccessorStepId` | `Guid` | |

Unicidad `(RecipeId, PredecessorStepId, SuccessorStepId)`.

### 2.5 `PlatingBlueprint` (entidad 1:1 del agregado `Recipe`)

| Propiedad | Tipo | Reglas |
|---|---|---|
| `Id` | `Guid` | v7 |
| `RecipeId` | `Guid` | único |
| `PlateShape` | `PlateShape` | |
| `PlateDiameterMm` | `int` | 150..400 (para `Square`, es el lado) |
| `Notes` | `string?` | ≤ 500 |
| `UpdatedAtUtc` | `DateTimeOffset` | |
| `Elements` | `IReadOnlyCollection<PlatingElement>` | ≤ 100; se exponen ordenados por `(Layer, SortOrder)` |

**Sistema de coordenadas:** origen `(0, 0)` en el **centro del plato**, unidades en milímetros, eje X positivo hacia la derecha del comensal y eje Y positivo hacia el lado opuesto al comensal (las "12 en punto"). `Layer` (Z) mayor = más arriba en el montaje.

### 2.6 `PlatingElement` y `PlatePosition`

```csharp
public readonly record struct PlatePosition(decimal XMm, decimal YMm);   // owned type
```

| Propiedad | Tipo | Reglas |
|---|---|---|
| `Id` | `Guid` | v7 |
| `BlueprintId` | `Guid` | FK |
| `SourceStepId` | `Guid` | paso de la misma receta que produce el componente |
| `Label` | `string` | 1..60 |
| `Position` | `PlatePosition` | X e Y en −200,0..200,0 |
| `Layer` | `int` | 0..20 |
| `WeightGrams` | `decimal` | 0,1..2000,0 |
| `FootprintMm` | `decimal` | 2,0..200,0 (diámetro del área ocupada) |
| `Shape` | `ElementShape` | |
| `RotationDegrees` | `int` | 0..359 |
| `Tool` | `PlatingTool` | |
| `SortOrder` | `int` | índice de inserción (0..n−1) |

**Regla geométrica (`ElementOutsidePlateException`, 422)**, con `r = FootprintMm / 2` y `R = PlateDiameterMm / 2`:

- `Round`: `sqrt(X² + Y²) + r ≤ R`
- `Square`: `|X| + r ≤ R` **y** `|Y| + r ≤ R`

Se evalúa con `decimal` (la raíz se calcula comparando cuadrados: `(X² + Y²) ≤ (R − r)²` con `R − r ≥ 0`). Extensión del error: `{ "label": "...", "xMm": ..., "yMm": ..., "footprintMm": ..., "plateDiameterMm": ... }`.

`PlatingElementDefinition` es un `record`: `(Guid SourceStepId, string Label, decimal XMm, decimal YMm, int Layer, decimal WeightGrams, decimal FootprintMm, ElementShape Shape, int RotationDegrees, PlatingTool Tool)`.

### 2.7 `KitchenSession` (agregado raíz)

| Propiedad | Tipo | Reglas |
|---|---|---|
| `Id` | `Guid` | v7 |
| `OwnerId` | `Guid` | |
| `RecipeId` | `Guid` | referencia por Id, **sin FK** (ADR-001, R5) |
| `RecipeName` | `string` | snapshot |
| `Status` | `KitchenSessionStatus` | ver máquina de estados |
| `TargetServeTimeUtc` | `DateTimeOffset` | T |
| `PlanStartUtc` | `DateTimeOffset` | T0 = T − Makespan |
| `MakespanSeconds` | `int` | L |
| `CreatedAtUtc` | `DateTimeOffset` | |
| `StartedAtUtc` | `DateTimeOffset?` | |
| `CompletedAtUtc` | `DateTimeOffset?` | |
| `CancelledAtUtc` | `DateTimeOffset?` | |
| `Steps` | `IReadOnlyCollection<ScheduledStep>` | snapshot del schedule; backing field `_steps` |

**`ScheduledStep`** (entidad del agregado `KitchenSession`):

| Propiedad | Tipo |
|---|---|
| `Id` (v7), `SessionId` | `Guid` |
| `StepId` | `Guid` (Id del `CookingStep` original) |
| `Code`, `Name` | `string` |
| `Station` | `KitchenStation` |
| `DurationSeconds`, `HoldingWindowSeconds`, `StartOffsetSeconds` | `int` |
| `PlannedStartUtc`, `PlannedEndUtc` | `DateTimeOffset` |
| `IsCritical` | `bool` |
| `PredecessorStepIds` | `List<Guid>` (columna `uuid[]`) |
| `Status` | `ScheduledStepStatus` |
| `ActualStartUtc`, `ActualEndUtc` | `DateTimeOffset?` |
| `UpcomingNotifiedAtUtc`, `DueNotifiedAtUtc`, `DelayNotifiedAtUtc`, `HoldingExceededNotifiedAtUtc` | `DateTimeOffset?` |

**Máquina de estados**

```
             Start()                 (último paso Done)
 Planned ───────────────► Running ───────────────────────► Completed
    │                        │
    │ Cancel()               │ Cancel()
    └──────────► Cancelled ◄─┘
```

| Método | Precondiciones | Efecto | Excepción |
|---|---|---|---|
| `static KitchenSession Create(Recipe recipe, DateTimeOffset targetServeTimeUtc, DateTimeOffset nowUtc)` | `target` UTC; `target ≤ now + 7 días`; `schedule.IsFeasible`; `schedule.PlanStartUtc ≥ nowUtc` | Calcula `recipe.BuildSchedule(target)` y copia el snapshot | `DomainValidationException`, `EmptyRecipeGraphException`, `ThermalWindowViolationException` (422), `TargetServeTimeTooSoonException` (422, extensión `earliestFeasibleServeTimeUtc = now + L`) |
| `void Start(DateTimeOffset nowUtc)` | `Status == Planned` | `Running`, `StartedAtUtc = now` | `InvalidSessionStateException` (409) |
| `StepStartResult StartStep(Guid stepId, DateTimeOffset nowUtc)` | `Running`; el paso existe y está `Pending`; **todos** sus predecesores están `Done` | `InProgress`, `ActualStartUtc = now`; si `DueNotifiedAtUtc` es null lo marca (no tiene sentido avisar algo ya iniciado) | `InvalidSessionStateException`, `UnknownStepReferenceException`, `InvalidStepStateException` (409), `StepNotReadyException` (409, extensión `pendingPredecessors`: códigos) |
| `StepCompletionResult CompleteStep(Guid stepId, DateTimeOffset nowUtc)` | `Running`; el paso está `InProgress` | `Done`, `ActualEndUtc = now`; calcula los sucesores desbloqueados; si todos están `Done` → `Completed`, `CompletedAtUtc = now` | `InvalidSessionStateException`, `UnknownStepReferenceException`, `InvalidStepStateException` |
| `void Cancel(DateTimeOffset nowUtc)` | `Planned` o `Running` | `Cancelled`, `CancelledAtUtc = now` | `InvalidSessionStateException` |
| `IReadOnlyList<KitchenAlert> CollectDueAlerts(DateTimeOffset nowUtc, KitchenAlertSettings settings)` | `Running` (si no, devuelve lista vacía) | Ver §4; marca las columnas `*NotifiedAtUtc` | — |

```csharp
public sealed record StepStartResult(ScheduledStep Step, int DeviationSeconds);           // ActualStart − PlannedStart
public sealed record StepCompletionResult(ScheduledStep Step, IReadOnlyList<ScheduledStep> UnblockedSteps,
                                          bool SessionCompleted, int? ServeDeviationSeconds); // CompletedAt − Target, si completó
public sealed record KitchenAlertSettings(int UpcomingLeadSeconds, int DelayToleranceSeconds);
public sealed record KitchenAlert(KitchenAlertType Type, Guid StepId, string StepCode, string StepName,
                                  KitchenStation Station, DateTimeOffset PlannedStartUtc, int Seconds,
                                  IReadOnlyList<string> RelatedStepCodes);
```

Semántica de `KitchenAlert.Seconds` según el tipo: `StepUpcoming` → segundos que faltan para el inicio; `StepDue` → 0; `CriticalStepDelayed` → segundos de retraso; `HoldingWindowExceeded` → segundos de exceso sobre la ventana. `RelatedStepCodes`: `StepDue` → predecesores no terminados (`blockedBy`); `HoldingWindowExceeded` → consumidores pendientes; en los demás tipos, lista vacía.

### 2.8 Catálogo de excepciones

| Excepción | Capa | `Code` (slug del `type`) | HTTP | Extensiones |
|---|---|---|---|---|
| `DomainValidationException` | Domain | `domain-validation` | 422 | `field` |
| `DuplicateStepCodeException` | Domain | `duplicate-step-code` | 409 | `code` |
| `UnknownStepReferenceException` | Domain | `unknown-step-reference` | 422 | `stepId` |
| `SelfDependencyException` | Domain | `self-dependency` | 422 | `stepId` |
| `DuplicateDependencyException` | Domain | `duplicate-dependency` | 409 | `predecessorStepId`, `successorStepId` |
| `DependencyCycleException` | Domain | `dependency-cycle` | 422 | `cycle` (códigos, camino cerrado canónico) |
| `RecipeLimitExceededException` | Domain | `recipe-limit-exceeded` | 422 | `limit`, `maxAllowed` |
| `StepReferencedByPlatingElementException` | Domain | `step-referenced-by-plating` | 409 | `stepId`, `elementLabels` |
| `ElementOutsidePlateException` | Domain | `element-outside-plate` | 422 | `label`, `xMm`, `yMm`, `footprintMm`, `plateDiameterMm` |
| `EmptyRecipeGraphException` | Domain | `empty-recipe-graph` | 422 | — |
| `ThermalWindowViolationException` | Domain | `thermal-window-violation` | 422 | `violations` (lista de `ThermalViolationDto`) |
| `TargetServeTimeTooSoonException` | Domain | `target-serve-time-too-soon` | 422 | `earliestFeasibleServeTimeUtc` |
| `InvalidSessionStateException` | Domain | `invalid-session-state` | 409 | `currentStatus`, `attemptedAction` |
| `InvalidStepStateException` | Domain | `invalid-step-state` | 409 | `stepCode`, `currentStatus`, `attemptedAction` |
| `StepNotReadyException` | Domain | `step-not-ready` | 409 | `stepCode`, `pendingPredecessors` |
| `NotFoundException` | Application | `resource-not-found` | 404 | `resource` |
| `RecipeHasActiveSessionsException` | Application | `recipe-has-active-sessions` | 409 | `activeSessionIds` |
| `ConcurrencyConflictException` | Application | `concurrency-conflict` | 409 | — |
| `ValidationException` (FluentValidation) | Application | `validation-failed` | 400 | `errors` |

---

## 3. Algoritmo: validación de DAG y Ruta Crítica inversa

### 3.1 Modelo formal

- `G = (V, E)`: `V` = pasos, `E` = dependencias `u → v`.
- `d(v)` = `DurationSeconds` (> 0); `h(v)` = `HoldingWindowSeconds` (≥ 0).
- `pred(v)`, `succ(v)`: conjuntos de predecesores y sucesores.
- **Fuentes**: `pred(v) = ∅`. **Sumideros**: `succ(v) = ∅`. Todo sumidero debe estar listo en `T` (se entrega al pase).
- Todos los tiempos internos son **relativos a T0** (enteros en segundos); los absolutos se derivan al final.

### 3.2 Detección de ciclos

**(a) Al agregar una arista** `u → v` (`Recipe.AddDependency`) — O(V + E):

```
function FindPathOrNull(from = v, to = u):
    BFS desde v siguiendo succ(·); visitando vecinos ordenados por Code (ordinal)
    registrar parent[x] para reconstruir
    si se alcanza u: devolver el camino [v, …, u]
    si no: devolver null

if u == v: throw SelfDependencyException
path = FindPathOrNull(v, u)
if path != null:
    cycle = [u] + path              // u → v → … → u (camino cerrado)
    throw DependencyCycleException(Canonicalize(cycle))
```

**(b) Validación completa** (`DagValidator.EnsureAcyclic`, ejecutada por el scheduler como defensa en profundidad sobre datos cargados de la DB) — Kahn, O(V + E):

```
indeg[v] = |pred(v)| para todo v
ready = SortedSet por Code de { v | indeg[v] == 0 }
order = []
while ready no vacío:
    x = ready.Min; ready.Remove(x); order.Add(x)
    for s in succ(x): indeg[s]--; if indeg[s] == 0: ready.Add(s)
if |order| < |V|:
    R = V \ order                                   // cada nodo de R tiene ≥ 1 predecesor en R
    x = el nodo de R con menor Code
    caminar hacia atrás: x ← predecesor en R con menor Code, hasta repetir un nodo y
    ciclo = tramo desde la primera aparición de y hasta su repetición, invertido (sentido de las aristas)
    throw DependencyCycleException(Canonicalize(ciclo))
return order                                         // orden topológico determinístico
```

**`Canonicalize(cycle)`**: dado el camino cerrado `[c0, c1, …, ck = c0]`, se toma la rotación que empieza en el nodo de menor `Code` y se repite el primero al final. Ejemplo: `[Z, X, Y, Z] → [X, Y, Z, X]`. Garantiza mensajes y tests estables.

### 3.3 Planificación inversa ALAP con Ruta Crítica

```
input: steps, deps, T (UTC)
if steps vacío: throw EmptyRecipeGraphException
topo = DagValidator.EnsureAcyclic(steps, deps)

// Pasada hacia adelante (ES/EF): ¿cuánto dura como mínimo?
for v in topo:
    ES[v] = max({ EF[p] | p ∈ pred(v) } ∪ {0})
    EF[v] = ES[v] + d(v)
L = max(EF[v])                                       // Makespan
T0 = T − L segundos

// Pasada hacia atrás (LS/LF): lo más tarde posible sin atrasar T
for v in reverse(topo):
    LF[v] = (succ(v) == ∅) ? L : min({ LS[s] | s ∈ succ(v) })
    LS[v] = LF[v] − d(v)

for v in V:
    StartOffset[v]      = LS[v]
    EndOffset[v]        = LF[v]
    Slack[v]            = LS[v] − ES[v]                   // ≥ 0 siempre
    IsCritical[v]       = (Slack[v] == 0)
    SecondsBeforeServe[v] = L − LS[v]
    PlannedStartUtc[v]  = T0 + LS[v]
    PlannedEndUtc[v]    = T0 + LF[v]
```

**Por qué ALAP y no ASAP:** con ASAP (arrancar todo en `ES`), las ramas cortas terminan antes y sus salidas **esperan** perdiendo temperatura. ALAP hace que cada rama termine exactamente cuando la consume su sucesor: en un nodo de unión todas las ramas convergen en el mismo segundo.

### 3.4 Verificación de ventanas térmicas

En ALAP, la salida de `v` está lista en `LF[v] = min LS(succ)`, pero un sucesor `s` con `LS[s]` mayor la consumirá más tarde (bifurcación o *fan-out*).

```
violations = []
for each edge (v → s) in E, ordenado por (Code(v), Code(s)):
    wait = LS[s] − LF[v]                 // ≥ 0 por construcción
    if wait > h(v):                      // estricto: wait == h(v) es aceptable
        violations.Add(ThermalViolation(v, s, wait, h(v), excess = wait − h(v)))
IsFeasible = violations vacío
```

Los sumideros no generan esperas (terminan en `L`, que es `T`). Una violación **no se corrige corriendo el paso**: si `v` alimenta a dos consumidores separados por más de `h(v)`, ningún horario único de `v` es válido. La solución de negocio es dividir el paso en dos tandas (dos `CookingStep`), lo que el `detail` del error sugiere.

### 3.5 Camino crítico (lista ordenada)

```
c = fuente crítica (Slack == 0) con menor Code
path = [c]
while succ(c) ≠ ∅:
    c = sucesor s de c con Slack[s] == 0 y ES[s] == EF[c], con menor Code
    path.Add(c)
return path   // termina en un sumidero con EF == L
```

`ScheduleResult`:

```csharp
public sealed record ScheduleResult(
    DateTimeOffset TargetServeTimeUtc, DateTimeOffset PlanStartUtc, int MakespanSeconds,
    IReadOnlyList<StepSchedule> Steps,          // ordenados por (StartOffsetSeconds, Code)
    IReadOnlyList<Guid> CriticalPath,
    IReadOnlyList<ThermalViolation> Violations)
{
    public bool IsFeasible => Violations.Count == 0;
}

public sealed record StepSchedule(
    Guid StepId, string Code, string Name, KitchenStation Station,
    int DurationSeconds, int HoldingWindowSeconds,
    int EarliestStartOffsetSeconds, int StartOffsetSeconds, int EndOffsetSeconds,
    int SlackSeconds, int SecondsBeforeServe, bool IsCritical,
    DateTimeOffset PlannedStartUtc, DateTimeOffset PlannedEndUtc,
    IReadOnlyList<Guid> PredecessorStepIds);

public sealed record ThermalViolation(
    Guid StepId, string StepCode, Guid ConsumerStepId, string ConsumerStepCode,
    int WaitSeconds, int HoldingWindowSeconds, int ExcessSeconds);
```

Complejidad total: O(V log V + E). Con los límites (200 / 500) el cálculo es inferior a 1 ms; **no** se cachea.

### 3.6 Casos dorados (especificación ejecutable)

**Caso A — "Lomo, puré y demi-glace"** (feasible). `T = 2026-12-10T21:00:00Z`.

| Code | Nombre | Estación | d (s) | h (s) | Predecesores |
|---|---|---|---|---|---|
| S1 | Reducir demi-glace | Sauce | 1800 | 900 | — |
| S2 | Hervir papas | Hot | 1200 | 600 | — |
| S3 | Montar puré con manteca | Hot | 300 | 300 | S2 |
| S4 | Sellar lomo | Hot | 240 | 120 | — |
| S5 | Terminar lomo en horno | Hot | 480 | 60 | S4 |
| S6 | Reposar lomo | Pass | 300 | 120 | S5 |
| S7 | Emplatar | Pass | 120 | 60 | S1, S3, S6 |

Resultado esperado (`L = 1920`, `T0 = 20:28:00Z`):

| Code | ES | StartOffset (LS) | EndOffset (LF) | Slack | Crítico | SecondsBeforeServe | PlannedStartUtc | PlannedEndUtc |
|---|---|---|---|---|---|---|---|---|
| S1 | 0 | 0 | 1800 | 0 | ✔ | 1920 | 20:28:00 | 20:58:00 |
| S2 | 0 | 300 | 1500 | 300 | | 1620 | 20:33:00 | 20:53:00 |
| S4 | 0 | 780 | 1020 | 780 | | 1140 | 20:41:00 | 20:45:00 |
| S5 | 240 | 1020 | 1500 | 780 | | 900 | 20:45:00 | 20:53:00 |
| S3 | 1200 | 1500 | 1800 | 300 | | 420 | 20:53:00 | 20:58:00 |
| S6 | 720 | 1500 | 1800 | 780 | | 420 | 20:53:00 | 20:58:00 |
| S7 | 1800 | 1800 | 1920 | 0 | ✔ | 120 | 20:58:00 | 21:00:00 |

`CriticalPath = [S1, S7]` · `Violations = []` · `IsFeasible = true`. Orden de `Steps`: S1, S2, S4, S5, S3, S6, S7 (por `StartOffset` y después `Code`).

**Caso B — bifurcación con violación térmica.** `T = 2026-12-10T21:00:00Z`.

| Code | Nombre | Estación | d (s) | h (s) | Predecesores |
|---|---|---|---|---|---|
| P | Base de salsa | Sauce | 600 | **30** | — |
| Q | Glasear | Hot | 60 | 60 | P |
| R | Emplatar | Pass | 120 | 60 | P, Q |

`L = 780`, `T0 = 20:47:00Z`. ES: P 0, Q 600, R 660. LS: R 660, Q 600, P 0 (LF[P] = min(600, 660) = 600). Todos con Slack 0 → `CriticalPath = [P, Q, R]`.
Aristas: P→Q espera 0; Q→R espera 0; **P→R espera 660 − 600 = 60 > 30** → `Violations = [{ StepCode: "P", ConsumerStepCode: "R", WaitSeconds: 60, HoldingWindowSeconds: 30, ExcessSeconds: 30 }]`, `IsFeasible = false`.
Variante B' con `h(P) = 60`: `wait == h` → `IsFeasible = true` (prueba del límite inclusivo).

**Caso C — ciclo.** Pasos X, Y, Z; se agregan X→Y, Y→Z y luego **Z→X** → `DependencyCycleException` con `cycle = ["X", "Y", "Z", "X"]`.

**Caso D — autodependencia.** `AddDependency(S1, S1)` → `SelfDependencyException`.

**Caso E — un solo paso.** d = 90 → `L = 90`, `StartOffset = 0`, crítico, `T0 = T − 90 s`.

**Caso F — sumideros independientes.** A (d = 100) y B (d = 300) sin aristas → `L = 300`; A: ES 0, LS 200, Slack 200; B: crítico. Ambos terminan en T.

---

## 4. Alertas del Modo Pase (`KitchenSession.CollectDueAlerts`)

Parámetros (`KitchenPassOptions`, sección `KitchenPass`): `UpcomingLeadSeconds = 60`, `DelayToleranceSeconds = 30`, `TickIntervalMilliseconds = 1000`.

```
if Status != Running: return []
alerts = []
for s in Steps ordenados por (PlannedStartUtc, Code):
    if s.Status == Pending:
        if s.UpcomingNotifiedAtUtc == null
           and now ≥ s.PlannedStartUtc − lead and now < s.PlannedStartUtc:
            alerts += StepUpcoming(Seconds = ceil(PlannedStart − now)); s.UpcomingNotifiedAtUtc = now
        if s.DueNotifiedAtUtc == null and now ≥ s.PlannedStartUtc:
            blockedBy = códigos de predecesores con Status != Done (ordenados)
            alerts += StepDue(RelatedStepCodes = blockedBy); s.DueNotifiedAtUtc = now
            s.UpcomingNotifiedAtUtc ??= now          // no avisar "próximo" algo ya vencido
        if s.IsCritical and s.DelayNotifiedAtUtc == null
           and now ≥ s.PlannedStartUtc + tolerance:
            alerts += CriticalStepDelayed(Seconds = floor(now − PlannedStart)); s.DelayNotifiedAtUtc = now
    if s.Status == Done and s.HoldingExceededNotifiedAtUtc == null:
        pending = pasos cuyo PredecessorStepIds contiene s.StepId y Status == Pending (códigos ordenados)
        elapsed = floor(now − s.ActualEndUtc)
        if pending no vacío and elapsed > s.HoldingWindowSeconds:
            alerts += HoldingWindowExceeded(Seconds = elapsed − h, RelatedStepCodes = pending)
            s.HoldingExceededNotifiedAtUtc = now
return alerts
```

Propiedad garantizada (testeada): **cada alerta se emite como máximo una vez por paso y tipo**, aunque `CollectDueAlerts` se invoque N veces con el mismo `now` o con valores crecientes.

`CriticalStepDelayedEvent.ProjectedServeTimeUtc = TargetServeTimeUtc + DelaySeconds` (supuesto conservador: un paso crítico que se atrasa atrasa el despacho en la misma medida).

---

## 5. Aplicación (`MiseEnPlace.Application`)

### 5.1 Puertos

```csharp
public interface ICurrentUser { Guid ChefId { get; } }       // lanza UnauthorizedAccessException si no hay usuario

public interface IUnitOfWork { Task SaveChangesAsync(CancellationToken ct); }   // traduce DbUpdateConcurrencyException → ConcurrencyConflictException

public interface IRecipeRepository
{
    Task<Recipe?> GetForOwnerAsync(Guid recipeId, Guid ownerId, bool asTracking, CancellationToken ct); // incluye Steps, Dependencies, Blueprint.Elements
    Task<(IReadOnlyList<Recipe> Items, int TotalCount)> ListForOwnerAsync(Guid ownerId, int page, int pageSize, CancellationToken ct); // sin grafo, orden CreatedAtUtc desc
    void Add(Recipe recipe);
    void Remove(Recipe recipe);
}

public interface IKitchenSessionRepository
{
    Task<KitchenSession?> GetForOwnerAsync(Guid sessionId, Guid ownerId, bool asTracking, CancellationToken ct);
    Task<IReadOnlyList<Guid>> ListActiveIdsForRecipeAsync(Guid recipeId, Guid ownerId, CancellationToken ct); // Planned | Running
    Task<IReadOnlyList<KitchenSession>> ListRunningAsync(CancellationToken ct);  // sin filtro de dueño: SOLO para el ticker (proceso interno)
    void Add(KitchenSession session);
}

public interface IKitchenPassNotifier
{
    Task SessionStartedAsync(SessionStartedEvent e, CancellationToken ct);
    Task StepUpcomingAsync(StepUpcomingEvent e, CancellationToken ct);
    Task StepDueAsync(StepDueEvent e, CancellationToken ct);
    Task StepStartedAsync(StepStartedEvent e, CancellationToken ct);
    Task StepCompletedAsync(StepCompletedEvent e, CancellationToken ct);
    Task DependencyResolvedAsync(DependencyResolvedEvent e, CancellationToken ct);
    Task CriticalStepDelayedAsync(CriticalStepDelayedEvent e, CancellationToken ct);
    Task HoldingWindowExceededAsync(HoldingWindowExceededEvent e, CancellationToken ct);
    Task SessionCompletedAsync(SessionCompletedEvent e, CancellationToken ct);
    Task SessionCancelledAsync(SessionCancelledEvent e, CancellationToken ct);
}
```

La hora se obtiene siempre de `TimeProvider` (BCL, registrado como `TimeProvider.System`).

**Regla anti-BOLA en handlers:** todo handler de recurso de usuario obtiene el agregado con `GetForOwnerAsync(id, currentUser.ChefId, …)`; si devuelve `null` → `NotFoundException`. **No existe** un método de repositorio que lea un recurso de usuario por Id sin `ownerId` (excepto `ListRunningAsync`, de uso exclusivo del ticker).

**Regla de notificación:** los handlers de sesión llaman al notificador **después** de `SaveChangesAsync`. Si el notificador falla, se loguea en `Warning` y **no** se propaga (el estado ya es consistente; los clientes se resincronizan con `JoinSession`).

### 5.2 Pipeline de MediatR

`DependencyInjection.AddApplication(IServiceCollection, IConfiguration)`:
- `AddMediatR(cfg => { cfg.RegisterServicesFromAssembly(...); cfg.AddOpenBehavior(typeof(LoggingBehavior<,>)); cfg.AddOpenBehavior(typeof(ValidationBehavior<,>)); })`
- `AddValidatorsFromAssembly(...)`
- `Configure<KitchenPassOptions>(configuration.GetSection("KitchenPass"))`

`ValidationBehavior`: ejecuta todos los `IValidator<TRequest>`; si hay errores, lanza `FluentValidation.ValidationException`. `LoggingBehavior`: loguea nombre del request y duración en ms (nivel `Information`; `Warning` si supera 500 ms). **Nunca** loguea el payload.

### 5.3 Commands

| Command | Campos | Respuesta | Reglas del validator (400) | Errores de dominio/aplicación |
|---|---|---|---|---|
| `CreateRecipeCommand` | `Name`, `Description?`, `Servings` | `RecipeDetailDto` | Name 3..120; Description ≤ 1000; Servings 1..50 | — |
| `UpdateRecipeCommand` | `RecipeId`, `Name`, `Description?`, `Servings` | `RecipeDetailDto` | ídem + RecipeId ≠ Empty | 404, 409 concurrencia |
| `DeleteRecipeCommand` | `RecipeId` | `Unit` | RecipeId ≠ Empty | 404, 409 `recipe-has-active-sessions` |
| `AddCookingStepCommand` | `RecipeId`, `Code`, `Name`, `Station`, `DurationSeconds`, `HoldingWindowSeconds`, `TargetTemperatureCelsius?`, `Instructions?` | `CookingStepDto` | Code regex (tras `ToUpperInvariant`); Name 1..120; Station `IsInEnum`; Duration 1..86 400; Holding 0..7 200; Temp −40..400 con escala 1; Instructions ≤ 2000 | 404, 409 `duplicate-step-code`, 422 `recipe-limit-exceeded` |
| `UpdateCookingStepCommand` | `RecipeId`, `StepId` + campos de arriba | `CookingStepDto` | ídem | 404 (receta), 422 `unknown-step-reference` → **mapeado a 404** porque el paso viene en la ruta, 409 |
| `RemoveCookingStepCommand` | `RecipeId`, `StepId` | `Unit` | Ids ≠ Empty | 404, 409 `step-referenced-by-plating` |
| `AddStepDependencyCommand` | `RecipeId`, `PredecessorStepId`, `SuccessorStepId` | `StepDependencyDto` | Ids ≠ Empty | 404, 422 `unknown-step-reference`, 422 `self-dependency`, 409 `duplicate-dependency`, 422 `dependency-cycle`, 422 `recipe-limit-exceeded` |
| `RemoveStepDependencyCommand` | `RecipeId`, `DependencyId` | `Unit` | Ids ≠ Empty | 404 (receta o dependencia) |
| `UpsertPlatingBlueprintCommand` | `RecipeId`, `PlateShape`, `PlateDiameterMm`, `Notes?`, `Elements: IReadOnlyList<PlatingElementInput>` | `PlatingBlueprintDto` | Diámetro 150..400; Notes ≤ 500; Elements no nulo y ≤ 100; por elemento: Label 1..60, X/Y −200..200, Layer 0..20, Weight 0,1..2000, Footprint 2..200, Rotation 0..359, enums válidos | 404, 422 `unknown-step-reference`, 422 `element-outside-plate` |
| `CreateKitchenSessionCommand` | `RecipeId`, `TargetServeTimeUtc` | `KitchenSessionDto` | RecipeId ≠ Empty; Target con offset; Target ≤ now + 7 días | 404, 422 `empty-recipe-graph`, 422 `thermal-window-violation`, 422 `target-serve-time-too-soon` |
| `StartKitchenSessionCommand` | `SessionId` | `KitchenSessionDto` | | 404, 409 `invalid-session-state` |
| `StartSessionStepCommand` | `SessionId`, `StepId` | `ScheduledStepDto` | | 404, 409 `invalid-session-state` / `invalid-step-state` / `step-not-ready` |
| `CompleteSessionStepCommand` | `SessionId`, `StepId` | `ScheduledStepDto` | | 404, 409 `invalid-session-state` / `invalid-step-state` |
| `CancelKitchenSessionCommand` | `SessionId` | `KitchenSessionDto` | | 404, 409 `invalid-session-state` |
| `DispatchKitchenAlertsCommand` | — | `int` (alertas emitidas) | — | Interno (ticker). Sin `ICurrentUser`. Los conflictos de concurrencia por sesión se loguean y se reintentan en el próximo tick. |

`PlatingElementInput` = `(Guid SourceStepId, string Label, decimal XMm, decimal YMm, int Layer, decimal WeightGrams, decimal FootprintMm, ElementShape Shape, int RotationDegrees, PlatingTool Tool)`.

**Efectos de notificación de los handlers de sesión** (después de guardar):

| Handler | Eventos emitidos |
|---|---|
| `StartKitchenSessionCommandHandler` | `SessionStarted` |
| `StartSessionStepCommandHandler` | `StepStarted` |
| `CompleteSessionStepCommandHandler` | `StepCompleted`; un `DependencyResolved` por cada paso en `UnblockedSteps`; `SessionCompleted` si `SessionCompleted == true` |
| `CancelKitchenSessionCommandHandler` | `SessionCancelled` |
| `DispatchKitchenAlertsCommandHandler` | Uno por `KitchenAlert`: `StepUpcoming`, `StepDue`, `CriticalStepDelayed`, `HoldingWindowExceeded` |

### 5.4 Queries

| Query | Campos | Respuesta | Validator | Errores |
|---|---|---|---|---|
| `ListRecipesQuery` | `Page`, `PageSize` | `PagedResult<RecipeSummaryDto>` | Page ≥ 1; PageSize 1..50 | — |
| `GetRecipeByIdQuery` | `RecipeId` | `RecipeDetailDto` | | 404 |
| `GetRecipeScheduleQuery` | `RecipeId`, `TargetServeTimeUtc` | `ScheduleDto` (incluye violaciones: **no** lanza por infeasibilidad) | Target con offset | 404, 422 `empty-recipe-graph` |
| `GetPlatingBlueprintQuery` | `RecipeId` | `PlatingBlueprintDto` | | 404 (receta o blueprint inexistente) |
| `GetKitchenSessionQuery` | `SessionId` | `KitchenSessionDto` | | 404 |
| `GetKitchenSessionSnapshotQuery` | `SessionId`, `ChefId` | `KitchenSessionDto?` (`null` si no existe o es de otro chef) | | — (usado por el hub; el `ChefId` viene de `Context.User` porque en una invocación del hub no hay request HTTP y `ICurrentUser` no aplica) |

### 5.5 DTOs (respuesta, JSON camelCase)

```csharp
public sealed record PagedResult<T>(IReadOnlyList<T> Items, int Page, int PageSize, int TotalCount);

public sealed record RecipeSummaryDto(Guid Id, string Name, int Servings, int StepCount, bool HasBlueprint,
                                      DateTimeOffset CreatedAtUtc, DateTimeOffset UpdatedAtUtc);

public sealed record RecipeDetailDto(Guid Id, string Name, string? Description, int Servings,
    IReadOnlyList<CookingStepDto> Steps, IReadOnlyList<StepDependencyDto> Dependencies, bool HasBlueprint,
    DateTimeOffset CreatedAtUtc, DateTimeOffset UpdatedAtUtc);

public sealed record CookingStepDto(Guid Id, string Code, string Name, KitchenStation Station,
    int DurationSeconds, int HoldingWindowSeconds, decimal? TargetTemperatureCelsius, string? Instructions);

public sealed record StepDependencyDto(Guid Id, Guid PredecessorStepId, string PredecessorCode,
                                       Guid SuccessorStepId, string SuccessorCode);

public sealed record ScheduleDto(Guid RecipeId, DateTimeOffset TargetServeTimeUtc, DateTimeOffset PlanStartUtc,
    int MakespanSeconds, bool IsFeasible, IReadOnlyList<string> CriticalPath,
    IReadOnlyList<StepScheduleDto> Steps, IReadOnlyList<ThermalViolationDto> Violations);

public sealed record StepScheduleDto(Guid StepId, string Code, string Name, KitchenStation Station,
    int DurationSeconds, int HoldingWindowSeconds, int EarliestStartOffsetSeconds, int StartOffsetSeconds,
    int EndOffsetSeconds, int SlackSeconds, int SecondsBeforeServe, bool IsCritical,
    DateTimeOffset PlannedStartUtc, DateTimeOffset PlannedEndUtc, IReadOnlyList<string> PredecessorCodes);

public sealed record ThermalViolationDto(string StepCode, string ConsumerStepCode,
                                         int WaitSeconds, int HoldingWindowSeconds, int ExcessSeconds);

public sealed record PlatingBlueprintDto(Guid Id, Guid RecipeId, PlateShape PlateShape, int PlateDiameterMm,
    string? Notes, string CoordinateSystem, IReadOnlyList<PlatingElementDto> Elements, DateTimeOffset UpdatedAtUtc);
    // CoordinateSystem = "origin=plate-center;units=mm;x=right;y=away-from-diner;z=layer-ascending"

public sealed record PlatingElementDto(Guid Id, Guid SourceStepId, string SourceStepCode, string Label,
    decimal XMm, decimal YMm, int Layer, decimal WeightGrams, decimal FootprintMm,
    ElementShape Shape, int RotationDegrees, PlatingTool Tool, int SortOrder);

public sealed record KitchenSessionDto(Guid Id, Guid RecipeId, string RecipeName, KitchenSessionStatus Status,
    DateTimeOffset TargetServeTimeUtc, DateTimeOffset PlanStartUtc, int MakespanSeconds,
    DateTimeOffset CreatedAtUtc, DateTimeOffset? StartedAtUtc, DateTimeOffset? CompletedAtUtc,
    DateTimeOffset? CancelledAtUtc, IReadOnlyList<ScheduledStepDto> Steps);

public sealed record ScheduledStepDto(Guid StepId, string Code, string Name, KitchenStation Station,
    int DurationSeconds, int HoldingWindowSeconds, int StartOffsetSeconds,
    DateTimeOffset PlannedStartUtc, DateTimeOffset PlannedEndUtc, bool IsCritical,
    IReadOnlyList<string> PredecessorCodes, ScheduledStepStatus Status,
    DateTimeOffset? ActualStartUtc, DateTimeOffset? ActualEndUtc);
```

---

## 6. Infraestructura (`MiseEnPlace.Infrastructure`)

### 6.1 `MiseEnPlaceDbContext`

- `DbSet<Recipe> Recipes`, `DbSet<KitchenSession> KitchenSessions` (las entidades hijas se acceden por navegación).
- `OnModelCreating`: `ApplyConfigurationsFromAssembly`.
- Proveedor: `UseNpgsql(connectionString, o => o.MigrationsHistoryTable("__ef_migrations_history"))`.
- Cadena de conexión: `ConnectionStrings:MiseEnPlace` (variable de entorno `ConnectionStrings__MiseEnPlace`). **No** existe valor por defecto en `appsettings.json`.
- Colecciones privadas: `builder.Navigation(x => x.Steps).UsePropertyAccessMode(PropertyAccessMode.Field)`.
- Concurrencia: `builder.Property<uint>("xmin").HasColumnName("xmin").HasColumnType("xid").ValueGeneratedOnAddOrUpdate().IsConcurrencyToken()` en `Recipe` y `KitchenSession`.
- Enums: `HasConversion<string>()` con `HasMaxLength` explícito.

### 6.2 Esquema PostgreSQL (snake_case explícito en las configuraciones)

| Tabla | Columnas (tipo) | Restricciones e índices |
|---|---|---|
| `recipes` | `id uuid PK`, `owner_id uuid`, `name varchar(120)`, `description varchar(1000) NULL`, `servings int`, `created_at_utc timestamptz`, `updated_at_utc timestamptz` (+ `xmin` de sistema) | `ix_recipes_owner_id_created_at_utc (owner_id, created_at_utc DESC)`; `CHECK (servings BETWEEN 1 AND 50)` |
| `cooking_steps` | `id uuid PK`, `recipe_id uuid FK→recipes ON DELETE CASCADE`, `code varchar(16)`, `name varchar(120)`, `station varchar(16)`, `duration_seconds int`, `holding_window_seconds int`, `target_temperature_celsius numeric(5,1) NULL`, `instructions varchar(2000) NULL` | `ux_cooking_steps_recipe_id_code UNIQUE (recipe_id, code)`; `CHECK (duration_seconds BETWEEN 1 AND 86400)`; `CHECK (holding_window_seconds BETWEEN 0 AND 7200)` |
| `step_dependencies` | `id uuid PK`, `recipe_id uuid FK→recipes CASCADE`, `predecessor_step_id uuid FK→cooking_steps CASCADE`, `successor_step_id uuid FK→cooking_steps CASCADE` | `ux_step_dependencies_edge UNIQUE (recipe_id, predecessor_step_id, successor_step_id)`; `CHECK (predecessor_step_id <> successor_step_id)` |
| `plating_blueprints` | `id uuid PK`, `recipe_id uuid FK→recipes CASCADE UNIQUE`, `plate_shape varchar(16)`, `plate_diameter_mm int`, `notes varchar(500) NULL`, `updated_at_utc timestamptz` | `CHECK (plate_diameter_mm BETWEEN 150 AND 400)` |
| `plating_elements` | `id uuid PK`, `blueprint_id uuid FK→plating_blueprints CASCADE`, `source_step_id uuid FK→cooking_steps RESTRICT`, `label varchar(60)`, `x_mm numeric(6,1)`, `y_mm numeric(6,1)`, `layer int`, `weight_grams numeric(7,1)`, `footprint_mm numeric(5,1)`, `shape varchar(16)`, `rotation_degrees int`, `tool varchar(24)`, `sort_order int` | `ix_plating_elements_blueprint_id_layer (blueprint_id, layer, sort_order)` |
| `kitchen_sessions` | `id uuid PK`, `owner_id uuid`, `recipe_id uuid` (**sin FK**), `recipe_name varchar(120)`, `status varchar(16)`, `target_serve_time_utc timestamptz`, `plan_start_utc timestamptz`, `makespan_seconds int`, `created_at_utc timestamptz`, `started_at_utc timestamptz NULL`, `completed_at_utc timestamptz NULL`, `cancelled_at_utc timestamptz NULL` (+ `xmin`) | `ix_kitchen_sessions_owner_id`; `ix_kitchen_sessions_recipe_id`; `ix_kitchen_sessions_running (status) WHERE status = 'Running'` |
| `scheduled_steps` | `id uuid PK`, `session_id uuid FK→kitchen_sessions CASCADE`, `step_id uuid`, `code varchar(16)`, `name varchar(120)`, `station varchar(16)`, `duration_seconds int`, `holding_window_seconds int`, `start_offset_seconds int`, `planned_start_utc timestamptz`, `planned_end_utc timestamptz`, `is_critical bool`, `predecessor_step_ids uuid[]`, `status varchar(16)`, `actual_start_utc`, `actual_end_utc`, `upcoming_notified_at_utc`, `due_notified_at_utc`, `delay_notified_at_utc`, `holding_exceeded_notified_at_utc` (todas `timestamptz NULL`) | `ux_scheduled_steps_session_id_step_id UNIQUE (session_id, step_id)` |

Migración inicial: `dotnet ef migrations add InitialCreate -p src/MiseEnPlace.Infrastructure -s src/MiseEnPlace.Presentation -o Persistence/Migrations`. La migración se commitea; **nunca** se usa `EnsureCreated`.

### 6.3 Arranque de la base de datos

`DatabaseInitializer.InitializeAsync(IServiceProvider, CancellationToken)` (invocado en `Program.cs` antes de `app.Run`):
1. Si `Database:ApplyMigrationsOnStartup == true` → `MigrateAsync()` con hasta 10 reintentos (backoff lineal de 2 s) por si PostgreSQL todavía no acepta conexiones.
2. Si `Seed:DemoData == true` → `DemoDataSeeder.SeedAsync()`: si el chef `demo` (Id = `DeterministicGuid.ForChefHandle("demo")`) no tiene recetas, crea el **Caso A** de §3.6 con su blueprint:

| Label | SourceStep | X | Y | Layer | g | Footprint | Shape | Rot. | Tool |
|---|---|---|---|---|---|---|---|---|---|
| Demi-glace | S1 | 0,0 | −40,0 | 0 | 30,0 | 90,0 | Swoosh | 20 | Spoon |
| Puré de papa | S3 | −35,0 | 10,0 | 1 | 120,0 | 60,0 | Quenelle | 45 | Spoon |
| Lomo en medallones | S6 | 25,0 | 5,0 | 2 | 180,0 | 70,0 | Circle | 0 | Tweezers |
| Brotes | S7 | 30,0 | 15,0 | 3 | 2,0 | 15,0 | Dot | 0 | Tweezers |

Plato `Round` de 280 mm.

### 6.4 Repositorios

- `RecipeRepository.GetForOwnerAsync`: `Where(r => r.Id == id && r.OwnerId == ownerId)`, `Include(Steps)`, `Include(Dependencies)`, `Include(Blueprint).ThenInclude(Elements)`, `AsSplitQuery()`; `AsNoTracking()` si `asTracking == false`.
- `ListForOwnerAsync`: proyección sin el grafo (`StepCount` vía `Count()` en la proyección de la query).
- `KitchenSessionRepository.ListRunningAsync`: `Where(s => s.Status == Running).Include(s => s.Steps)` con tracking.
- `UnitOfWork.SaveChangesAsync`: captura `DbUpdateConcurrencyException` → `ConcurrencyConflictException`.

### 6.5 Tiempo real

```csharp
public static class KitchenPassGroups
{
    public static string Session(Guid sessionId) => $"kitchen-session:{sessionId:N}";
    public static string Station(Guid sessionId, KitchenStation station) => $"kitchen-session:{sessionId:N}:station:{station}";
}

public sealed class SignalRKitchenPassNotifier<THub>(IHubContext<THub, IKitchenPassClient> hub, ILogger<...> logger)
    : IKitchenPassNotifier where THub : Hub<IKitchenPassClient>
```

`IKitchenPassClient` (en `Application/Sessions/Events`, interfaz pura sin dependencias de SignalR) declara un método `Task <NombreEvento>(<NombreEvento>Event e)` por cada evento de §7.5. El ruteo a grupos (tabla de §7.5) se implementa en el notificador con `hub.Clients.Groups(distinctGroups)`.

`KitchenPassTickerService : BackgroundService`: `PeriodicTimer(TimeSpan.FromMilliseconds(options.TickIntervalMilliseconds), timeProvider)`; en cada tick crea un scope y envía `DispatchKitchenAlertsCommand`. Excepciones: se loguean en `Error` y el loop continúa. Se registra solo si `KitchenPass:TickerEnabled == true` (`false` en los tests de integración que controlan el tiempo).

### 6.6 Identidad (demo)

- `JwtOptions` (sección `Jwt`): `Issuer = "miseenplace-api"`, `Audience = "miseenplace-clients"`, `SigningKey` (Base64, ≥ 32 bytes, **solo** por variable de entorno o *user-secrets*), `AccessTokenLifetimeMinutes = 480`.
- `SigningKeyProvider`: si `SigningKey` está vacío y el entorno **no** es `Production`, genera una clave aleatoria de 256 bits con `RandomNumberGenerator` y loguea un `Warning` ("los tokens se invalidan al reiniciar"). En `Production` sin clave → excepción al arrancar (*fail fast*).
- Validación: `ValidateIssuer`, `ValidateAudience`, `ValidateLifetime`, `ValidateIssuerSigningKey`, `ClockSkew = 30 s`, algoritmo HS256 únicamente.
- `DemoTokenIssuer.Issue(string chefHandle)` → `(string AccessToken, DateTimeOffset ExpiresAtUtc, Guid ChefId)`; claims: `sub` = `ChefId`, `name` = `chefHandle`, `jti` = Guid nuevo.
- `DeterministicGuid.ForChefHandle(handle)`: UUID v5 (SHA-1, RFC 9562) con namespace fijo `0b1b7c3e-5d2a-4f6e-9a77-2f1c8e4d6b90`. El mismo *handle* produce siempre el mismo `ChefId` (permite a la demo y a los tests "volver a ser" el mismo chef).

### 6.7 `DependencyInjection.AddInfrastructure(IServiceCollection, IConfiguration, IHostEnvironment)`

Registra: `DbContext` (scoped), `IUnitOfWork`, repositorios, `JwtOptions`, `SigningKeyProvider` (singleton), `DemoTokenIssuer`, `KitchenPassTickerService` (condicional), health check `AddDbContextCheck<MiseEnPlaceDbContext>(tags: ["ready"])`. **No** registra `IKitchenPassNotifier` (lo hace Presentation con el tipo concreto del hub).

---

## 7. Presentación (`MiseEnPlace.Presentation`)

### 7.1 Orden del pipeline en `Program.cs`

```
builder:
  AddApplication(config); AddInfrastructure(config, env)
  AddScoped<ICurrentUser, HttpCurrentUser>(); AddHttpContextAccessor()
  AddScoped<IKitchenPassNotifier, SignalRKitchenPassNotifier<KitchenPassHub>>()
  AddControllers().AddJsonOptions(camelCase, JsonStringEnumConverter, UnmappedMemberHandling.Disallow, MaxDepth 32)
  ConfigureApiBehaviorOptions → InvalidModelStateResponseFactory con type urn:miseenplace:problem:validation-failed
  AddProblemDetails(customize: agrega traceId) ; AddExceptionHandler<GlobalExceptionHandler>()
  AddAuthentication(JwtBearer) con OnMessageReceived (access_token solo en /hubs/kitchen-pass) y OnChallenge → ProblemDetails 401
  AddAuthorization(FallbackPolicy = RequireAuthenticatedUser)
  AddRateLimiter (§7.6) ; AddSignalR(opciones de ADR-004).AddJsonProtocol(enums como string)
  AddOpenApi("v1", transformers) ; AddHealthChecks()
  Kestrel: Limits.MaxRequestBodySize = 262_144 ; AddServerHeader = false

app:
  UseExceptionHandler()
  UseStatusCodePages()
  UseMiddleware<SecurityHeadersMiddleware>()
  if (!Development) UseHsts()          // efectivo solo detrás de TLS
  if (Security:HttpsRedirection) UseHttpsRedirection()
  UseDefaultFiles(); UseStaticFiles()  // index.html sin autenticación (no contiene datos)
  UseRouting()
  UseAuthentication(); UseAuthorization()
  UseRateLimiter()                     // después de auth: particiona por sub
  MapControllers().RequireRateLimiting("api")
  MapHub<KitchenPassHub>("/hubs/kitchen-pass")
  if (OpenApi:Enabled) { MapOpenApi().AllowAnonymous(); UseSwaggerUI(o => o.SwaggerEndpoint("/openapi/v1.json", "MiseEnPlace v1")) }
  MapHealthChecks("/health/live", predicate: _ => false).AllowAnonymous()
  MapHealthChecks("/health/ready", tag "ready").AllowAnonymous()
  await DatabaseInitializer.InitializeAsync(app.Services)
  app.Run()
```

### 7.2 Configuración

| Clave | `appsettings.json` | `Development` | `Demo` (compose) | Fuente del secreto |
|---|---|---|---|---|
| `ConnectionStrings:MiseEnPlace` | — | user-secrets | env | variable de entorno |
| `Jwt:Issuer` / `Jwt:Audience` | `miseenplace-api` / `miseenplace-clients` | | | |
| `Jwt:SigningKey` | — | user-secrets o efímera | env opcional (si no, efímera) | variable de entorno |
| `Jwt:AccessTokenLifetimeMinutes` | 480 | | | |
| `Auth:DemoTokenEndpointEnabled` | `false` | `true` | `true` | |
| `OpenApi:Enabled` | `false` | `true` | `true` | |
| `Security:HttpsRedirection` | `true` | `false` | `false` | |
| `Database:ApplyMigrationsOnStartup` | `false` | `true` | `true` | |
| `Seed:DemoData` | `false` | `true` | `true` | |
| `KitchenPass:UpcomingLeadSeconds` | 60 | | | |
| `KitchenPass:DelayToleranceSeconds` | 30 | | | |
| `KitchenPass:TickIntervalMilliseconds` | 1000 | | | |
| `KitchenPass:TickerEnabled` | `true` | | | |
| `RateLimiting:Api:PermitLimit` / `WindowSeconds` | 120 / 60 | | | |
| `RateLimiting:DemoToken:PermitLimit` / `WindowSeconds` | 10 / 60 | | | |

### 7.3 Endpoints REST (contrato)

Todos bajo autenticación JWT salvo los marcados 🔓. Todos los errores son `application/problem+json`. Los status de error comunes a **todo** endpoint autenticado (`401`, `429`, `500`) se omiten de la tabla.

| # | Verbo | Ruta | Controller.Acción | Request | Éxito | Errores específicos |
|---|---|---|---|---|---|---|
| 1 | POST | `/api/v1/auth/demo-token` 🔓 | `DemoAuth.IssueToken` | `{ chefHandle }` (`^[a-z0-9-]{3,32}$`) | `200 { accessToken, tokenType: "Bearer", expiresAtUtc, chefId }` | 400; 404 si `Auth:DemoTokenEndpointEnabled = false` (la ruta no se mapea); 429 (política `demo-token`) |
| 2 | GET | `/api/v1/recipes?page=1&pageSize=20` | `Recipes.List` | — | `200 PagedResult<RecipeSummaryDto>` | 400 |
| 3 | POST | `/api/v1/recipes` | `Recipes.Create` | `{ name, description?, servings }` | `201 RecipeDetailDto` + `Location` | 400 |
| 4 | GET | `/api/v1/recipes/{recipeId}` | `Recipes.GetById` | — | `200 RecipeDetailDto` | 404 |
| 5 | PUT | `/api/v1/recipes/{recipeId}` | `Recipes.Update` | `{ name, description?, servings }` | `200 RecipeDetailDto` | 400, 404, 409 |
| 6 | DELETE | `/api/v1/recipes/{recipeId}` | `Recipes.Delete` | — | `204` | 404, 409 |
| 7 | POST | `/api/v1/recipes/{recipeId}/steps` | `CookingSteps.Add` | `{ code, name, station, durationSeconds, holdingWindowSeconds, targetTemperatureCelsius?, instructions? }` | `201 CookingStepDto` + `Location` (→ #4) | 400, 404, 409, 422 |
| 8 | PUT | `/api/v1/recipes/{recipeId}/steps/{stepId}` | `CookingSteps.Update` | ídem #7 | `200 CookingStepDto` | 400, 404, 409 |
| 9 | DELETE | `/api/v1/recipes/{recipeId}/steps/{stepId}` | `CookingSteps.Remove` | — | `204` | 404, 409 |
| 10 | POST | `/api/v1/recipes/{recipeId}/dependencies` | `StepDependencies.Add` | `{ predecessorStepId, successorStepId }` | `201 StepDependencyDto` + `Location` (→ #4) | 400, 404, 409, 422 |
| 11 | DELETE | `/api/v1/recipes/{recipeId}/dependencies/{dependencyId}` | `StepDependencies.Remove` | — | `204` | 404 |
| 12 | GET | `/api/v1/recipes/{recipeId}/schedule?targetServeTimeUtc=2026-12-10T21:00:00Z` | `Recipes.GetSchedule` | — | `200 ScheduleDto` | 400, 404, 422 |
| 13 | GET | `/api/v1/recipes/{recipeId}/blueprint` | `PlatingBlueprints.Get` | — | `200 PlatingBlueprintDto` | 404 |
| 14 | PUT | `/api/v1/recipes/{recipeId}/blueprint` | `PlatingBlueprints.Upsert` | `{ plateShape, plateDiameterMm, notes?, elements: [ { sourceStepId, label, xMm, yMm, layer, weightGrams, footprintMm, shape, rotationDegrees, tool } ] }` | `200 PlatingBlueprintDto` | 400, 404, 422 |
| 15 | POST | `/api/v1/kitchen-sessions` | `KitchenSessions.Create` | `{ recipeId, targetServeTimeUtc }` | `201 KitchenSessionDto` + `Location` (→ #16) | 400, 404, 422 |
| 16 | GET | `/api/v1/kitchen-sessions/{sessionId}` | `KitchenSessions.GetById` | — | `200 KitchenSessionDto` | 404 |
| 17 | POST | `/api/v1/kitchen-sessions/{sessionId}/start` | `KitchenSessions.Start` | — | `200 KitchenSessionDto` | 404, 409 |
| 18 | POST | `/api/v1/kitchen-sessions/{sessionId}/steps/{stepId}/start` | `KitchenSessions.StartStep` | — | `200 ScheduledStepDto` | 404, 409 |
| 19 | POST | `/api/v1/kitchen-sessions/{sessionId}/steps/{stepId}/complete` | `KitchenSessions.CompleteStep` | — | `200 ScheduledStepDto` | 404, 409 |
| 20 | POST | `/api/v1/kitchen-sessions/{sessionId}/cancel` | `KitchenSessions.Cancel` | — | `200 KitchenSessionDto` | 404, 409 |

Endpoints de plataforma: `GET /health/live` 🔓, `GET /health/ready` 🔓, `GET /openapi/v1.json` 🔓 (si está habilitado), `GET /swagger` 🔓 (si está habilitado), `GET /` 🔓 (visor estático), `/hubs/kitchen-pass` (WebSocket, JWT).

En las rutas de sesión, `{stepId}` es el `StepId` del `CookingStep` original (el mismo que aparece en `ScheduledStepDto.StepId`).

### 7.4 Mapeo de excepciones → ProblemDetails (`ExceptionProblemMap`)

- `DomainException` → `status` según §2.8, `type = "urn:miseenplace:problem:" + Code`, `title` fijo por código (tabla `ProblemTypes`), `detail = exception.Message`, extensiones = `exception.Extensions` + `traceId`.
- **Excepción de contexto:** en `UpdateCookingStepCommand`, `RemoveCookingStepCommand`, `RemoveStepDependencyCommand`, `StartSessionStepCommand` y `CompleteSessionStepCommand`, un `UnknownStepReferenceException` sobre el Id **de la ruta** se convierte en el handler en `NotFoundException("CookingStep")` → 404.
- `ValidationException` → 400 `ValidationProblemDetails`, claves de `errors` en camelCase por segmento (`elements[2].xMm`).
- `BadHttpRequestException` con código 413 → 413 `urn:miseenplace:problem:payload-too-large`.
- `OperationCanceledException` con `RequestAborted` cancelado → no se escribe respuesta (cliente desconectado).
- Cualquier otra → 500 `urn:miseenplace:problem:internal-error`, `detail` genérico; log `Error` con la excepción completa.

`title` por código (español): `domain-validation` "Un valor viola las reglas del dominio." · `duplicate-step-code` "Ya existe un paso con ese código en la receta." · `unknown-step-reference` "El paso referenciado no pertenece a la receta." · `self-dependency` "Un paso no puede depender de sí mismo." · `duplicate-dependency` "La dependencia ya existe." · `dependency-cycle` "La dependencia generaría un ciclo en el grafo de la receta." · `recipe-limit-exceeded` "Se superó un límite de tamaño de la receta." · `step-referenced-by-plating` "El paso está referenciado por elementos del emplatado." · `element-outside-plate` "Un elemento del emplatado queda fuera del plato." · `empty-recipe-graph` "La receta no tiene pasos para planificar." · `thermal-window-violation` "El plan supera la ventana térmica de al menos un componente." · `target-serve-time-too-soon` "No hay tiempo suficiente para llegar al horario de despacho." · `invalid-session-state` "La sesión no admite esa acción en su estado actual." · `invalid-step-state` "El paso no admite esa acción en su estado actual." · `step-not-ready` "El paso tiene predecesores sin terminar." · `resource-not-found` "El recurso no existe." · `recipe-has-active-sessions` "La receta tiene sesiones de pase activas." · `concurrency-conflict` "El recurso fue modificado por otra operación." · `validation-failed` "El request tiene errores de validación." · `unauthorized` "Se requiere autenticación." · `rate-limit-exceeded` "Demasiadas solicitudes." · `payload-too-large` "El cuerpo del request supera el tamaño permitido." · `internal-error` "Error interno del servidor."

### 7.5 `KitchenPassHub` (SignalR)

Ruta: `/hubs/kitchen-pass`. Atributo `[Authorize]`. Clase `KitchenPassHub(ISender sender) : Hub<IKitchenPassClient>`.

**Métodos cliente → servidor**

| Método | Parámetros | Retorno | Comportamiento |
|---|---|---|---|
| `JoinSession` | `Guid sessionId`, `KitchenStation station` | `KitchenSessionDto` | `GetKitchenSessionSnapshotQuery(sessionId, Context.User.GetChefId())`; si es `null` → `throw new HubException("resource-not-found")`. Agrega la conexión a `Session(sessionId)` y a `Station(sessionId, station)`. Devuelve ese snapshot. |
| `LeaveSession` | `Guid sessionId` | `void` | Quita la conexión de `Session(sessionId)` y de los 5 grupos de estación (idempotente). |

**Eventos servidor → cliente** (método de `IKitchenPassClient` = nombre del evento JS)

| Evento | Payload (`record` en `Application/Sessions/Events`) | Grupos destino | Disparador |
|---|---|---|---|
| `SessionStarted` | `SessionStartedEvent(Guid SessionId, Guid RecipeId, string RecipeName, DateTimeOffset StartedAtUtc, DateTimeOffset PlanStartUtc, DateTimeOffset TargetServeTimeUtc)` | Session | REST #17 |
| `StepUpcoming` | `StepUpcomingEvent(Guid SessionId, Guid StepId, string StepCode, string StepName, KitchenStation Station, DateTimeOffset PlannedStartUtc, int SecondsUntilStart)` | Station(paso) + Station(Pass) | Ticker |
| `StepDue` | `StepDueEvent(Guid SessionId, Guid StepId, string StepCode, string StepName, KitchenStation Station, DateTimeOffset PlannedStartUtc, bool IsCritical, IReadOnlyList<string> BlockedByStepCodes)` | Station(paso) + Station(Pass) | Ticker |
| `StepStarted` | `StepStartedEvent(Guid SessionId, Guid StepId, string StepCode, KitchenStation Station, DateTimeOffset ActualStartUtc, int DeviationSeconds)` | Station(paso) + Station(Pass) | REST #18 |
| `StepCompleted` | `StepCompletedEvent(Guid SessionId, Guid StepId, string StepCode, KitchenStation Station, DateTimeOffset ActualEndUtc, IReadOnlyList<string> UnblockedStepCodes)` | Session | REST #19 |
| `DependencyResolved` | `DependencyResolvedEvent(Guid SessionId, Guid StepId, string StepCode, KitchenStation Station, string ResolvedByStepCode, DateTimeOffset PlannedStartUtc)` — `StepId` es el **sucesor** que quedó listo | Station(sucesor) + Station(Pass) | REST #19 |
| `CriticalStepDelayed` | `CriticalStepDelayedEvent(Guid SessionId, Guid StepId, string StepCode, KitchenStation Station, DateTimeOffset PlannedStartUtc, int DelaySeconds, DateTimeOffset ProjectedServeTimeUtc)` | Session | Ticker |
| `HoldingWindowExceeded` | `HoldingWindowExceededEvent(Guid SessionId, Guid StepId, string StepCode, KitchenStation Station, DateTimeOffset CompletedAtUtc, int HoldingWindowSeconds, int ExceededBySeconds, IReadOnlyList<string> PendingConsumerStepCodes)` | Station(productor) + Station(Pass) | Ticker |
| `SessionCompleted` | `SessionCompletedEvent(Guid SessionId, DateTimeOffset CompletedAtUtc, DateTimeOffset TargetServeTimeUtc, int ServeDeviationSeconds)` | Session | REST #19 (último paso) |
| `SessionCancelled` | `SessionCancelledEvent(Guid SessionId, DateTimeOffset CancelledAtUtc)` | Session | REST #20 |

Opciones de SignalR: `MaximumReceiveMessageSize = 32 * 1024`, `EnableDetailedErrors = env.IsDevelopment()`, `ClientTimeoutInterval = 30 s`, `KeepAliveInterval = 15 s`; protocolo JSON con `JsonStringEnumConverter` y camelCase.

**Cliente JS (visor):**
```js
const connection = new signalR.HubConnectionBuilder()
  .withUrl("/hubs/kitchen-pass", { accessTokenFactory: () => token })
  .withAutomaticReconnect([0, 2000, 5000, 10000])
  .build();
connection.on("StepDue", e => log(e.station, `▶ ${e.stepCode} ${e.stepName}`, e));
connection.onreconnected(() => connection.invoke("JoinSession", sessionId, station).then(render));
await connection.start();
const snapshot = await connection.invoke("JoinSession", sessionId, "Pass");
```

### 7.6 Rate limiting

| Política | Algoritmo | Partición | Límite | Aplicada a |
|---|---|---|---|---|
| `api` | Fixed window | claim `sub`; si no hay, IP remota | 120 req / 60 s, `QueueLimit = 0` | `MapControllers()` |
| `demo-token` | Fixed window | IP remota | 10 req / 60 s | `DemoAuthController` (`[EnableRateLimiting("demo-token")]`) |

`OnRejected`: status 429, header `Retry-After` (segundos del `RetryAfter` del lease), body ProblemDetails `rate-limit-exceeded`.

### 7.7 Headers de seguridad (`SecurityHeadersMiddleware`)

| Header | Valor |
|---|---|
| `X-Content-Type-Options` | `nosniff` |
| `X-Frame-Options` | `DENY` |
| `Referrer-Policy` | `no-referrer` |
| `Permissions-Policy` | `camera=(), microphone=(), geolocation=()` |
| `Cross-Origin-Opener-Policy` | `same-origin` |
| `Content-Security-Policy` (default) | `default-src 'self'; script-src 'self'; style-src 'self'; img-src 'self' data:; connect-src 'self'; frame-ancestors 'none'; base-uri 'self'; form-action 'self'` |
| `Content-Security-Policy` (`/swagger*`) | igual pero con `style-src 'self' 'unsafe-inline'; script-src 'self' 'unsafe-inline'` (requerido por Swagger UI; deshabilitado en `Production`) |
| `Cache-Control` (`/api/*`) | `no-store` |

Sin CORS: el visor se sirve desde el mismo origen. Kestrel sin header `Server`.

### 7.8 Visor `wwwroot/index.html`

HTML5 + `app.js` vanilla (sin frameworks, sin scripts inline, compatible con la CSP):
1. **Acceso:** input `chefHandle` (por defecto `demo`) → `POST /api/v1/auth/demo-token`; token guardado en memoria (no en `localStorage`).
2. **Recetas:** lista (#2) → selección → detalle (#4).
3. **Plato:** `GET …/blueprint` (#13) → SVG con `viewBox="-200 -200 400 400"` e Y invertida (`transform="scale(1,-1)"`): plato (círculo o cuadrado), elementos ordenados por `layer` (Dot = círculo pequeño, Circle = círculo, Quenelle = elipse rotada, Swoosh = path de arco rotado), etiqueta con gramaje y herramienta en tooltip `<title>`.
4. **Plan:** input `datetime-local` → `GET …/schedule` (#12) → diagrama de Gantt en SVG (una fila por paso, ordenado por `startOffsetSeconds`, críticos en color de alerta, violaciones listadas).
5. **Modo Pase:** "Crear sesión" (#15) → "Iniciar" (#17) → selector de estación → `JoinSession` → panel de eventos por estación + botones "Iniciar paso" / "Completar paso" (#18/#19) por cada `ScheduledStep`.
6. **Errores:** `handleProblem(response)` muestra `title` + `detail` y hace `switch` sobre `type`.

---

## 8. Tests (lista exacta a implementar)

### 8.1 Unitarios — Domain

| Clase | Tests |
|---|---|
| `RecipeGraphTests` | `AddStep_DuplicateCode_ThrowsDuplicateStepCode` · `AddStep_LowercaseCode_IsNormalizedToUpper` · `AddStep_Exceeds200_ThrowsRecipeLimitExceeded` · `AddDependency_SelfLoop_ThrowsSelfDependency` · `AddDependency_Duplicate_ThrowsDuplicateDependency` · `AddDependency_UnknownStep_ThrowsUnknownStepReference` · `AddDependency_ClosingCycle_ThrowsWithCanonicalCycle` (Caso C) · `RemoveStep_RemovesIncidentDependencies` · `RemoveStep_ReferencedByPlating_ThrowsStepReferencedByPlating` |
| `DagValidatorTests` | `EnsureAcyclic_Dag_ReturnsDeterministicTopologicalOrder` · `EnsureAcyclic_CycleLoadedFromStorage_ThrowsWithCanonicalCycle` · `Canonicalize_RotatesToSmallestCode` |
| `CriticalPathSchedulerTests` | `Compute_GoldenCaseA_ReturnsExpectedOffsets` · `Compute_GoldenCaseA_CriticalPathIsS1S7` · `Compute_GoldenCaseA_AllSinksEndAtTarget` · `Compute_GoldenCaseB_ReportsThermalViolation` · `Compute_GoldenCaseBPrime_WaitEqualToWindowIsFeasible` · `Compute_SingleStep_StartsAtPlanStart` (Caso E) · `Compute_IndependentSinks_ShortOneHasSlack` (Caso F) · `Compute_EmptyGraph_ThrowsEmptyRecipeGraph` · `Compute_SameInputTwice_ReturnsIdenticalResult` · `Compute_200StepChain_MakespanIsSumOfDurations` |
| `PlatingBlueprintTests` | `Upsert_RoundPlate_ElementTouchingRim_IsValid` · `Upsert_RoundPlate_ElementOutside_ThrowsElementOutsidePlate` · `Upsert_SquarePlate_CornerElement_UsesAxisBounds` · `Upsert_ForeignSourceStep_ThrowsUnknownStepReference` · `Upsert_Exceeds100Elements_ThrowsRecipeLimitExceeded` · `Upsert_ReplacesPreviousElements` |
| `KitchenSessionTests` | `Create_InfeasibleSchedule_ThrowsThermalWindowViolation` · `Create_PlanStartInPast_ThrowsTargetServeTimeTooSoonWithEarliestTime` · `Create_SnapshotsPlannedTimesFromSchedule` · `Start_FromRunning_ThrowsInvalidSessionState` · `StartStep_WithPendingPredecessor_ThrowsStepNotReady` · `CompleteStep_UnblocksSuccessorWhenAllPredecessorsDone` · `CompleteStep_LastStep_CompletesSessionWithServeDeviation` · `Cancel_Completed_ThrowsInvalidSessionState` |
| `KitchenSessionAlertsTests` (con `FakeTimeProvider`) | `CollectDueAlerts_LeadWindow_EmitsStepUpcomingOnce` · `CollectDueAlerts_AtPlannedStart_EmitsStepDueWithBlockedBy` · `CollectDueAlerts_LateTick_SkipsUpcomingEmitsDue` · `CollectDueAlerts_CriticalLate_EmitsCriticalStepDelayedAfterTolerance` · `CollectDueAlerts_NonCriticalLate_DoesNotEmitDelay` · `CollectDueAlerts_DoneOutputWaiting_EmitsHoldingWindowExceeded` · `CollectDueAlerts_CalledRepeatedly_IsIdempotent` · `CollectDueAlerts_SessionNotRunning_ReturnsEmpty` |

### 8.2 Unitarios — Application y Architecture

| Clase | Tests |
|---|---|
| `CreateRecipeCommandValidatorTests` | nombre corto, servings fuera de rango, caso válido |
| `AddCookingStepCommandValidatorTests` | regex de código, duración 0, ventana negativa, temperatura con 2 decimales |
| `UpsertPlatingBlueprintCommandValidatorTests` | 101 elementos, coordenada fuera de rango, error de colección con índice (`Elements[3].XMm`) |
| `ValidationBehaviorTests` | `Handle_InvalidRequest_ThrowsBeforeHandler` · `Handle_ValidRequest_CallsNext` |
| `GetRecipeByIdQueryHandlerTests` | `Handle_OtherOwnersRecipe_ThrowsNotFound` |
| `DeleteRecipeCommandHandlerTests` | `Handle_WithRunningSession_ThrowsRecipeHasActiveSessions` |
| `CreateKitchenSessionCommandHandlerTests` | `Handle_FeasiblePlan_PersistsSnapshot` · `Handle_InfeasiblePlan_PropagatesThermalViolation` |
| `CompleteSessionStepCommandHandlerTests` | `Handle_NotifiesStepCompletedThenDependencyResolved` · `Handle_LastStep_NotifiesSessionCompleted` · `Handle_NotifierThrows_DoesNotPropagate` |
| `DispatchKitchenAlertsCommandHandlerTests` | `Handle_MapsEachAlertTypeToItsEvent` |
| `ArchitectureRulesTests` | `Domain_DoesNotReferenceFrameworks` · `Application_DoesNotReferenceEfCoreOrSignalR` · `Infrastructure_DoesNotReferencePresentation` |
| `ProblemDetailsMappingTests` | `EveryDomainException_HasExplicitProblemMapping` · `EveryProblemCode_HasSpanishTitle` |

### 8.3 Integración (Testcontainers + `WebApplicationFactory<Program>`)

`MiseEnPlaceApiFactory`: reemplaza `ConnectionStrings:MiseEnPlace` por la del contenedor `postgres:17-alpine`; `Database:ApplyMigrationsOnStartup = true`, `Seed:DemoData = false`, `KitchenPass:TickerEnabled = false`, `Auth:DemoTokenEndpointEnabled = true`, `Jwt:SigningKey` aleatoria. `RateLimitingApiFactory` sobreescribe `RateLimiting:Api:PermitLimit = 5`.

| Clase | Tests |
|---|---|
| `RecipesEndpointsTests` | `Post_ValidRecipe_Returns201WithLocation` · `Post_UnknownJsonProperty_Returns400` · `Post_InvalidServings_Returns400WithCamelCaseErrors` · `Get_List_IsPaginatedAndOwnerScoped` · `Delete_WithActiveSession_Returns409` |
| `StepsAndDependenciesEndpointsTests` | `PostStep_DuplicateCode_Returns409ProblemDetails` · `PostDependency_Cycle_Returns422WithCycleExtension` · `DeleteStep_ReferencedByBlueprint_Returns409` |
| `ScheduleEndpointTests` | `GetSchedule_GoldenCaseA_MatchesSpec` · `GetSchedule_GoldenCaseB_ReturnsInfeasibleWithViolations` · `GetSchedule_MissingTarget_Returns400` |
| `BlueprintEndpointsTests` | `Put_ValidBlueprint_RoundTripsThroughGet` · `Put_ElementOutsidePlate_Returns422` · `Get_NoBlueprint_Returns404` |
| `KitchenSessionsEndpointsTests` | `Post_FeasiblePlan_Returns201` · `Post_TargetTooSoon_Returns422WithEarliestTime` · `StartStep_BeforePredecessorDone_Returns409StepNotReady` · `FullFlow_GoldenCaseA_CompletesSession` · `Concurrency_TwoCompletesSameStep_OneReturns409` |
| `KitchenPassHubTests` | `CompleteStep_NotifiesStepCompletedAndDependencyResolved` · `JoinSession_ReturnsSnapshot` · `JoinSession_OtherChefsSession_ThrowsHubException` · `Connect_WithoutToken_IsRejected` |
| `SecurityTests` | `AnyApiEndpoint_WithoutToken_Returns401ProblemDetails` · `GetRecipe_OfAnotherChef_Returns404` (BOLA) · `StartSession_OfAnotherChef_Returns404` (BOLA) · `Responses_IncludeSecurityHeaders` · `RateLimit_ExceedsPermit_Returns429WithRetryAfter` · `Body_Over256KB_Returns413` · `DemoToken_WhenDisabled_Returns404` |
| `HealthTests` | `Ready_WithDatabase_Returns200` |

---

## 9. Contenedores e integración continua

### 9.1 `src/MiseEnPlace.Presentation/Dockerfile` (contexto = raíz del repo)

```dockerfile
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY global.json Directory.Build.props Directory.Packages.props MiseEnPlace.sln ./
COPY src/MiseEnPlace.Domain/MiseEnPlace.Domain.csproj                 src/MiseEnPlace.Domain/
COPY src/MiseEnPlace.Domain/packages.lock.json                        src/MiseEnPlace.Domain/
COPY src/MiseEnPlace.Application/MiseEnPlace.Application.csproj       src/MiseEnPlace.Application/
COPY src/MiseEnPlace.Application/packages.lock.json                   src/MiseEnPlace.Application/
COPY src/MiseEnPlace.Infrastructure/MiseEnPlace.Infrastructure.csproj src/MiseEnPlace.Infrastructure/
COPY src/MiseEnPlace.Infrastructure/packages.lock.json                src/MiseEnPlace.Infrastructure/
COPY src/MiseEnPlace.Presentation/MiseEnPlace.Presentation.csproj     src/MiseEnPlace.Presentation/
COPY src/MiseEnPlace.Presentation/packages.lock.json                  src/MiseEnPlace.Presentation/
RUN dotnet restore src/MiseEnPlace.Presentation/MiseEnPlace.Presentation.csproj --locked-mode
COPY src/ src/
RUN dotnet publish src/MiseEnPlace.Presentation/MiseEnPlace.Presentation.csproj \
    -c Release -o /app/publish --no-restore /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app
COPY --from=build /app/publish .
ENV ASPNETCORE_HTTP_PORTS=8080 \
    DOTNET_RUNNING_IN_CONTAINER=true
EXPOSE 8080
USER $APP_UID
ENTRYPOINT ["dotnet", "MiseEnPlace.Presentation.dll"]
```

### 9.2 `docker-compose.yml`

```yaml
name: miseenplace

services:
  postgres:
    image: postgres:17-alpine
    environment:
      POSTGRES_DB: miseenplace
      POSTGRES_USER: miseenplace
      POSTGRES_PASSWORD: ${POSTGRES_PASSWORD:-miseenplace_local_only}
    volumes:
      - pgdata:/var/lib/postgresql/data
    healthcheck:
      test: ["CMD-SHELL", "pg_isready -U miseenplace -d miseenplace"]
      interval: 5s
      timeout: 3s
      retries: 12
    networks: [backend]
    # Sin "ports": PostgreSQL no se expone al host.

  api:
    build:
      context: .
      dockerfile: src/MiseEnPlace.Presentation/Dockerfile
    depends_on:
      postgres:
        condition: service_healthy
    environment:
      ASPNETCORE_ENVIRONMENT: Demo
      ConnectionStrings__MiseEnPlace: "Host=postgres;Port=5432;Database=miseenplace;Username=miseenplace;Password=${POSTGRES_PASSWORD:-miseenplace_local_only}"
      Jwt__SigningKey: ${JWT_SIGNING_KEY:-}
    ports:
      - "8080:8080"
    read_only: true
    tmpfs:
      - /tmp
    security_opt:
      - no-new-privileges:true
    networks: [backend]

volumes:
  pgdata:

networks:
  backend:
```

`appsettings.Demo.json` contiene los valores de la columna `Demo` de §7.2 (sin secretos). `.env.example` documenta `POSTGRES_PASSWORD` y `JWT_SIGNING_KEY` (generable con `openssl rand -base64 32`); `.env` está en `.gitignore`. La contraseña por defecto de PostgreSQL es **solo para uso local**: la base no se publica fuera de la red `backend`.

### 9.3 `.github/workflows/ci.yml`

```yaml
name: ci

on:
  push:
    branches: ["**"]
  pull_request:
    branches: [main]

permissions:
  contents: read

concurrency:
  group: ci-${{ github.ref }}
  cancel-in-progress: true

jobs:
  build-test:
    runs-on: ubuntu-latest
    timeout-minutes: 20
    steps:
      - uses: actions/checkout@v4
      - uses: actions/setup-dotnet@v4
        with:
          global-json-file: global.json
      - name: Restore
        run: dotnet restore MiseEnPlace.sln --locked-mode
      - name: Build
        run: dotnet build MiseEnPlace.sln -c Release --no-restore -warnaserror
      - name: Unit tests (+ gate de cobertura de Domain >= 90 %)
        run: dotnet test tests/MiseEnPlace.UnitTests -c Release --no-build --logger "trx;LogFileName=unit.trx" --results-directory TestResults
      - name: Integration tests (Testcontainers)
        run: dotnet test tests/MiseEnPlace.IntegrationTests -c Release --no-build --logger "trx;LogFileName=integration.trx" --results-directory TestResults
      - name: Upload test results
        if: always()
        uses: actions/upload-artifact@v4
        with:
          name: test-results
          path: |
            TestResults/
            tests/MiseEnPlace.UnitTests/coverage.cobertura.xml

  compose-smoke:
    needs: build-test
    runs-on: ubuntu-latest
    timeout-minutes: 15
    steps:
      - uses: actions/checkout@v4
      - name: Up
        run: docker compose up --build -d
      - name: Wait for /health/ready
        run: |
          for i in $(seq 1 60); do
            if curl -fsS http://localhost:8080/health/ready > /dev/null; then echo "ready"; exit 0; fi
            sleep 2
          done
          docker compose logs api
          exit 1
      - name: Down
        if: always()
        run: docker compose down -v
```

### 9.4 `.github/dependabot.yml`

```yaml
version: 2
updates:
  - package-ecosystem: nuget
    directory: "/"
    schedule: { interval: weekly }
    ignore:
      - dependency-name: "MediatR"
        versions: [">= 13.0.0"]
      - dependency-name: "FluentAssertions"
        versions: [">= 8.0.0"]
  - package-ecosystem: github-actions
    directory: "/"
    schedule: { interval: weekly }
```

---

## 10. Plan de implementación (9 días)

| Día | Fecha | Entregable verificable | Definición de terminado |
|---|---|---|---|
| 1 | 2026-12-02 | Scaffolding §1, `Directory.*.props`, CI verde con un test vacío, compose con `postgres` + `api` "hello" | `docker compose up --build` responde `/health/live` |
| 2 | 2026-12-03 | Domain: tipos base, `Recipe`, `CookingStep`, `StepDependency`, `DagValidator` + tests §8.1 (grafo) | Tests rojos → verdes; Caso C y D pasan |
| 3 | 2026-12-04 | `CriticalPathScheduler` + casos dorados A, B, B', E, F; `PlatingBlueprint` | Cobertura de Domain ≥ 90 % |
| 4 | 2026-12-05 | Application: commands y queries de recetas, pasos, dependencias, blueprint, schedule + validators + behaviors | Tests §8.2 (recetas) verdes |
| 5 | 2026-12-06 | Infrastructure: DbContext, configuraciones, migración `InitialCreate`, repositorios, seeder, JWT demo | Integración: `RecipesEndpointsTests` contra PostgreSQL |
| 6 | 2026-12-07 | Presentation: controllers #1–#14, `GlobalExceptionHandler`, OpenAPI + Swagger, rate limiting, headers | Swagger completo; `SecurityTests` verdes |
| 7 | 2026-12-08 | `KitchenSession` + alertas (Domain), commands de sesión, endpoints #15–#20, hub, notificador, ticker | `KitchenPassHubTests` verdes |
| 8 | 2026-12-09 | Visor `wwwroot` (SVG del plato, Gantt, Modo Pase); job `compose-smoke` | Guion de demo del README ejecutado de punta a punta |
| 9 | 2026-12-10 | Endurecimiento OWASP (§README), revisión de consistencia docs ↔ código, **congelamiento** | CI verde en `main`, tag `v1.0.0` |
| — | 2026-12-11/12 | Ensayo de la defensa y entrega | — |
