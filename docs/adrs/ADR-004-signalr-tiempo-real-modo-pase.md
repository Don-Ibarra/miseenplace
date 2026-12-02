# ADR-004 — SignalR para el tiempo real del "Modo Pase / Brigada"

| Campo | Valor |
|---|---|
| **Estado** | Aceptado |
| **Fecha** | 2026-12-01 |
| **Relacionados** | ADR-001, `docs/SPEC-IMPLEMENTACION.md` §4, §7.5 |

## Contexto

Durante una `KitchenSession` en estado `Running`, cada estación de la brigada (`Hot`, `Cold`, `Sauce`, `Pastry`, `Pass`) necesita enterarse **en el segundo correcto** de:

- que debe arrancar un paso (`StepDue`) o que está por hacerlo (`StepUpcoming`);
- que una dependencia suya terminó (`DependencyResolved`);
- que un paso del camino crítico va tarde (`CriticalStepDelayed`) o que un componente terminado está superando su ventana térmica (`HoldingWindowExceeded`).

Requisitos no funcionales:

| Requisito | Valor objetivo |
|---|---|
| Latencia evento → pantalla de la estación | < 1 s (la granularidad del plan es el segundo; el ticker corre cada 1 s) |
| Escala del Vertical Slice | 1 instancia de API; ≤ 20 sesiones simultáneas; ≤ 10 conexiones por sesión |
| Direccionalidad | Mayormente servidor → cliente; cliente → servidor solo para unirse/salir de la sesión |
| Segmentación | Mensajes dirigidos por sesión **y** por estación |
| Autenticación | El mismo JWT que la API REST; autorización por propietario de la sesión |
| Presupuesto | 9 días en total para todo el proyecto; esta pieza no puede consumir más de 1,5 días |

## Opciones evaluadas

| Criterio | Polling HTTP (cada 1 s) | Server-Sent Events | **SignalR (WebSockets + fallback)** | Broker externo (RabbitMQ / Kafka) + gateway WS |
|---|---|---|---|---|
| Latencia típica | 0–1 s + RTT; peor caso ≈ 1 s | < 100 ms | < 100 ms | < 100 ms + salto extra por el gateway |
| Carga en el servidor | 1 request/s × conexión (10 estaciones × 20 sesiones = **200 req/s** en vacío), cada uno con auth + query a la DB | 1 conexión HTTP larga por cliente | 1 conexión persistente por cliente; *keep-alive* cada 15 s | Igual que WS más el broker |
| Segmentación por sesión/estación | Filtrar en cada query | Manual (diccionario de streams en memoria) | **Nativa: `Groups`** | Topics/routing keys + mapeo a conexiones WS (hay que construirlo) |
| Bidireccional | Sí (requests) | No (cliente → servidor requiere otro canal) | **Sí, RPC tipado (`JoinSession`)** | Depende del gateway |
| Reconexión | Implícita | Nativa en `EventSource` | **`withAutomaticReconnect()`** en el cliente JS | Hay que construirla |
| Auth con JWT | Header estándar | `EventSource` no permite headers: token en query o cookie | Token en `access_token` (query) solo para la ruta del hub; soporte nativo en `JwtBearerEvents` | Doble: broker + gateway |
| Contrato tipado en C# | DTOs REST | Manual | **`Hub<IKitchenPassClient>`**: el compilador valida nombres de eventos y payloads | Manual (serialización de mensajes) |
| Escalado horizontal futuro | Trivial (stateless) | Requiere *sticky sessions* + backplane propio | Backplane Redis (`AddStackExchangeRedis`) o Azure SignalR Service: **cambio de configuración, no de código** | Nativo, es su razón de ser |
| Componentes operativos extra | 0 | 0 | **0** (incluido en ASP.NET Core) | +1 o +2 contenedores, monitoreo, persistencia del broker |
| Cliente para el visor | `fetch` | `EventSource` | `@microsoft/signalr` (≈ 50 KB minificado, servido localmente) | Cliente WS + protocolo propio |
| Esfuerzo estimado | 0,5 días | 1 día | **1–1,5 días** | 4–6 días |

## Decisión

Usar **ASP.NET Core SignalR** con un hub fuertemente tipado `KitchenPassHub : Hub<IKitchenPassClient>` mapeado en `/hubs/kitchen-pass`.

Principios de diseño:

1. **SignalR es un canal de *fan-out*, no la fuente de verdad.** Toda mutación de estado (iniciar sesión, iniciar o completar un paso) entra por **REST → MediatR → Domain → DB**. Recién después del `SaveChangesAsync` exitoso el handler invoca `IKitchenPassNotifier`. Un evento nunca anuncia un estado que no se persistió.
2. **El hub es delgado:** expone solo `JoinSession(sessionId, station)` y `LeaveSession(sessionId)`. `JoinSession` valida la propiedad de la sesión con `GetKitchenSessionSnapshotQuery` (anti-BOLA) y devuelve el snapshot actual (`KitchenSessionDto`), de modo que un cliente que se conecta tarde o se reconecta se resincroniza sin pedir un REST adicional.
3. **Alertas por tiempo con un ticker:** `KitchenPassTickerService` (`BackgroundService` con `PeriodicTimer` de 1 s) despacha `DispatchKitchenAlertsCommand`. La decisión de **qué** alertar es lógica de dominio pura (`KitchenSession.CollectDueAlerts(now, …)`), testeable con `FakeTimeProvider`. Cada alerta marca una columna `*NotifiedAtUtc` persistida: **entrega como máximo una vez por alerta**, también tras un reinicio.
4. **Grupos:** `kitchen-session:{sessionId:N}` (toda la sesión) y `kitchen-session:{sessionId:N}:station:{station}` (estación). Los eventos de estación se envían a la estación del paso **y** al grupo `Pass`, porque el chef de pase supervisa todo.
5. **Desacople de capas:** `IKitchenPassNotifier` (puerto en Application) ← `SignalRKitchenPassNotifier<THub>` (Infrastructure, genérico sobre el hub) ← registrado en Presentation con `KitchenPassHub`. Infrastructure no referencia Presentation (ADR-001, R3).
6. **Límites de seguridad:** `[Authorize]` en el hub, `MaximumReceiveMessageSize = 32 KB`, `EnableDetailedErrors = false` fuera de `Development`, `ClientTimeoutInterval = 30 s`, `KeepAliveInterval = 15 s`, y la query `access_token` aceptada **solo** para rutas que empiezan con `/hubs/kitchen-pass`.

## Trade-offs aceptados

| Trade-off | Impacto | Mitigación |
|---|---|---|
| Estado de conexiones en memoria de una instancia | No escala horizontalmente tal cual. | Documentado en el roadmap: backplane Redis + ticker con *lease* distribuido (`SELECT … FOR UPDATE SKIP LOCKED`) en el mes 1 post-entrega. |
| Entrega *at-most-once* | Un cliente desconectado durante un evento no lo recibe. | `JoinSession` devuelve el snapshot completo al reconectar; el estado real siempre está en la DB. |
| Token JWT en query string en el handshake WebSocket | Puede filtrarse en logs de proxies. | Solo en la ruta del hub, tokens de 8 h, sin logging de query strings en la app; en producción, TLS obligatorio. |
| Ticker que consulta sesiones `Running` cada 1 s | Una query por segundo. | Índice parcial `WHERE status = 'Running'`; con ≤ 20 sesiones, costo despreciable. |
| Dependencia del cliente JS de SignalR | Archivo de terceros en `wwwroot`. | Versión fijada y servida desde el mismo origen (CSP `script-src 'self'`), sin CDN. |

## Por qué no las otras opciones

- **Polling:** el requisito de latencia ≤ 1 s obliga a pollear cada 1 s, lo que multiplica requests autenticados y queries a la DB, y aun así se pierden eventos efímeros entre polls si no se modela una cola por cliente.
- **SSE:** es la alternativa más cercana. Se descarta porque la segmentación por grupos, la reconexión con resincronización, el canal cliente → servidor y el escalado con backplane habría que construirlos a mano, y `EventSource` no permite enviar el header `Authorization`.
- **RabbitMQ / Kafka:** resuelven un problema que no tenemos todavía (comunicación entre servicios, durabilidad, *replay*). Igual necesitaríamos un gateway WebSocket hacia el navegador, o sea, SignalR más un broker. Es sobreingeniería explícita para un plazo de 9 días; vuelve a evaluarse si aparece integración con KDS o POS (ver `docs/plan-evolucion.md`).

## Verificación

- Test de integración `KitchenPassHubTests.CompleteStep_NotifiesStepCompletedAndDependencyResolved`: dos `HubConnection` (estaciones `Sauce` y `Pass`) sobre `TestServer`, completar un paso por REST y verificar con `TaskCompletionSource` (timeout de 5 s) la recepción de los eventos esperados en cada grupo.
- Test `KitchenPassHubTests.JoinSession_OtherChefsSession_ThrowsHubException` (BOLA en tiempo real).
- Tests unitarios de `CollectDueAlerts` con `FakeTimeProvider` para `StepUpcoming`, `StepDue`, `CriticalStepDelayed` y `HoldingWindowExceeded`, incluida la idempotencia.
