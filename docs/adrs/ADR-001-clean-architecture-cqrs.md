# ADR-001 — Clean Architecture + CQRS con MediatR en .NET 10

| Campo | Valor |
|---|---|
| **Estado** | Aceptado |
| **Fecha** | 2026-12-01 |
| **Decisores** | Equipo MiseEnPlace (Metodologías y Desarrollos WEB — UAI) |
| **Relacionados** | ADR-002, ADR-003, ADR-004, `docs/SPEC-IMPLEMENTACION.md` §1, §5 |

## Contexto

El núcleo de valor de MiseEnPlace es **lógica de dominio pura y no trivial**: validación de DAG, planificación inversa por Ruta Crítica, verificación de ventanas térmicas y máquina de estados de la sesión de pase. Esa lógica debe:

1. Ser testeable en milisegundos, sin base de datos, sin HTTP y sin SignalR (ADR-003).
2. Sobrevivir a cambios de infraestructura previstos en el roadmap (cambio de backplane de SignalR, cambio de proveedor de identidad, lectura desde réplica).
3. Ser defendible ante una cátedra que evalúa **decisiones arquitectónicas explícitas**, no solo funcionamiento.

Restricción dura: **9 días hasta el congelamiento de código**. Cualquier patrón que agregue ceremonia sin reducir riesgo queda fuera.

## Decisión

### 1. Clean Architecture en 4 proyectos de producción + 2 de tests

```
MiseEnPlace.Domain          ← sin dependencias (ni NuGet, ni framework web)
MiseEnPlace.Application     → Domain
MiseEnPlace.Infrastructure  → Application, Domain
MiseEnPlace.Presentation    → Application, Infrastructure (solo composition root)
MiseEnPlace.UnitTests       → Domain, Application (+ Presentation solo para tests de arquitectura y de mapeo de errores)
MiseEnPlace.IntegrationTests→ Presentation (WebApplicationFactory<Program>)
```

**Reglas de dependencia (verificadas en revisión de código y por referencias de `.csproj`):**

| Regla | Consecuencia práctica |
|---|---|
| R1. `Domain` no referencia ningún paquete NuGet ni `Microsoft.AspNetCore.App`. | `CriticalPathScheduler` es C# puro; se testea con `new`. |
| R2. `Application` define **puertos** (`IRecipeRepository`, `IKitchenSessionRepository`, `IUnitOfWork`, `IKitchenPassNotifier`, `ICurrentUser`) y nunca conoce EF Core ni SignalR. | Los handlers se testean con fakes escritos a mano. |
| R3. `Infrastructure` implementa los puertos. El notificador SignalR es genérico sobre el hub (`SignalRKitchenPassNotifier<THub>`) para **no** depender de `Presentation`. | Se respeta la flecha de dependencia sin mover el Hub fuera de la capa de presentación. |
| R4. `Presentation` solo traduce HTTP/WebSocket ⇄ Commands/Queries. Un controller no contiene `if` de negocio. | Acciones de 3 a 6 líneas: mapear request → `ISender.Send` → mapear respuesta. |
| R5. Las referencias entre agregados son **por Id** (`KitchenSession.RecipeId` sin FK a `recipes`). | La sesión es un snapshot inmutable del plan; editar la receta no corrompe un servicio en curso. |

### 2. CQRS lógico (no físico) con MediatR

- **Commands** mutan un agregado y devuelven el DTO mínimo necesario (Id o recurso creado).
- **Queries** leen con `AsNoTracking` y proyectan a DTO. **Misma base de datos**, sin read-model separado, sin event sourcing.
- **Pipeline behaviors:** `ValidationBehavior<TRequest,TResponse>` (FluentValidation) y `LoggingBehavior<TRequest,TResponse>` (duración + nombre del request, sin payload para no loguear datos sensibles).
- El **ticker** de alertas (`KitchenPassTickerService`) despacha `DispatchKitchenAlertsCommand` por el mismo pipeline: hay una sola ruta hacia la lógica de negocio, sea el disparador HTTP, SignalR o el reloj.

### 3. Versión de MediatR: fijada en 12.5.0 (Apache-2.0)

Desde la v13 (julio de 2025) MediatR se distribuye bajo **licencia dual RPL-1.5 / comercial** de Lucky Penny Software, con una edición Community gratuita sujeta a umbral de facturación y **registro de license key**. Para un trabajo académico de código abierto se fija **`MediatR 12.5.0`**, la última versión Apache-2.0, y se bloquea la actualización automática a ≥ 13 en `.github/dependabot.yml`. El acoplamiento a MediatR se limita a `ISender`, `IRequest<T>`, `IRequestHandler<,>` e `IPipelineBehavior<,>`, de modo que reemplazarlo por un mediador propio (≈ 120 líneas) es un cambio mecánico documentado en `docs/plan-evolucion.md`.

## Alternativas consideradas

| Alternativa | Por qué se descartó |
|---|---|
| **Arquitectura en N capas tradicional** (Controllers → Services → Repositories → EF) | La capa "Services" tiende a ser un *anemic domain model*: las reglas (ciclos, ventanas térmicas) terminan repartidas en servicios con dependencias a `DbContext`. Testear la Ruta Crítica exigiría mocks de EF. Es el principal riesgo de calidad que queremos evitar. |
| **Minimal APIs con lógica en los endpoints** | Más rápido el día 1, pero acopla validación, persistencia y reglas en lambdas. Con 20 endpoints y un hub en tiempo real, la duplicación de reglas entre REST y SignalR sería inevitable. Además, el enunciado pide controllers delgados. |
| **Vertical Slice Architecture pura** (una carpeta por feature, sin capas) | Es una opción válida y la organización interna de `Application` ya es por feature (`Recipes/Commands/CreateRecipe/…`). Se descarta como *estructura de solución* porque el dominio (scheduler, máquina de estados) es compartido por varios slices y debe quedar aislado y sin dependencias. |
| **Servicios de aplicación sin mediador** | Viable y con menos indirección. Se elige MediatR por los *pipeline behaviors* (validación y logging transversales sin decoradores manuales) y porque el patrón es un objetivo pedagógico explícito de la materia. |
| **CQRS físico (read DB separada / proyecciones)** | Complejidad operativa injustificada para el volumen esperado (decenas de recetas por chef). Queda en el roadmap si las lecturas del viewer crecen. |

## Consecuencias

**Positivas**
- El 100 % del algoritmo central es testeable sin infraestructura (objetivo ≥ 90 % de cobertura de líneas en `Domain`, ver ADR-003).
- Agregar un nuevo disparador (ej. un comando de voz) implica un nuevo adaptador, no lógica duplicada.
- Las reglas de dependencia hacen evidente, en la revisión de un PR, cualquier violación (un `using Microsoft.EntityFrameworkCore` en `Domain` no compila porque el paquete no está referenciado).

**Negativas / costos aceptados**
- Más archivos por caso de uso (Command + Handler + Validator ≈ 3 archivos). Mitigación: convenciones de carpetas estrictas en la SPEC.
- Indirección de MediatR: el "ir a la definición" desde un controller no lleva al handler. Mitigación: nombres simétricos (`CreateRecipeCommand` ↔ `CreateRecipeCommandHandler`).
- Riesgo de licencia futura de MediatR: mitigado con el pin a 12.5.0 y la regla de Dependabot.

## Verificación de cumplimiento

- `MiseEnPlace.Domain.csproj` no contiene `<PackageReference>` ni `<FrameworkReference>`.
- `MiseEnPlace.Application.csproj` referencia solamente `MediatR`, `FluentValidation`, `FluentValidation.DependencyInjectionExtensions`, `Microsoft.Extensions.Logging.Abstractions` y `Microsoft.Extensions.Options.ConfigurationExtensions` (para `Configure<KitchenPassOptions>(IConfigurationSection)`).
- El test `ArchitectureRulesTests` (UnitTests) inspecciona por reflexión que ningún tipo de `MiseEnPlace.Domain` referencie ensamblados `Microsoft.EntityFrameworkCore*` ni `Microsoft.AspNetCore*`, y que `MiseEnPlace.Application` no referencie `Microsoft.EntityFrameworkCore*` ni `Microsoft.AspNetCore.SignalR*`.
