# ADR-003 — Estrategia de testing (TDD sobre el dominio) con xUnit e integración continua con GitHub Actions

| Campo | Valor |
|---|---|
| **Estado** | Aceptado |
| **Fecha** | 2026-12-01 |
| **Relacionados** | ADR-001, `docs/SPEC-IMPLEMENTACION.md` §3, §8, §9 |

## Contexto

El riesgo técnico principal del proyecto es un **error silencioso en el algoritmo de Ruta Crítica**: un `StartOffset` corrido 60 segundos no rompe nada visible, pero invalida la propuesta de valor. El segundo riesgo es de **integración**: mapeo EF Core ↔ PostgreSQL (arrays `uuid[]`, `timestamptz`, `xmin`), serialización ProblemDetails y entrega de eventos SignalR. Con 9 días, la estrategia debe concentrar el esfuerzo donde está el riesgo, no perseguir un porcentaje global de cobertura.

## Decisión

### 1. Pirámide de tests con foco en el dominio

| Nivel | Proyecto | Qué cubre | Herramientas | Presupuesto de tiempo |
|---|---|---|---|---|
| **Unitario — Domain** | `MiseEnPlace.UnitTests/Domain` | DAG (ciclos, autodependencias, duplicados), `CriticalPathScheduler` (casos dorados), ventanas térmicas, geometría del plato, máquina de estados de `KitchenSession`, `CollectDueAlerts` | xUnit, FluentAssertions 7.x | < 2 s la suite completa |
| **Unitario — Application** | `MiseEnPlace.UnitTests/Application` | Handlers con fakes en memoria (`InMemoryRecipeRepository`, `RecordingKitchenPassNotifier`), `ValidationBehavior`, validators | xUnit, `FakeTimeProvider` | < 2 s |
| **Arquitectura** | `MiseEnPlace.UnitTests/Architecture` | Reglas de dependencia (ADR-001) y mapeo completo de excepciones a ProblemDetails (ADR-002) | Reflexión | < 1 s |
| **Integración** | `MiseEnPlace.IntegrationTests` | HTTP de punta a punta contra PostgreSQL real, BOLA, rate limiting, ProblemDetails, SignalR end-to-end | `WebApplicationFactory<Program>`, **Testcontainers.PostgreSql**, `Microsoft.AspNetCore.SignalR.Client` | < 90 s (incluye arranque del contenedor) |

No hay tests de UI del visor: se valida manualmente con el guion de demo del README.

### 2. TDD estricto en el dominio, *test-after* pragmático en el resto

- **Domain:** ciclo *red → green → refactor*. Los **casos dorados A y B** de la SPEC §3.6 se escriben como tests **antes** de implementar `CriticalPathScheduler`. Son la especificación ejecutable: si la SPEC y el test difieren, se corrige primero la SPEC.
- **Application/Presentation:** tests escritos junto con el handler o endpoint, priorizando caminos de error (404 BOLA, 409, 422), que son los que la cátedra y un atacante prueban primero.

### 3. Convenciones de los tests

- Nombre: `Metodo_Escenario_ResultadoEsperado` (ej. `Compute_GoldenCaseA_ReturnsExpectedStartOffsets`).
- Estructura *Arrange / Act / Assert* con comentarios de sección solo si el test supera 15 líneas.
- **Sin mocks dinámicos** (ni Moq ni NSubstitute): fakes escritos a mano en `UnitTests/Fakes`. Son más legibles y evitan tests acoplados a la implementación.
- **Tiempo controlado:** todo código que lee la hora recibe `TimeProvider`; los tests usan `FakeTimeProvider` (`Microsoft.Extensions.TimeProvider.Testing`). Nunca `DateTime.UtcNow` ni `Task.Delay` en los tests de dominio.
- **Determinismo:** el scheduler desempata por `Code` (ordinal); los tests comparan listas ordenadas exactas, no conjuntos.
- **Datos de test con builders:** `RecipeBuilder.GoldenCaseA()`, `RecipeBuilder.GoldenCaseB(holdingWindowSeconds)`.

### 4. Aislamiento en integración sin limpiar la base

Un único contenedor PostgreSQL por ejecución (`ICollectionFixture<PostgresFixture>`). Cada test obtiene un token para un **`chefHandle` único** (`"t-" + Guid.NewGuid().ToString("N")[..12]`). Como **todas** las consultas filtran por `OwnerId` (diseño anti-BOLA), los datos de un test son invisibles para los demás: el aislamiento lo garantiza el mismo mecanismo de seguridad que se está probando. No se necesita Respawn ni recrear el esquema.

### 5. Gate de cobertura acotado

- `coverlet.msbuild` sobre `MiseEnPlace.UnitTests` con `Include=[MiseEnPlace.Domain]*`, `Threshold=90`, `ThresholdType=line`. **El build de CI falla si `Domain` baja de 90 % de líneas.**
- No hay gate global: perseguir cobertura de controllers o de configuración EF no reduce riesgo y consume días.

### 6. Integración continua con GitHub Actions

Workflow `.github/workflows/ci.yml` (contenido exacto en SPEC §9.3), disparado en **cada push a cualquier rama** y en cada pull request a `main`:

| Job | Pasos | Falla si |
|---|---|---|
| `build-test` | checkout → `setup-dotnet` (versión de `global.json`) → `dotnet restore --locked-mode` → `dotnet build -c Release -warnaserror` → tests unitarios con gate de cobertura → tests de integración (Docker está disponible en `ubuntu-latest`, Testcontainers funciona sin configuración extra) → publicar resultados `.trx` como artefacto | Warning de compilación, test rojo, cobertura de Domain < 90 %, lock file desactualizado |
| `compose-smoke` (necesita `build-test`) | `docker compose up --build -d` → esperar `GET /health/ready` = 200 (máx. 120 s) → `docker compose down -v` | La imagen no compila o la API no levanta contra PostgreSQL |

Seguridad de la cadena de suministro en CI: `permissions: contents: read`, lock files de NuGet (`RestorePackagesWithLockFile`), Dependabot semanal para NuGet y GitHub Actions con exclusión de MediatR ≥ 13 y FluentAssertions ≥ 8 por licencia.

### 7. Versiones de herramientas de test

- **xUnit 2.9.x** (estable y con soporte completo de `Microsoft.NET.Test.Sdk` y `WebApplicationFactory`). xUnit v3 se evalúa después de la entrega.
- **FluentAssertions fijado en 7.x**: desde la v8 (enero de 2025) el paquete requiere licencia comercial paga para uso comercial; la línea 7.x sigue bajo Apache-2.0. Aunque este TP es no comercial, se fija 7.x para que el repositorio sea reutilizable sin restricciones de licencia.

## Alternativas consideradas

| Alternativa | Motivo de descarte |
|---|---|
| EF Core InMemory / SQLite para integración | No reproduce `uuid[]`, `timestamptz` ni `xmin`; los bugs de mapeo pasarían a producción. |
| Base PostgreSQL compartida en CI como *service container* | Funciona, pero diverge del entorno local; Testcontainers da la misma experiencia en la notebook y en CI. |
| Moq / NSubstitute | Velocidad inicial mayor, pero los tests verifican llamadas en lugar de comportamiento. Para 5 puertos, los fakes manuales son baratos. |
| Gate de cobertura global del 80 % | Incentiva tests de bajo valor en controllers y configuración. |

## Consecuencias

- **+** El algoritmo central tiene una especificación ejecutable que la cátedra puede leer (casos dorados) y verificar.
- **+** El pipeline detecta en < 5 minutos regresiones de dominio, de mapeo y de despliegue.
- **−** Los tests de integración requieren Docker local. Mitigación: `dotnet test tests/MiseEnPlace.UnitTests` corre sin Docker y cubre el riesgo principal.
- **−** El job `compose-smoke` suma ≈ 2 minutos por push. Se acepta: la entrega exige `docker compose up --build` funcional.
