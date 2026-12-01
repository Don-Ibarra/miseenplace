# MiseEnPlace — IDE / CAD para alta cocina

> Trabajo Práctico Final · **Metodologías y Desarrollos WEB** · UAI
> .NET 10 · Clean Architecture · CQRS (MediatR) · EF Core + PostgreSQL · SignalR · OpenAPI 3.1

## Resumen ejecutivo

En una cocina profesional los errores caros no son de técnica sino de **sincronización**: una salsa que espera fuera del fuego, una proteína que reposa de más, una guarnición que llega fría al pase. MiseEnPlace modela cada receta como un **Grafo Acíclico Dirigido (DAG)** de pasos con duración, estación y **ventana de estabilidad térmica**, acoplado a un **blueprint de emplatado** geométrico (X, Y en mm, capa Z, gramaje y herramienta).

Dado un horario de despacho (`TargetServeTime`), el dominio ejecuta **planificación inversa por Ruta Crítica** y calcula el segundo exacto en que debe arrancar cada rama para que todo converja junto, y **rechaza el plan** si algún componente esperaría más que su ventana térmica. Durante el servicio, el **Modo Pase** (SignalR) avisa en tiempo real a cada estación cuándo arrancar, cuándo se liberó una dependencia y cuándo un paso crítico se retrasa.

Documentación: [Problema](docs/01-problema.md) · [SPEC de implementación](docs/SPEC-IMPLEMENTACION.md) · [ADR-001](docs/adrs/ADR-001-clean-architecture-cqrs.md) · [ADR-002](docs/adrs/ADR-002-contrato-http-openapi-problemdetails.md) · [ADR-003](docs/adrs/ADR-003-estrategia-tdd-xunit-ci.md) · [ADR-004](docs/adrs/ADR-004-signalr-tiempo-real-modo-pase.md) · [Comparativa (X-Factor)](docs/x-factor-comparativa.md) · [Plan de evolución](docs/plan-evolucion.md)

---

## Levantar todo con Docker Compose

**Requisito único:** Docker Engine 24+ con el plugin Compose v2.

```bash
git clone <url-del-repo> miseenplace
cd miseenplace
docker compose up --build
```

Eso es todo. Sin pasos manuales:

1. `postgres` (PostgreSQL 17) arranca en una red interna y **no** se expone al host.
2. `api` espera a que el healthcheck de PostgreSQL esté verde, **aplica las migraciones** y **carga una receta de demo** ("Lomo, puré y demi-glace") para el chef `demo`.
3. Si no se define `JWT_SIGNING_KEY`, la API genera una clave efímera en memoria (los tokens se invalidan al reiniciar; aparece un warning en el log).

| URL | Qué es |
|---|---|
| <http://localhost:8080/> | Visor: plato en SVG, plan Gantt y Modo Pase en vivo |
| <http://localhost:8080/swagger> | Swagger UI |
| <http://localhost:8080/openapi/v1.json> | Documento OpenAPI 3.1 |
| <http://localhost:8080/health/ready> | Readiness (incluye la base de datos) |

**Opcional** — credenciales propias (recomendado fuera de la máquina local):

```bash
cp .env.example .env
# editar .env:
#   POSTGRES_PASSWORD=<valor propio>
#   JWT_SIGNING_KEY=$(openssl rand -base64 32)
docker compose up --build
```

Para detener y borrar los datos: `docker compose down -v`.

### Guion de demo por línea de comandos

```bash
API=http://localhost:8080/api/v1

# 1. Token de demo (endpoint habilitado solo en los entornos Development/Demo)
TOKEN=$(curl -s -X POST $API/auth/demo-token -H 'Content-Type: application/json' \
        -d '{"chefHandle":"demo"}' | jq -r .accessToken)
AUTH="Authorization: Bearer $TOKEN"

# 2. Receta sembrada
RECIPE=$(curl -s -H "$AUTH" "$API/recipes" | jq -r '.items[0].id')

# 3. Blueprint de emplatado (contrato JSON del plato)
curl -s -H "$AUTH" "$API/recipes/$RECIPE/blueprint" | jq

# 4. Plan inverso para servir dentro de 40 minutos (GNU date; en macOS: date -u -v+40M ...)
TARGET=$(date -u -d '+40 minutes' +%Y-%m-%dT%H:%M:%SZ)
curl -s -H "$AUTH" "$API/recipes/$RECIPE/schedule?targetServeTimeUtc=$TARGET" | jq '{planStartUtc, makespanSeconds, criticalPath, isFeasible}'

# 5. Sesión de pase: crear e iniciar
SESSION=$(curl -s -X POST -H "$AUTH" -H 'Content-Type: application/json' "$API/kitchen-sessions" \
          -d "{\"recipeId\":\"$RECIPE\",\"targetServeTimeUtc\":\"$TARGET\"}" | jq -r .id)
curl -s -X POST -H "$AUTH" "$API/kitchen-sessions/$SESSION/start" | jq .status
```

Abrir <http://localhost:8080/>, ingresar como `demo`, unirse a la sesión como estación `Pass` y completar pasos desde el visor o con `POST /kitchen-sessions/{sessionId}/steps/{stepId}/start|complete`: los eventos aparecen en vivo.

### Desarrollo local sin contenedor de la API

```bash
dotnet tool restore
dotnet user-secrets --project src/MiseEnPlace.Presentation set "ConnectionStrings:MiseEnPlace" "Host=localhost;Port=5432;Database=miseenplace;Username=miseenplace;Password=<tu-password>"
dotnet run --project src/MiseEnPlace.Presentation        # entorno Development
dotnet test tests/MiseEnPlace.UnitTests                  # no requiere Docker
dotnet test tests/MiseEnPlace.IntegrationTests           # requiere Docker (Testcontainers)
```

---

## Arquitectura

### Capas y regla de dependencia

```mermaid
flowchart TB
    subgraph Presentation["MiseEnPlace.Presentation"]
        CTRL["Controllers delgados<br/>(REST /api/v1)"]
        HUB["KitchenPassHub<br/>(/hubs/kitchen-pass)"]
        MW["GlobalExceptionHandler · ProblemDetails<br/>Rate limiting · Security headers"]
        WWW["wwwroot/index.html<br/>(SVG + cliente SignalR)"]
    end
    subgraph Infrastructure["MiseEnPlace.Infrastructure"]
        EF["MiseEnPlaceDbContext<br/>Repositorios · Migraciones"]
        NOTIF["SignalRKitchenPassNotifier#lt;THub#gt;"]
        TICK["KitchenPassTickerService<br/>(BackgroundService, 1 s)"]
        JWT["DemoTokenIssuer · SigningKeyProvider"]
    end
    subgraph Application["MiseEnPlace.Application"]
        CQRS["Commands / Queries<br/>(MediatR)"]
        VAL["ValidationBehavior<br/>(FluentValidation)"]
        PORTS["Puertos: IRecipeRepository · IKitchenSessionRepository<br/>IUnitOfWork · IKitchenPassNotifier · ICurrentUser"]
    end
    subgraph Domain["MiseEnPlace.Domain (sin dependencias)"]
        AGG["Recipe · CookingStep · StepDependency<br/>PlatingBlueprint · PlatingElement · KitchenSession"]
        CPM["DagValidator · CriticalPathScheduler"]
    end

    Presentation --> Application
    Presentation --> Infrastructure
    Infrastructure --> Application
    Application --> Domain
    EF -. implementa .-> PORTS
    NOTIF -. implementa .-> PORTS
    PG[("PostgreSQL 17")]
    EF --> PG
```

### Flujo: completar un paso durante el servicio

```mermaid
sequenceDiagram
    autonumber
    participant S as Estación Sauce (visor)
    participant P as Estación Pass (visor)
    participant API as KitchenSessionsController
    participant M as MediatR
    participant D as KitchenSession (Domain)
    participant DB as PostgreSQL
    participant N as IKitchenPassNotifier
    participant H as KitchenPassHub

    S->>H: JoinSession(sessionId, "Sauce")
    P->>H: JoinSession(sessionId, "Pass")
    S->>API: POST /kitchen-sessions/{id}/steps/{S1}/complete
    API->>M: CompleteSessionStepCommand
    M->>D: CompleteStep(S1, now)
    D-->>M: StepCompletionResult(unblocked: [S7])
    M->>DB: SaveChangesAsync (xmin)
    M->>N: StepCompleted, DependencyResolved(S7)
    N->>H: Groups(session) / Groups(station:Pass)
    H-->>S: StepCompleted
    H-->>P: StepCompleted + DependencyResolved(S7)
    API-->>S: 200 ScheduledStepDto
```

### Flujo: alertas por tiempo

```mermaid
flowchart LR
    T["PeriodicTimer 1 s"] --> C["DispatchKitchenAlertsCommand"]
    C --> R["ListRunningAsync()"]
    R --> A["KitchenSession.CollectDueAlerts(now)<br/>(dominio puro, idempotente)"]
    A --> SV["SaveChanges (*NotifiedAtUtc)"]
    SV --> E["StepUpcoming · StepDue<br/>CriticalStepDelayed · HoldingWindowExceeded"]
```

### Algoritmo central (resumen)

1. **Validación del DAG**: BFS al agregar cada arista (rechaza ciclos con el recorrido exacto) y Kahn como defensa en profundidad.
2. **Pasada hacia adelante** (ES/EF) → `Makespan = L`; `PlanStart = T − L`.
3. **Pasada hacia atrás ALAP** (LS/LF): cada paso termina exactamente cuando lo consume su sucesor → todas las ramas convergen en `T`.
4. **Ventanas térmicas**: por cada arista `v → s`, `espera = LS(s) − LF(v)`; si `espera > HoldingWindow(v)` el plan es infeasible.
5. **Camino crítico**: pasos con holgura 0.

Fórmulas, pseudocódigo y casos dorados: [SPEC §3](docs/SPEC-IMPLEMENTACION.md#3-algoritmo-validación-de-dag-y-ruta-crítica-inversa).

---

## Endpoints principales

Todos bajo `/api/v1`, con JWT Bearer salvo 🔓. Los errores son `application/problem+json` (RFC 9457).

| Verbo | Ruta | Descripción | Éxito |
|---|---|---|---|
| POST | `/auth/demo-token` 🔓 | Token de demo para un `chefHandle` (solo Development/Demo) | 200 |
| GET | `/recipes?page=&pageSize=` | Recetas del chef (paginado) | 200 |
| POST | `/recipes` | Crear receta | 201 |
| GET · PUT · DELETE | `/recipes/{recipeId}` | Detalle · actualizar · eliminar | 200 · 200 · 204 |
| POST | `/recipes/{recipeId}/steps` | Agregar paso de cocción | 201 |
| PUT · DELETE | `/recipes/{recipeId}/steps/{stepId}` | Actualizar · eliminar paso | 200 · 204 |
| POST | `/recipes/{recipeId}/dependencies` | Agregar dependencia (rechaza ciclos con 422) | 201 |
| DELETE | `/recipes/{recipeId}/dependencies/{dependencyId}` | Eliminar dependencia | 204 |
| GET | `/recipes/{recipeId}/schedule?targetServeTimeUtc=` | Plan inverso por Ruta Crítica | 200 |
| GET · PUT | `/recipes/{recipeId}/blueprint` | Contrato JSON del `PlatingBlueprint` · reemplazarlo | 200 · 200 |
| POST | `/kitchen-sessions` | Crear sesión de pase (valida factibilidad) | 201 |
| GET | `/kitchen-sessions/{sessionId}` | Estado de la sesión | 200 |
| POST | `/kitchen-sessions/{sessionId}/start` | Iniciar servicio | 200 |
| POST | `/kitchen-sessions/{sessionId}/steps/{stepId}/start` | Iniciar un paso | 200 |
| POST | `/kitchen-sessions/{sessionId}/steps/{stepId}/complete` | Completar un paso | 200 |
| POST | `/kitchen-sessions/{sessionId}/cancel` | Cancelar | 200 |

Contrato completo con request/response y errores: [SPEC §7.3](docs/SPEC-IMPLEMENTACION.md#73-endpoints-rest-contrato).

## Tiempo real: `KitchenPassHub` (`/hubs/kitchen-pass`)

**Cliente → servidor:** `JoinSession(sessionId, station)` → devuelve el snapshot `KitchenSessionDto` · `LeaveSession(sessionId)`.
Estaciones: `Hot` (Fuegos), `Cold` (Cuarto frío), `Sauce` (Salsas), `Pastry` (Pastelería), `Pass` (Pase, que recibe todos los eventos de estación).

| Evento | Cuándo | Destino |
|---|---|---|
| `SessionStarted` | La sesión pasa a `Running` | Toda la sesión |
| `StepUpcoming` | Faltan ≤ 60 s para el inicio planificado | Estación del paso + Pass |
| `StepDue` | Llegó el inicio planificado (incluye `blockedByStepCodes`) | Estación del paso + Pass |
| `StepStarted` | Un cocinero inició el paso (incluye desvío en segundos) | Estación del paso + Pass |
| `StepCompleted` | Un paso terminó | Toda la sesión |
| `DependencyResolved` | Un sucesor quedó con todos sus predecesores terminados | Estación del sucesor + Pass |
| `CriticalStepDelayed` | Un paso crítico no arrancó tras 30 s de tolerancia | Toda la sesión |
| `HoldingWindowExceeded` | Una salida terminada superó su ventana térmica sin ser consumida | Estación productora + Pass |
| `SessionCompleted` | Terminó el último paso (incluye desvío respecto de `TargetServeTime`) | Toda la sesión |
| `SessionCancelled` | La sesión se canceló | Toda la sesión |

Payloads exactos: [SPEC §7.5](docs/SPEC-IMPLEMENTACION.md#75-kitchenpasshub-signalr).

---

## Checklist de seguridad — OWASP API Security Top 10 (2023)

| # | Riesgo | Control aplicado | Dónde | Verificación |
|---|---|---|---|---|
| API1 | **Broken Object Level Authorization (BOLA / IDOR)** | Todo acceso a recursos de usuario pasa por `GetForOwnerAsync(id, chefId)`; no existe lectura por Id sin dueño. Recurso ajeno ⇒ **404 idéntico a inexistente**. Ids `Guid` v7 no secuenciales. `JoinSession` valida propiedad antes de unir al grupo. | Repositorios, handlers, `KitchenPassHub` | `SecurityTests.GetRecipe_OfAnotherChef_Returns404`, `StartSession_OfAnotherChef_Returns404`, `KitchenPassHubTests.JoinSession_OtherChefsSession_ThrowsHubException` |
| API2 | **Broken Authentication** | JWT HS256 con validación de issuer, audience, lifetime y firma; `ClockSkew` 30 s; clave ≥ 256 bits **solo** por variable de entorno; *fail fast* en Production sin clave; endpoint de demo **no mapeado** fuera de Development/Demo y con rate limit propio (10/min/IP). | `AddAuthentication`, `SigningKeyProvider`, `DemoAuthController` | `AnyApiEndpoint_WithoutToken_Returns401ProblemDetails`, `DemoToken_WhenDisabled_Returns404`, `Connect_WithoutToken_IsRejected` |
| API3 | **Broken Object Property Level Authorization** | Requests como `record` explícitos (sin binding a entidades); `UnmappedMemberHandling.Disallow` rechaza propiedades desconocidas (*mass assignment*); `OwnerId` y fechas de auditoría nunca vienen del cliente; DTOs de respuesta sin campos internos (`OwnerId`, `xmin`). | `Contracts/`, opciones JSON, DTOs | `Post_UnknownJsonProperty_Returns400` |
| API4 | **Unrestricted Resource Consumption** | Rate limiting por usuario/IP (120 req/min); body máx. 256 KB; JSON `MaxDepth 32`; paginación con `pageSize ≤ 50`; límites de dominio (200 pasos, 500 dependencias, 100 elementos); mensajes de SignalR ≤ 32 KB; algoritmo O(V log V + E) acotado. | `RateLimitingSetup`, Kestrel, `DomainLimits` | `RateLimit_ExceedsPermit_Returns429WithRetryAfter`, `Body_Over256KB_Returns413`, `AddStep_Exceeds200_ThrowsRecipeLimitExceeded` |
| API5 | **Broken Function Level Authorization** | `FallbackPolicy = RequireAuthenticatedUser`: todo endpoint es privado salvo `[AllowAnonymous]` explícito (demo-token, health, OpenAPI). El ticker usa `ListRunningAsync` sin dueño **solo** como proceso interno, sin exposición HTTP. | `AddAuthorization`, controllers | `AnyApiEndpoint_WithoutToken_Returns401ProblemDetails` |
| API6 | **Unrestricted Access to Sensitive Business Flows** | Las transiciones de sesión validan precondiciones de dominio (no se puede completar un paso no iniciado ni iniciar uno con predecesores pendientes); concurrencia optimista evita doble procesamiento; rate limit sobre el flujo de emisión de tokens. | `KitchenSession`, `xmin` | `StartStep_BeforePredecessorDone_Returns409StepNotReady`, `Concurrency_TwoCompletesSameStep_OneReturns409` |
| API7 | **Server-Side Request Forgery** | La API **no** realiza requests salientes basados en input del usuario (sin URLs, webhooks ni descargas). Superficie SSRF nula por diseño. | — | Revisión de código: ningún `HttpClient` en la solución |
| API8 | **Security Misconfiguration** | Headers: CSP estricta (`script-src 'self'`, sin inline en el visor), `nosniff`, `X-Frame-Options DENY`, `Referrer-Policy`, `Permissions-Policy`, `COOP`; `no-store` en `/api`; sin header `Server`; HSTS fuera de Development; ProblemDetails sin stack traces; `EnableDetailedErrors` de SignalR solo en Development; contenedor **no root**, `read_only`, `no-new-privileges`; PostgreSQL sin puerto expuesto; sin CORS (mismo origen). | `SecurityHeadersMiddleware`, `GlobalExceptionHandler`, `Dockerfile`, `docker-compose.yml` | `Responses_IncludeSecurityHeaders`, job `compose-smoke` |
| API9 | **Improper Inventory Management** | Una única versión pública (`/api/v1`) documentada en OpenAPI 3.1; Swagger/OpenAPI deshabilitables por configuración (`OpenApi:Enabled=false` en Production); endpoint de demo inventariado y condicionado por entorno; la SPEC es la fuente de verdad del contrato. | `Program.cs`, `docs/SPEC-IMPLEMENTACION.md` | Revisión del documento `/openapi/v1.json` contra SPEC §7.3 |
| API10 | **Unsafe Consumption of APIs** | Sin APIs de terceros en runtime. Cadena de suministro: versiones centralizadas, **lock files** con `--locked-mode` en CI y Docker, Dependabot semanal, pins por licencia (MediatR 12.5.0, FluentAssertions 7.x), cliente SignalR JS servido localmente (sin CDN). | `Directory.Packages.props`, `ci.yml`, `dependabot.yml` | CI falla si el lock file está desactualizado |

**Secretos:** `appsettings*.json` no contienen secretos. La cadena de conexión y la clave JWT llegan por variables de entorno (`.env`, en `.gitignore`) o por *user-secrets* en desarrollo. La contraseña por defecto de PostgreSQL en `docker-compose.yml` es **solo para uso local** y la base no es accesible desde fuera de la red interna de Compose.

---

## Estructura del repositorio

```
src/
  MiseEnPlace.Domain/          Entidades, value objects, excepciones, Ruta Crítica (sin dependencias)
  MiseEnPlace.Application/     Commands/Queries (MediatR), DTOs, validators, puertos
  MiseEnPlace.Infrastructure/  EF Core + PostgreSQL, repositorios, SignalR notifier, ticker, JWT
  MiseEnPlace.Presentation/    Controllers, KitchenPassHub, ProblemDetails, OpenAPI, wwwroot
tests/
  MiseEnPlace.UnitTests/       Dominio (casos dorados), handlers, reglas de arquitectura
  MiseEnPlace.IntegrationTests/ WebApplicationFactory + Testcontainers PostgreSQL + SignalR
docs/                          Problema, ADRs, SPEC, comparativa, plan de evolución
```

## Integración continua

`.github/workflows/ci.yml` corre en cada push: restore con lock files → build con warnings como errores → tests unitarios con **gate de cobertura ≥ 90 % en Domain** → tests de integración con Testcontainers → *smoke test* de `docker compose up --build` contra `/health/ready`. Detalle en [ADR-003](docs/adrs/ADR-003-estrategia-tdd-xunit-ci.md).
