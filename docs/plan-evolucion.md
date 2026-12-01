# Plan de evolución

## 1. Recortes explícitos del Vertical Slice (9 días)

| Recortado | Por qué | Qué queda en su lugar |
|---|---|---|
| **Red social, perfiles públicos, sistema de seguidores** | No contribuye al problema central (sincronización y estandarización); agrega moderación, privacidad y un modelo de autorización con visibilidad pública/privada que multiplica la superficie de BOLA. | Recursos **privados por chef** (`OwnerId`), sin listados públicos. |
| **Versionado inmutable de recetas (tipo Git / Event Sourcing)** | Event Sourcing exige store de eventos, proyecciones y *upcasting*: 3–4 días como mínimo. | Concurrencia optimista (`xmin`) y **snapshot inmutable del plan** dentro de cada `KitchenSession`, que preserva lo que se ejecutó aunque la receta cambie. |
| **Inventario, costeo, compras, alérgenos** | Es el terreno de los ERPs (ver `x-factor-comparativa.md`); competir ahí no aporta diferencial. | Nada. El roadmap prevé integración en lugar de reimplementación. |
| **Identidad real (OIDC), roles de brigada, invitaciones** | Un IdP completo excede el plazo. | JWT propio con `POST /auth/demo-token` (deshabilitado en `Production`) y autorización por propietario. |
| **Re-planificación dinámica en vivo** | Recalcular el plan a mitad del servicio cuando un paso se atrasa requiere un modelo de restricciones más rico (recursos, capacidad de estación). | Alerta `CriticalStepDelayed` con `ProjectedServeTimeUtc`. |
| **Restricciones de recursos** (hornallas, hornos, cocineros por estación) | Convierte el problema de CPM (polinomial) en RCPSP (NP-hard). | Supuesto documentado: capacidad ilimitada por estación. |
| **Escalado horizontal** | Una instancia cubre el uso académico. | Diseño preparado: ticker idempotente, estado en la DB, notificador detrás de un puerto. |
| **Editor visual del blueprint**, i18n, accesibilidad completa del visor | Es trabajo de frontend, no de arquitectura. | Visor SVG de solo lectura y edición por API / Swagger. |

## 2. Roadmap técnico a 3 meses (equipo de 5)

**Equipo:** 1 Tech Lead / backend senior, 2 backend .NET, 1 frontend (TypeScript), 1 QA / DevOps.

| Mes | Objetivo | Entregables técnicos concretos | Responsables |
|---|---|---|---|
| **1 — Producción mínima segura** | Pasar de demo a piloto con un instituto | OIDC con Keycloak (*authorization code* + PKCE en el visor), eliminación del endpoint demo · modelo `Brigade` / `BrigadeMember` con roles (`HeadChef`, `StationCook`, `Instructor`, `Student`) y políticas de autorización por recurso · backplane Redis para SignalR + ticker con *lease* distribuido (`SELECT … FOR UPDATE SKIP LOCKED`) para 2+ réplicas · OpenTelemetry (trazas HTTP/EF/SignalR, métricas de latencia evento → cliente) · reemplazo de MediatR por un mediador interno (≈ 120 líneas) para eliminar el riesgo de licencia | TL + Backend 1 (auth, brigadas) · Backend 2 + DevOps (Redis, lease, OTel) |
| **2 — Planificación avanzada** | Que el plan refleje la cocina real | Restricciones de **capacidad por estación** (heurística de *list scheduling* sobre el plan ALAP, con advertencia cuando no hay óptimo garantizado) · **re-planificación en vivo**: recalcular los offsets del subgrafo pendiente ante un retraso y emitir `ScheduleRevised` · **varios platos por servicio** (una mesa = N recetas convergiendo al mismo `TargetServeTime`) · **división automática de tandas** sugerida ante `thermal-window-violation` · versionado de recetas con tabla `recipe_versions` (snapshots inmutables numerados, sin Event Sourcing completo) | TL + Backend 2 (algoritmos, property-based tests con FsCheck) · Backend 1 (versionado) |
| **3 — Producto y aula** | Valor diferencial para institutos | **Editor visual del blueprint** (SVG con *drag & drop*, *snapping* a grilla de 5 mm) y **Modo Aula**: el docente compara plan versus ejecución real de cada alumno (desvío por paso, violaciones térmicas ocurridas), exportable a CSV/PDF · **integración de catálogo** con un ERP vía importación JSON/CSV de recetas (sin reimplementar costeo) · PWA para tablets de estación con notificaciones sonoras por evento · pruebas de carga con k6 (objetivo: 200 sesiones simultáneas, p95 evento → cliente < 500 ms) | Frontend (editor, PWA) · Backend 1 (Modo Aula, importación) · QA/DevOps (k6, E2E con Playwright) |

**Hitos de control:** fin del mes 1 — piloto con una comisión de un instituto; fin del mes 2 — servicio simulado de 3 platos y 4 estaciones sin intervención manual de tiempos; fin del mes 3 — release `v2.0` con Modo Aula y SLO publicados.
