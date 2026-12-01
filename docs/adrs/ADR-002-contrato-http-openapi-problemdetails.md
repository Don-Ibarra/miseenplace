# ADR-002 — Contrato HTTP: API-First, versionado, OpenAPI 3.1 y ProblemDetails (RFC 9457)

| Campo | Valor |
|---|---|
| **Estado** | Aceptado |
| **Fecha** | 2026-12-01 |
| **Relacionados** | ADR-001, `docs/SPEC-IMPLEMENTACION.md` §7 |

## Contexto

La API tiene tres consumidores con necesidades distintas: el visor `wwwroot/index.html` (JS vanilla), los tests de integración y la cátedra, que evalúa el contrato a través de Swagger. Además, el dominio produce **errores de negocio ricos** (un ciclo con su recorrido exacto, una violación térmica con los segundos excedidos) que deben llegar al cliente en forma **estructurada y estable**, no como strings libres ni stack traces.

## Decisión

### 1. API-First con la SPEC como fuente de verdad

La tabla de endpoints de `docs/SPEC-IMPLEMENTACION.md` §7.3 es el contrato. Se implementa **exactamente** esa tabla (rutas, verbos, status codes). Cualquier cambio de contrato modifica primero la SPEC y luego el código. Los request/response son `record` inmutables en `MiseEnPlace.Presentation/Contracts` (requests HTTP) y `MiseEnPlace.Application/**/Dtos` (respuestas).

### 2. Convenciones REST

| Aspecto | Convención |
|---|---|
| Prefijo y versión | Segmento de URL: `/api/v1/...`. Sin paquete `Asp.Versioning`: una sola versión activa no justifica la dependencia. Un cambio incompatible crea `/api/v2` con controllers nuevos. |
| Recursos | Sustantivos en plural, kebab-case: `recipes`, `kitchen-sessions`. Subrecursos anidados cuando la existencia depende del padre: `/recipes/{recipeId}/steps/{stepId}`. |
| Acciones de máquina de estados | Sub-recursos verbales con `POST`: `/kitchen-sessions/{sessionId}/start`, `/steps/{stepId}/complete`. Se prefieren a `PATCH {status}` porque cada transición tiene precondiciones de dominio distintas. |
| Identificadores | `Guid` v7 (`Guid.CreateVersion7()`), ordenables por tiempo y no enumerables. |
| Fechas | ISO 8601 con offset obligatorio; el servidor normaliza a UTC y responde siempre en `Z`. Sufijo `Utc` en todos los nombres de propiedades de fecha. |
| Duraciones | Enteros en **segundos** con sufijo `Seconds` (`durationSeconds`). No se usa `TimeSpan` en JSON para evitar ambigüedad de formato. |
| Enums | Strings PascalCase (`"Hot"`, `"Running"`), vía `JsonStringEnumConverter`. |
| JSON | camelCase; `UnmappedMemberHandling.Disallow` (propiedades desconocidas → 400, mitiga *mass assignment*); `MaxDepth = 32`; body máximo de 256 KB. |
| Creación | `201 Created` + header `Location` + recurso en el body. |
| Paginación | `?page=1&pageSize=20` (máx. 50). Respuesta `{ items, page, pageSize, totalCount }`. |
| Concurrencia | Columna de sistema `xmin` de PostgreSQL como token optimista en `Recipe` y `KitchenSession`. Un conflicto devuelve `409 concurrency-conflict`. |

### 3. OpenAPI 3.1 nativo de .NET 10

- `Microsoft.AspNetCore.OpenApi` (`AddOpenApi("v1")`) genera el documento **OpenAPI 3.1** en `/openapi/v1.json` (versión por defecto en .NET 10).
- `Swashbuckle.AspNetCore.SwaggerUI` **solo como UI** en `/swagger`, apuntando a ese documento. No se usa el generador de Swashbuckle: una sola fuente de esquema.
- *Document transformer* que agrega el esquema de seguridad `Bearer` (JWT) y el requisito global, excepto en endpoints `[AllowAnonymous]`.
- Comentarios XML (`<GenerateDocumentationFile>true</GenerateDocumentationFile>` en Presentation) para descripciones de operaciones; .NET 10 los incorpora al documento.
- Cada acción declara `[ProducesResponseType]` para **todos** sus status codes, incluido `ProblemDetails` para 4xx/5xx.
- La exposición de `/openapi` y `/swagger` se controla con `OpenApi:Enabled` (`true` en `Development` y `Demo`, `false` en `Production`), según OWASP API9.

### 4. Errores: ProblemDetails (RFC 9457) como único formato

**Todo** error 4xx/5xx responde `Content-Type: application/problem+json`:

```json
{
  "type": "urn:miseenplace:problem:dependency-cycle",
  "title": "La dependencia generaría un ciclo en el grafo de la receta.",
  "status": 422,
  "detail": "Agregar S5 → S3 cierra el ciclo S3 → S4 → S5 → S3.",
  "instance": "/api/v1/recipes/01938f2e-.../dependencies",
  "traceId": "00-4bf92f3577b34da6a3ce929d0e0e4736-00f067aa0ba902b7-01",
  "cycle": ["S3", "S4", "S5", "S3"]
}
```

| Regla | Detalle |
|---|---|
| `type` | URN estable `urn:miseenplace:problem:{code}`. RFC 9457 admite URIs no resolubles; el cliente hace `switch` sobre `type`, nunca sobre `title`. |
| `title` | Texto humano fijo por `type` (en español). |
| `detail` | Específico de la ocurrencia. Nunca incluye stack traces, SQL ni nombres de tablas. |
| Extensiones | Solo datos de negocio tipados y documentados en la SPEC §7.4 (`cycle`, `violations`, `pendingPredecessors`, `earliestFeasibleServeTimeUtc`, `errors`). Siempre `traceId`. |
| Implementación | `IExceptionHandler` (`GlobalExceptionHandler`) + `AddProblemDetails()` + `UseStatusCodePages()` para 404/405 sin body. El challenge de JWT (401) y el rechazo del rate limiter (429) escriben ProblemDetails con `IProblemDetailsService`. |

**Mapa de status codes** (sin ambigüedad entre 400, 409 y 422):

| Status | Significado en esta API |
|---|---|
| `400` | El request está **mal formado o es inválido sin mirar el estado** del sistema: JSON inválido, propiedad desconocida, regla de FluentValidation. Body: `ValidationProblemDetails` con `errors` (claves en camelCase). |
| `401` | Falta token o es inválido. |
| `404` | El recurso no existe **o pertenece a otro chef** (respuesta idéntica para no revelar existencia, OWASP API1). |
| `409` | El request es válido pero **choca con el estado actual**: código de paso duplicado, transición de sesión inválida, paso no listo, conflicto de concurrencia. Reintentar más tarde puede funcionar. |
| `422` | El request es válido pero **viola una invariante de dominio** que no se resuelve esperando: ciclo, violación térmica, elemento fuera del plato, horario de despacho imposible. |
| `413` | El body supera los 256 KB (`payload-too-large`). |
| `429` | Rate limit excedido; incluye `Retry-After`. |
| `500` | Error no controlado: `type` `urn:miseenplace:problem:internal-error`, sin detalle interno; el `traceId` correlaciona con los logs. |

### 5. Validación en dos niveles

1. **FluentValidation (Application):** forma y rangos del input (longitudes, regex de `Code`, rangos de segundos, enums válidos). Se ejecuta en `ValidationBehavior` antes del handler → 400.
2. **Invariantes de dominio (Domain):** reglas que requieren el estado del agregado (aciclicidad, unicidad de `Code`, límites de cardinalidad, geometría del plato) → 409/422. El dominio **revalida** rangos básicos con `Guard` como defensa en profundidad: nunca confía en que la capa superior validó.

## Alternativas consideradas

| Alternativa | Motivo de descarte |
|---|---|
| Formato de error propio `{ success, message }` | No estándar; obliga a documentarlo y los clientes HTTP genéricos no lo entienden. |
| `type` con URL `https://` resoluble | Requiere publicar y mantener páginas de documentación por error; la URN cumple la RFC con costo cero. Puede migrarse más adelante sin romper clientes si se mantiene el sufijo `{code}`. |
| Swashbuckle como generador completo | Duplica el generador nativo de .NET 10 y su soporte de OpenAPI 3.1 es posterior al nativo. |
| `Asp.Versioning.Mvc` | Agrega negociación por header o query que no necesitamos con una sola versión activa. |
| Validar con DataAnnotations | Sin reglas condicionales ni validación de colecciones anidadas (elementos del blueprint) con la misma expresividad; mezcla atributos de presentación en los DTOs de Application. |

## Consecuencias

- **+** El visor JS y los tests usan una única función `handleProblem(response)` que hace `switch` sobre `type`.
- **+** Swagger documenta errores reales con su esquema, no solo los caminos felices.
- **−** Cada nueva excepción de dominio exige una fila en la tabla de mapeo (SPEC §7.4). Mitigación: el test `ProblemDetailsMappingTests` recorre por reflexión todas las subclases de `DomainException` y falla si alguna no tiene mapeo explícito.
