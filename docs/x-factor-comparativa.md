# X-Factor — Comparativa técnica frente a soluciones existentes

> Análisis arquitectónico y de modelo de datos, no de marketing. Donde una solución existente es **superior** a MiseEnPlace, se dice explícitamente. Las capacidades de terceros se describen según su documentación pública y sus fichas en directorios de software (ver *Fuentes*), consultadas el 2026-12-01; no se tuvo acceso a sus APIs internas.

## 1. Categorías comparadas

| Categoría | Representantes analizados | Qué problema resuelven |
|---|---|---|
| **ERPs / plataformas de gestión gastronómica** | *meez*, *Apicbase* | Estandarización, costeo, escalado, alérgenos, inventario y compras de recetas para equipos y grupos de restaurantes. |
| **Notaciones de receta como diagrama** | *Cooking for Engineers* (notación tabular de Michael Chu, 2004), *Recipe Grid* (biblioteca Python que modela la receta como DAG y la renderiza en tabla) | Hacer visibles las dependencias entre ingredientes y operaciones. |
| **Fichas / canvas de emplatado** | *HappyChef Plating Maker* (ver nota), *MrGarnish*, *Platera* | Diseñar visualmente la presentación del plato antes de cocinar. |
| **Emplatado con IA generativa** | Apps del tipo *AI Food Plating* | Generar ideas visuales de emplatado a partir de ingredientes o de una foto. |

> **Nota de verificación:** no se encontró documentación pública verificable de un producto llamado exactamente *HappyChef Plating Maker*. Para no atribuirle capacidades inventadas, la categoría "fichas de emplatado" se analiza con productos verificables del mismo tipo (*MrGarnish*, *Platera*). Del mismo modo, "*GridRecipe*" se interpreta como *Recipe Grid*, la herramienta de grafos de receta tabulares con documentación pública.

## 2. Tabla de trade-offs

Leyenda: ● soporte nativo y computable · ◐ parcial o solo descriptivo · ○ no soportado · — no aplica.

| Dimensión técnica | meez / Apicbase | Cooking for Engineers / Recipe Grid | Canvas de emplatado (MrGarnish, Platera) | IA generativa de emplatado | **MiseEnPlace** |
|---|---|---|---|---|---|
| Modelo de datos de la receta | Lista estructurada de ingredientes + pasos con texto y multimedia | Árbol/DAG de operaciones (Recipe Grid), tabla HTML (CfE) | Composición visual sin receta asociada | Imagen generada | **DAG tipado** de `CookingStep` + `StepDependency` |
| Dependencias explícitas entre pasos | ◐ (orden secuencial, sub-recetas) | ● (es su razón de ser) | ○ | ○ | ● con validación de aciclicidad y ciclo canónico en el error |
| Duración computable por paso | ◐ (tiempos como dato descriptivo) | ○ | ○ | ○ | ● (segundos enteros, 1..86 400) |
| Temperatura objetivo y **ventana térmica** | ○ (fuera de su alcance; foco en costo y estandarización) | ○ | ○ | ○ | ● `TargetTemperatureCelsius` + `HoldingWindowSeconds` |
| Planificación inversa desde `TargetServeTime` | ○ | ○ | ○ | ○ | ● Ruta Crítica ALAP, O(V log V + E) |
| Detección previa de conflictos térmicos | ○ | ○ | ○ | ○ | ● `thermal-window-violation` con segundos de exceso |
| Coordinación en vivo por estación | ◐ (organización por estación y menús, sin ejecución temporal en tiempo real documentada) | ○ | ○ | ○ | ● SignalR con grupos por sesión y estación |
| Emplatado geométrico (X, Y en mm, capa Z, gramaje, herramienta) | ◐ (fotos y multimedia por paso) | ○ | ◐ (canvas visual; coordenadas no expuestas como contrato) | ○ (píxeles, no geometría) | ● contrato JSON con sistema de coordenadas declarado |
| Acople emplatado ↔ paso que produce el componente | ○ | ○ | ○ | ○ | ● `PlatingElement.SourceStepId` (FK) |
| Determinismo / reproducibilidad | ● (datos estructurados) | ● (compilación determinística) | ◐ | ○ (salida estocástica) | ● (desempate por `Code`, casos dorados versionados) |
| Contrato de integración | ● APIs comerciales y conectores (POS, contabilidad) | ◐ biblioteca Python / HTML estático | ○ | ○ | ● OpenAPI 3.1 + eventos SignalR tipados |
| **Costeo, inventario, compras, alérgenos, nutrición** | **● (fortaleza central)** | ○ | ○ | ○ | ○ (**fuera de alcance**, ver plan de evolución) |
| Escalado de recetas / conversiones de unidades | **●** | ◐ (Recipe Grid reescala cantidades) | ○ | ○ | ○ |
| Versionado y colaboración multiusuario | **●** (recetas con control de versiones) | ◐ (vía Git del usuario) | ◐ (compartir diseños) | ○ | ○ (recortado del Vertical Slice) |
| Madurez operativa (usuarios, soporte, SLA) | **●** | ◐ (proyectos personales / OSS) | ◐ | ◐ | ○ (prototipo académico) |

## 3. Análisis arquitectónico

### 3.1 Frente a meez / Apicbase (ERPs gastronómicos)

Su agregado central es la **receta como unidad económica**: ingredientes con costo, rendimiento y proveedor; el paso de preparación es un contenedor de texto y multimedia para estandarizar la ejecución. Esto es correcto para su problema (margen, merma, compras, cumplimiento) y es **superior a MiseEnPlace en todo ese eje**.

La diferencia es de **semántica del paso**. En MiseEnPlace el paso es un nodo con propiedades computables (`DurationSeconds`, `HoldingWindowSeconds`, `Station`) y aristas explícitas. Eso habilita una función pura `Schedule = f(DAG, T)` que ningún modelo basado en texto puede ofrecer sin reescribir su núcleo. **Conclusión:** no compiten, son complementarios. La integración natural (roadmap) es que MiseEnPlace consuma el catálogo de recetas de un ERP y le agregue la capa temporal y térmica.

### 3.2 Frente a Cooking for Engineers / Recipe Grid (diagramas de flujo)

Son los antecedentes conceptuales más cercanos: *Recipe Grid* incluso modela internamente la receta como **DAG** y la compila a tabla. Su límite es que **el grafo es solo una representación visual**: no hay dimensión temporal (duraciones, horario objetivo), ni restricciones físicas (temperatura, ventana térmica), ni ejecución. Son documentos; MiseEnPlace es un **motor**.

Trade-off honesto: la notación tabular es legible en papel sin software y es excelente como material didáctico estático. El visor de MiseEnPlace (Gantt + plato) cubre el mismo objetivo de legibilidad, pero requiere un navegador.

### 3.3 Frente a canvas de emplatado (MrGarnish, Platera y similares)

Resuelven la **exploración visual** con buena experiencia de usuario (arrastrar, plantillas de plato, comparar variantes), algo que el visor minimalista de MiseEnPlace no intenta igualar. Su límite arquitectónico es que el diseño es un **artefacto gráfico aislado**: no expone un contrato geométrico consumible por otro sistema y no sabe qué paso de la receta produce cada componente ni cuándo estará listo.

MiseEnPlace invierte la prioridad: primero el **contrato** (`PlatingBlueprintDto` con sistema de coordenadas explícito, mm, capa, gramaje y herramienta), después la visualización. Eso permite validar invariantes (ningún elemento fuera del plato) y, a futuro, generar guías de montaje paso a paso o alimentar un proyector sobre la mesada.

### 3.4 Frente a IA generativa de emplatado

Producen **inspiración estocástica en el espacio de píxeles**. Los propios desarrolladores la presentan como referencia creativa cuyo resultado puede variar al llevarlo al plato real. Para un instituto culinario o una brigada, el requisito es el opuesto: **reproducibilidad** (el mismo plato montado igual por cualquier cocinero, en cualquier turno). Un blueprint determinístico y validable cumple ese requisito; una imagen generada no.

Trade-off honesto: la IA generativa es superior en **ideación**. Una evolución razonable es usarla como generador de propuestas que el chef luego **fija** como `PlatingBlueprint` determinístico.

## 4. Síntesis: dónde está el X-Factor

El aporte de MiseEnPlace no es ninguna de sus piezas por separado (los DAG de recetas, los Gantt y los canvas de emplatado ya existen), sino la **unificación en un único modelo computable**:

```
DAG de pasos (tiempo + temperatura)  ──►  Plan inverso por Ruta Crítica  ──►  Ejecución en vivo por estación
            │                                                                        │
            └──────────── SourceStepId ──────► Blueprint geométrico del plato ◄──────┘
```

Ninguna de las categorías analizadas cierra ese ciclo. A la vez, MiseEnPlace es **deliberadamente inferior** en costeo, inventario, escalado, colaboración y madurez, y esos recortes están documentados en `docs/plan-evolucion.md`.

## Fuentes

- meez — ficha y funcionalidades: <https://www.softwareadvice.com/retail/meez-profile> · <https://www.capterra.ca/software/1025237/meez>
- Apicbase — funcionalidades: <https://g2.com/products/https-get-apicbase-com/features> · <https://www.hospitalitynet.org/product/5000185.html>
- Cooking for Engineers — origen de la notación tabular: <https://www.fastcompany.com/91582535/recipe-table-design> · <https://coolinfographics.com/blog/2010/4/26/cooking-for-engineersrecipe-infographics-and-interview.html>
- Recipe Grid — modelo de datos DAG: <https://mossblaser.github.io/recipe_grid/data_model.html> · <https://mossblaser.github.io/recipe_grid>
- MrGarnish: <https://apps.apple.com/ng/app/mrgarnish/id6475150944> · Platera: <https://mwm.ai/apps/platera/6769675970>
- AI Food Plating: <https://apps.apple.com/us/app/ai-food-plating/id6756336960>
