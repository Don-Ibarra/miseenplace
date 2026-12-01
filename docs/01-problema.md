# 01 — Definición del problema

## El problema real

En una brigada profesional, un plato no es una lista de pasos: es **la convergencia sincronizada de varias preparaciones paralelas** (proteína, guarnición, salsa, elementos fríos) que se cocinan en estaciones distintas y deben llegar al pase **en el mismo instante y a su temperatura de servicio**. Los errores más caros de una cocina no son de técnica sino de **sincronización**: una demi-glace que espera 6 minutos fuera del fuego y forma piel, un lomo que reposa de más y baja de 55 °C, un puré que se monta antes de tiempo y se vuelve gomoso. A esto se suma la falta de **estandarización geométrica del emplatado**: la ficha dice "salsear y disponer la guarnición", y cada cocinero lo interpreta distinto.

## A quién afecta

| Actor | Dolor concreto |
|---|---|
| **Escuelas e institutos de gastronomía** | El docente no puede verificar si el alumno *planificó* los tiempos; solo ve el resultado final. La planificación de mise en place se enseña con papel y cálculo mental. |
| **Jefes de cocina / sous-chefs** | Cada plato nuevo exige "calcular hacia atrás" manualmente a qué hora arranca cada partida. El cálculo vive en la cabeza del chef y no es transferible. |
| **Cocineros de partida** | Reciben órdenes verbales ("¡arrancá la salsa!") sin visibilidad de qué depende de ellos ni cuánto margen tienen. |
| **Chef de pase (expeditor)** | Detecta el desfasaje recién cuando un componente llega frío o tarde al pase, cuando ya no se puede corregir. |

## Por qué fallan las soluciones actuales

1. **Recetarios lineales (texto, PDF, fichas técnicas):** modelan la receta como una *secuencia*, pero la realidad es un **grafo de dependencias con ramas paralelas**. La linealidad oculta el camino crítico y no expresa "esto puede hacerse en paralelo con aquello".
2. **ERPs gastronómicos (costeo, inventario, alérgenos):** resuelven bien el problema *económico* de la receta (cuánto cuesta, qué stock consume), pero los pasos de preparación son texto enriquecido o multimedia: **no tienen semántica temporal ni térmica computable**.
3. **Diagramas de flujo estáticos (notación tabular, grafos de receta):** hacen visibles las dependencias, pero **no calculan nada**: no hay duraciones con unidades, ni horario objetivo, ni ventanas térmicas, ni ejecución en vivo.
4. **Apps de emplatado (canvas, IA generativa):** producen inspiración visual, pero **no están acopladas a la receta**: el elemento dibujado no sabe qué paso lo produce ni cuándo estará listo.

## Nuestra propuesta y en qué es superior

**MiseEnPlace** trata la receta como lo que realmente es: un **Grafo Acíclico Dirigido (DAG)** de `CookingStep` con duración, temperatura objetivo y **ventana de estabilidad térmica** (`HoldingWindow`), acoplado a un `PlatingBlueprint` con coordenadas cartesianas (X, Y en mm), capa Z, gramaje y herramienta de montaje, donde **cada elemento del plato referencia el paso que lo produce**.

Sobre ese modelo el dominio ejecuta **planificación inversa por Ruta Crítica**: dado un `TargetServeTime`, calcula el segundo exacto de inicio (`StartOffset`) de cada paso para que todas las ramas converjan juntas, y **rechaza el plan si algún componente esperaría más que su ventana térmica**. Durante el servicio, el **Modo Pase** (SignalR) avisa a cada estación cuándo arrancar, cuándo se liberó una dependencia y cuándo un paso crítico se retrasa.

Mejoras de orden de magnitud, medibles en concreto (no son promesas comerciales):

| Dimensión | Hoy | MiseEnPlace |
|---|---|---|
| Calcular horarios de arranque de un plato de 7 pasos | 10–15 min de cálculo manual, propenso a error | < 50 ms, determinístico y reproducible |
| Detectar que una salsa esperará demasiado | Durante el servicio, cuando ya está fría | Antes de cocinar, como error `thermal-window-violation` |
| Comunicar "arrancá ahora" a una estación | Voz en una cocina con 85 dB | Evento `StepDue` dirigido a esa estación |
| Estandarizar el emplatado | Foto de referencia + interpretación | Contrato JSON con coordenadas en mm, capa y gramaje |
| Evaluar la planificación de un alumno | No es posible objetivamente | Plan versus ejecución real (desvío en segundos por paso) |
