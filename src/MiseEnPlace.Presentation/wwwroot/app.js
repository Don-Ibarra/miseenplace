'use strict';

// Visor de MiseEnPlace (SPEC §7.8): JS vanilla compatible con la CSP estricta. Nunca se toca element.style:
// el estado visual va por clases y aria-*, y los gráficos son SVG con atributos geométricos.
(() => {
  const API = '/api/v1';
  const HUB_PATH = '/hubs/kitchen-pass';
  const SVG_NS = 'http://www.w3.org/2000/svg';
  const PROBLEM_PREFIX = 'urn:miseenplace:problem:';
  const DEMO_HANDLE = 'demo';
  const DEFAULT_LEAD_MINUTES = 50;
  const STATIONS = ['Sauce', 'Hot', 'Cold', 'Pastry', 'Pass'];
  const LOCAL_ECHO_MS = 5000;

  // El token vive solo en memoria: no se persiste en localStorage ni en cookies.
  const state = {
    token: null,
    chefHandle: null,
    recipes: [],
    recipe: null,
    blueprint: null,
    pinnedElementId: null,
    targetIso: null,
    scheduledFor: null,
    session: null,
    station: 'Pass',
    connection: null,
    joinedSessionId: null,
    liveState: 'offline',
    localActions: new Map(),
    toastTimer: null,
  };

  const $ = (id) => document.getElementById(id);

  function el(tag, attrs = {}, children = []) {
    const node = document.createElement(tag);
    setAttrs(node, attrs);
    append(node, children);
    return node;
  }

  function svg(tag, attrs = {}, children = []) {
    const node = document.createElementNS(SVG_NS, tag);
    setAttrs(node, attrs);
    append(node, children);
    return node;
  }

  function setAttrs(node, attrs) {
    for (const [key, value] of Object.entries(attrs)) {
      if (value === null || value === undefined || value === false) continue;
      if (key === 'text') node.textContent = String(value);
      else if (key === 'onClick') node.addEventListener('click', value);
      else node.setAttribute(key, value === true ? '' : String(value));
    }
  }

  function append(node, children) {
    for (const child of [].concat(children)) {
      if (child === null || child === undefined || child === false) continue;
      node.append(child instanceof Node ? child : document.createTextNode(String(child)));
    }
  }

  function clear(node) {
    while (node.firstChild) node.removeChild(node.firstChild);
  }

  // Reinicia una animación CSS de una sola pasada (la lectura de offsetWidth fuerza el reflow).
  function flash(node) {
    if (!node) return;
    node.classList.remove('flash');
    void node.offsetWidth;
    node.classList.add('flash');
  }

  // ---------------------------------------------------------------- formatos

  const timeFormat = new Intl.DateTimeFormat('es-AR', { hour: '2-digit', minute: '2-digit', second: '2-digit', hourCycle: 'h23' });
  const shortTimeFormat = new Intl.DateTimeFormat('es-AR', { hour: '2-digit', minute: '2-digit', hourCycle: 'h23' });
  const dateFormat = new Intl.DateTimeFormat('es-AR', { weekday: 'short', day: '2-digit', month: '2-digit' });
  const fmtTime = (iso) => (iso ? timeFormat.format(new Date(iso)) : '—');
  const fmtHm = (iso) => (iso ? shortTimeFormat.format(new Date(iso)) : '—');
  const fmtMm = (value) => `${Number(value).toFixed(1)} mm`;

  function fmtDuration(seconds) {
    const h = Math.floor(seconds / 3600);
    const m = Math.floor((seconds % 3600) / 60);
    const s = seconds % 60;
    if (h > 0) return `${h} h ${String(m).padStart(2, '0')} min`;
    return s === 0 ? `${m} min` : `${m} min ${s} s`;
  }

  function fmtClock(totalSeconds) {
    const abs = Math.abs(totalSeconds);
    const h = Math.floor(abs / 3600);
    const m = Math.floor((abs % 3600) / 60);
    const s = abs % 60;
    const pad = (n) => String(n).padStart(2, '0');
    return h > 0 ? `${h}:${pad(m)}:${pad(s)}` : `${pad(m)}:${pad(s)}`;
  }

  function fmtRelative(iso) {
    const minutes = Math.round((new Date(iso).getTime() - Date.now()) / 60000);
    if (minutes === 0) return 'ahora';
    return minutes > 0 ? `en ${minutes} min` : `hace ${-minutes} min`;
  }

  const TOOL_LABELS = {
    Spoon: 'cuchara', Tweezers: 'pinza', SqueezeBottle: 'biberón', RingMold: 'aro',
    OffsetSpatula: 'espátula acodada', Brush: 'pincel', Hand: 'mano',
  };
  const SHAPE_LABELS = { Dot: 'Punto', Circle: 'Círculo', Quenelle: 'Quenelle', Swoosh: 'Swoosh' };
  const SESSION_STATUS = { Planned: 'Planificada', Running: 'En servicio', Completed: 'Completada', Cancelled: 'Cancelada' };

  const stationBadge = (station) => el('span', { class: `station station-${station}`, text: station });
  const codeChip = (code, extra = '') => el('span', { class: `code-chip ${extra}`.trim(), text: code });

  // ---------------------------------------------------------------- errores

  class ProblemError extends Error {
    constructor(problem, code, detail) {
      super(problem.title || 'Error');
      this.problem = problem;
      this.code = code;
      this.detail = detail;
    }
  }

  function describeViolation(v) {
    return `${v.stepCode} espera ${fmtDuration(v.waitSeconds)} a ${v.consumerStepCode} ` +
      `(ventana ${fmtDuration(v.holdingWindowSeconds)}, excede ${fmtDuration(v.excessSeconds)})`;
  }

  async function handleProblem(response, quiet) {
    let problem;
    try {
      problem = await response.json();
    } catch {
      problem = { status: response.status, title: `Error HTTP ${response.status}` };
    }

    const code = (problem.type || '').startsWith(PROBLEM_PREFIX) ? problem.type.slice(PROBLEM_PREFIX.length) : '';
    let detail = problem.detail || '';
    switch (code) {
      case 'unauthorized':
        logout('La sesión expiró o el token no es válido: volvé a entrar.');
        break;
      case 'validation-failed':
        detail = Object.entries(problem.errors || {})
          .map(([field, messages]) => `${field || 'request'}: ${messages.join(' ')}`)
          .join(' · ') || detail;
        break;
      case 'dependency-cycle':
        detail = `${detail} Ciclo: ${(problem.cycle || []).join(' → ')}`;
        break;
      case 'thermal-window-violation':
        detail = `${detail} ${(problem.violations || []).map(describeViolation).join(' · ')}`;
        break;
      case 'target-serve-time-too-soon':
        if (problem.earliestFeasibleServeTimeUtc) {
          detail = `${detail} Despacho más temprano posible: ${fmtHm(problem.earliestFeasibleServeTimeUtc)}.`;
        }
        break;
      case 'step-not-ready':
      case 'invalid-step-state':
      case 'invalid-session-state':
      case 'concurrency-conflict':
        refreshSession();
        break;
      case 'rate-limit-exceeded':
        detail = `${detail} Reintentá en ${response.headers.get('Retry-After') || 'unos'} segundos.`;
        break;
      default:
        break;
    }

    if (!quiet) showProblem(problem.title || `Error HTTP ${response.status}`, detail);
    throw new ProblemError(problem, code, detail);
  }

  function showProblem(title, detail) {
    $('problem-title').textContent = title;
    $('problem-detail').textContent = detail || '';
    $('problem').hidden = false;
  }

  function hideProblem() {
    $('problem').hidden = true;
  }

  function reportUnexpected(error) {
    if (!(error instanceof ProblemError)) {
      showProblem('No se pudo completar la operación.', error && error.message ? error.message : String(error));
    }
  }

  async function api(method, path, body, { quiet = false } = {}) {
    const headers = { Accept: 'application/json' };
    if (state.token) headers.Authorization = `Bearer ${state.token}`;
    if (body !== undefined) headers['Content-Type'] = 'application/json';

    const response = await fetch(API + path, {
      method,
      headers,
      body: body === undefined ? undefined : JSON.stringify(body),
    });
    if (!response.ok) return handleProblem(response, quiet);
    if (!quiet) hideProblem();
    return response.status === 204 ? null : response.json();
  }

  // ---------------------------------------------------------------- acceso

  async function loginAs(chefHandle) {
    try {
      await stopConnection();
      const token = await api('POST', '/auth/demo-token', { chefHandle });
      state.token = token.accessToken;
      state.chefHandle = chefHandle;
      state.session = null;
      $('chef-name').textContent = chefHandle;
      $('chef-chip').hidden = false;
      $('welcome').hidden = true;
      $('main').hidden = false;
      resetRecipe();
      await loadRecipes();
      // Nunca una pantalla vacía: se abre la primera receta disponible.
      if (state.recipes.length > 0) await selectRecipe(state.recipes[0].id);
      else $('recipe-loading').hidden = true;
    } catch (error) {
      reportUnexpected(error);
    }
  }

  function logout(message) {
    state.token = null;
    state.session = null;
    stopConnection().catch(() => {});
    $('main').hidden = true;
    $('chef-chip').hidden = true;
    $('welcome').hidden = false;
    if (message) showProblem('Sesión cerrada', message);
  }

  // ---------------------------------------------------------------- recetas

  async function loadRecipes() {
    const page = await api('GET', '/recipes?page=1&pageSize=50');
    state.recipes = page.items;
    const list = $('recipe-list');
    clear(list);
    $('recipe-empty').hidden = page.items.length > 0;
    for (const recipe of page.items) {
      const button = el('button', {
        type: 'button',
        'data-id': recipe.id,
        'aria-current': state.recipe && state.recipe.id === recipe.id ? 'true' : 'false',
        onClick: () => selectRecipe(recipe.id).catch(reportUnexpected),
      }, [
        recipe.name,
        el('small', { text: `${recipe.stepCount} pasos · ${recipe.servings} porciones${recipe.hasBlueprint ? ' · con plano' : ''}` }),
      ]);
      list.append(el('li', {}, button));
    }
  }

  function resetRecipe() {
    state.recipe = null;
    state.blueprint = null;
    state.scheduledFor = null;
    $('recipe-detail').hidden = true;
    $('recipe-loading').hidden = false;
  }

  async function selectRecipe(recipeId) {
    await stopConnection();
    const recipe = await api('GET', `/recipes/${recipeId}`);
    state.recipe = recipe;
    state.session = null;
    state.scheduledFor = null;
    state.pinnedElementId = null;

    for (const button of $('recipe-list').querySelectorAll('button')) {
      button.setAttribute('aria-current', button.dataset.id === recipeId ? 'true' : 'false');
    }

    $('recipe-loading').hidden = true;
    $('recipe-detail').hidden = false;
    $('recipe-name').textContent = recipe.name;
    $('recipe-description').textContent = recipe.description || '';
    renderSteps(recipe);
    resetSchedule();
    clear($('event-log'));
    $('event-empty').hidden = false;
    renderPass();
    await loadBlueprint(recipe);
    if (currentView() === 'schedule') await ensureSchedule();
  }

  // Ruta crítica estática (sin horario): camino más largo del DAG de dependencias, para los KPIs de la receta.
  function analyzeRecipe(recipe) {
    const byId = new Map(recipe.steps.map((s) => [s.id, s]));
    const preds = new Map(recipe.steps.map((s) => [s.id, []]));
    for (const d of recipe.dependencies) preds.get(d.successorStepId)?.push(d.predecessorStepId);

    const finish = new Map();
    const via = new Map();
    const visit = (id) => {
      if (finish.has(id)) return finish.get(id);
      finish.set(id, 0);
      let best = 0;
      let bestPred = null;
      for (const p of preds.get(id) || []) {
        const f = visit(p);
        if (f > best) { best = f; bestPred = p; }
      }
      const total = best + byId.get(id).durationSeconds;
      finish.set(id, total);
      via.set(id, bestPred);
      return total;
    };

    let makespan = 0;
    let last = null;
    for (const s of recipe.steps) {
      const f = visit(s.id);
      if (f > makespan) { makespan = f; last = s.id; }
    }
    const path = [];
    for (let id = last; id; id = via.get(id)) path.unshift(id);
    return { makespan, critical: new Set(path), pathCodes: path.map((id) => byId.get(id).code) };
  }

  function renderSteps(recipe) {
    const analysis = analyzeRecipe(recipe);
    const stations = STATIONS.filter((st) => recipe.steps.some((s) => s.station === st));

    $('kpi-steps').textContent = String(recipe.steps.length);
    $('kpi-stations').textContent = String(stations.length);
    const badges = $('kpi-station-badges');
    clear(badges);
    for (const st of stations) badges.append(stationBadge(st));
    $('kpi-critical').textContent = fmtDuration(analysis.makespan);
    $('kpi-critical-path').textContent = analysis.pathCodes.join(' → ');
    $('kpi-servings').textContent = String(recipe.servings);

    const list = $('step-list');
    clear(list);
    for (const step of recipe.steps) {
      const predecessors = recipe.dependencies
        .filter((d) => d.successorStepId === step.id)
        .map((d) => d.predecessorCode);
      const critical = analysis.critical.has(step.id);

      list.append(el('li', { class: `step-card${critical ? ' is-critical' : ''}` }, [
        codeChip(step.code, 'step-code'),
        el('div', {}, [
          el('div', { class: 'op-top' }, [
            el('span', { class: 'step-title', text: step.name }),
            critical ? el('span', { class: 'tag tag-critical', text: 'Ruta crítica' }) : null,
          ]),
          el('div', { class: 'step-meta' }, [
            stationBadge(step.station),
            metric('Ejecución', fmtDuration(step.durationSeconds)),
            metric('Ventana térmica', fmtDuration(step.holdingWindowSeconds)),
            step.targetTemperatureCelsius !== null && step.targetTemperatureCelsius !== undefined
              ? metric('Temp.', `${step.targetTemperatureCelsius} °C`) : null,
          ]),
          step.instructions ? el('p', { class: 'step-instructions', text: step.instructions }) : null,
        ]),
        el('div', { class: 'step-deps' }, predecessors.length
          ? [el('span', { class: 'metric-k', text: 'Depende de' }), ...predecessors.map((c) => el('span', { class: 'dep-chip', text: c }))]
          : [el('span', { class: 'metric-k', text: 'Sin dependencias' })]),
      ]));
    }
  }

  function metric(label, value) {
    return el('span', { class: 'metric' }, [
      el('span', { class: 'metric-k', text: label }),
      el('span', { class: 'metric-v', text: value }),
    ]);
  }

  // ---------------------------------------------------------------- plano de emplatado

  async function loadBlueprint(recipe) {
    clear($('plating-svg'));
    clear($('plating-layers'));
    renderInspector(null);
    state.blueprint = null;
    $('plating-empty').hidden = recipe.hasBlueprint;
    $('plating-content').hidden = !recipe.hasBlueprint;
    if (!recipe.hasBlueprint) return;

    state.blueprint = await api('GET', `/recipes/${recipe.id}/blueprint`);
    renderBlueprint(state.blueprint);
  }

  function renderBlueprint(blueprint) {
    const canvas = $('plating-svg');
    clear(canvas);
    const half = blueprint.plateDiameterMm / 2;
    const extent = half + 26;
    canvas.setAttribute('viewBox', `${-extent} ${-extent} ${extent * 2} ${extent * 2}`);

    // Grilla milimétrica cada 20 mm.
    const grid = svg('g', { class: 'cad-grid', 'aria-hidden': 'true' });
    for (let v = -Math.floor(extent / 20) * 20; v <= extent; v += 20) {
      grid.append(svg('line', { class: 'cad-grid-line', x1: v, y1: -extent, x2: v, y2: extent }));
      grid.append(svg('line', { class: 'cad-grid-line', x1: -extent, y1: v, x2: extent, y2: v }));
    }
    canvas.append(grid);

    canvas.append(blueprint.plateShape === 'Square'
      ? svg('rect', { class: 'plate-rim', x: -half, y: -half, width: half * 2, height: half * 2, rx: 10 })
      : svg('circle', { class: 'plate-rim', cx: 0, cy: 0, r: half }));
    canvas.append(blueprint.plateShape === 'Square'
      ? svg('rect', { class: 'plate-well', x: -half * 0.78, y: -half * 0.78, width: half * 1.56, height: half * 1.56, rx: 6 })
      : svg('circle', { class: 'plate-well', cx: 0, cy: 0, r: half * 0.78 }));

    canvas.append(renderAxes(half, extent));

    // El plano usa Y hacia arriba (SPEC §2.6) y el SVG hacia abajo: se invierte Y al posicionar cada pieza,
    // y el texto queda sin invertir para que no se lea espejado.
    const elements = [...blueprint.elements].sort((a, b) => a.layer - b.layer || a.sortOrder - b.sortOrder);
    const layerIndex = new Map(elements.map((e, i) => [e.id, i % 6]));
    for (const element of elements) {
      canvas.append(renderPiece(element, layerIndex.get(element.id), labelOffset(element, elements)));
    }

    $('plating-info').textContent =
      `Plato ${blueprint.plateShape === 'Square' ? 'cuadrado' : 'redondo'} Ø ${blueprint.plateDiameterMm} mm · ` +
      `${blueprint.coordinateSystem}${blueprint.notes ? ` · ${blueprint.notes}` : ''}`;

    const list = $('plating-layers');
    clear(list);
    for (const element of [...elements].reverse()) {
      const button = el('button', {
        type: 'button',
        class: 'layer-btn',
        'data-id': element.id,
        'aria-pressed': 'false',
        'aria-label': `Capa ${element.layer}: ${element.label}, paso ${element.sourceStepCode}`,
      }, [
        svg('svg', { class: 'layer-swatch', viewBox: '0 0 10 10', 'aria-hidden': 'true' },
          svg('circle', { class: `shape layer-${layerIndex.get(element.id)}`, cx: 5, cy: 5, r: 4.5 })),
        el('span', { class: 'layer-z', text: `Z${element.layer}` }),
        el('span', { class: 'layer-name' }, [codeChip(element.sourceStepCode), ' ', element.label]),
        el('span', { class: 'layer-g', text: `${element.weightGrams} g` }),
      ]);
      wireHighlight(button, element.id);
      list.append(el('li', {}, button));
    }
    applyCadToggles();
    highlightElement(state.pinnedElementId);
  }

  function renderAxes(half, extent) {
    const axes = svg('g', { class: 'axes', 'aria-hidden': 'true' });
    axes.append(svg('line', { class: 'axis', x1: -extent + 6, y1: 0, x2: extent - 6, y2: 0 }));
    axes.append(svg('line', { class: 'axis', x1: 0, y1: -extent + 6, x2: 0, y2: extent - 6 }));
    for (let v = -Math.floor(half / 50) * 50; v <= half; v += 50) {
      if (v === 0) continue;
      axes.append(svg('line', { class: 'axis-tick', x1: v, y1: -3, x2: v, y2: 3 }));
      axes.append(svg('line', { class: 'axis-tick', x1: -3, y1: -v, x2: 3, y2: -v }));
      axes.append(svg('text', { class: 'axis-label', x: v, y: 11, 'text-anchor': 'middle', text: v }));
      axes.append(svg('text', { class: 'axis-label', x: 6, y: -v + 2, text: v }));
    }
    axes.append(svg('text', { class: 'axis-name', x: extent - 10, y: -5, 'text-anchor': 'end', text: '+X' }));
    axes.append(svg('text', { class: 'axis-name', x: 6, y: -extent + 14, text: '+Y' }));
    return axes;
  }

  // Si una pieza de una capa superior cae cerca del centro, el código se corre en dirección opuesta
  // para que no quede tapado por ella ni por su globo.
  function labelOffset(element, elements) {
    const r = element.footprintMm / 2;
    const above = elements.find((o) => o.layer > element.layer &&
      Math.hypot(o.xMm - element.xMm, o.yMm - element.yMm) < 18);
    if (!above || r < 14) return { dx: 0, dy: 0 };
    const vx = element.xMm - above.xMm;
    const vy = element.yMm - above.yMm;
    const len = Math.hypot(vx, vy) || 1;
    const k = r * 0.5;
    return { dx: (vx / len) * k, dy: -(vy / len) * k };
  }

  function renderPiece(element, colorIndex, offset) {
    const r = element.footprintMm / 2;
    const x = Number(element.xMm);
    const y = -Number(element.yMm);
    const piece = svg('g', {
      class: 'piece',
      'data-id': element.id,
      transform: `translate(${x} ${y})`,
      tabindex: 0,
      role: 'button',
      'aria-label': `${element.sourceStepCode} ${element.label}: X ${element.xMm} mm, Y ${element.yMm} mm, capa ${element.layer}`,
    });
    piece.append(svg('title', {
      text: `${element.sourceStepCode} · ${element.label} — ${element.weightGrams} g — ${element.tool} — ` +
        `X ${element.xMm} / Y ${element.yMm} / Z ${element.layer}`,
    }));
    // El halo marca la tolerancia que el dominio usa para validar que la pieza entre en el plato.
    piece.append(svg('circle', { class: 'halo', cx: 0, cy: 0, r }));

    // Con Y invertido, una rotación antihoraria del plano es negativa en el SVG.
    const body = svg('g', { transform: `rotate(${-element.rotationDegrees})` });
    const shapeClass = `shape layer-${colorIndex}`;
    switch (element.shape) {
      case 'Dot':
        body.append(svg('circle', { class: shapeClass, cx: 0, cy: 0, r: Math.max(Math.min(r, 5), 3) }));
        break;
      case 'Quenelle':
        body.append(svg('ellipse', { class: shapeClass, cx: 0, cy: 0, rx: r, ry: r / 2.4 }));
        break;
      case 'Swoosh':
        body.append(svg('path', {
          class: `${shapeClass} swoosh`,
          d: `M ${-r * 0.85} 0 A ${r} ${r * 0.55} 0 0 0 ${r * 0.85} 0`,
        }));
        break;
      default:
        body.append(svg('circle', { class: shapeClass, cx: 0, cy: 0, r }));
    }
    piece.append(body);

    // Piezas chicas: etiqueta en globo con guía para no encimarse con la pieza de abajo.
    if (r >= 14) {
      piece.append(svg('text', {
        class: 'piece-code', x: offset.dx, y: offset.dy + 3.2, 'text-anchor': 'middle', text: element.sourceStepCode,
      }));
    } else {
      const dx = x >= 0 ? 26 : -26;
      const dy = -26;
      const w = 10 + element.sourceStepCode.length * 5;
      piece.append(svg('line', { class: 'callout-line', x1: 0, y1: 0, x2: dx, y2: dy }));
      piece.append(svg('rect', { class: 'callout-box', x: dx - w / 2, y: dy - 6.5, width: w, height: 13, rx: 3 }));
      piece.append(svg('text', { class: 'callout-text', x: dx, y: dy + 2.8, 'text-anchor': 'middle', text: element.sourceStepCode }));
    }

    wireHighlight(piece, element.id);
    piece.addEventListener('keydown', (event) => {
      if (event.key === 'Enter' || event.key === ' ') {
        event.preventDefault();
        togglePin(element.id);
      }
    });
    return piece;
  }

  function wireHighlight(node, id) {
    node.addEventListener('mouseenter', () => highlightElement(id));
    node.addEventListener('mouseleave', () => highlightElement(state.pinnedElementId));
    node.addEventListener('focus', () => highlightElement(id));
    node.addEventListener('blur', () => highlightElement(state.pinnedElementId));
    node.addEventListener('click', () => togglePin(id));
  }

  function togglePin(id) {
    state.pinnedElementId = state.pinnedElementId === id ? null : id;
    highlightElement(state.pinnedElementId || id);
  }

  function highlightElement(id) {
    const canvas = $('plating-svg');
    canvas.classList.toggle('has-active', Boolean(id));
    for (const piece of canvas.querySelectorAll('.piece')) piece.classList.toggle('is-active', piece.dataset.id === id);
    for (const button of $('plating-layers').querySelectorAll('.layer-btn')) {
      const active = button.dataset.id === id;
      button.classList.toggle('is-active', active);
      button.setAttribute('aria-pressed', active && state.pinnedElementId === id ? 'true' : 'false');
    }
    const element = id && state.blueprint ? state.blueprint.elements.find((e) => e.id === id) : null;
    renderInspector(element);
  }

  function renderInspector(element) {
    $('inspector-empty').hidden = Boolean(element);
    $('inspector-body').hidden = !element;
    if (!element) return;
    $('insp-code').textContent = element.sourceStepCode;
    $('insp-label').textContent = element.label;
    $('insp-x').textContent = fmtMm(element.xMm);
    $('insp-y').textContent = fmtMm(element.yMm);
    $('insp-z').textContent = `Z ${element.layer}`;
    $('insp-tool').textContent = `${element.tool} (${TOOL_LABELS[element.tool] || element.tool})`;
    $('insp-weight').textContent = `${element.weightGrams} g`;
    $('insp-radius').textContent = fmtMm(element.footprintMm / 2);
    $('insp-shape').textContent = SHAPE_LABELS[element.shape] || element.shape;
    $('insp-rotation').textContent = `${element.rotationDegrees}°`;
  }

  function applyCadToggles() {
    const canvas = $('plating-svg');
    canvas.classList.toggle('hide-axes', !$('toggle-axes').checked);
    canvas.classList.toggle('hide-halos', !$('toggle-halos').checked);
  }

  // ---------------------------------------------------------------- plan ALAP (Gantt)

  function toLocalInput(date) {
    const pad = (n) => String(n).padStart(2, '0');
    return `${date.getFullYear()}-${pad(date.getMonth() + 1)}-${pad(date.getDate())}` +
      `T${pad(date.getHours())}:${pad(date.getMinutes())}`;
  }

  function minutesFromNow(minutes) {
    const date = new Date(Date.now() + minutes * 60000);
    date.setSeconds(0, 0);
    date.setMinutes(date.getMinutes() + 1);
    return date;
  }

  function setTarget(date, pressedMinutes = null) {
    state.targetIso = date.toISOString();
    $('target-time').value = toLocalInput(date);
    for (const chip of document.querySelectorAll('.chip-btn')) {
      chip.setAttribute('aria-pressed', Number(chip.dataset.minutes) === pressedMinutes ? 'true' : 'false');
    }
    renderSetup();
  }

  function ensureTarget() {
    if (!state.targetIso || new Date(state.targetIso).getTime() < Date.now()) {
      setTarget(minutesFromNow(DEFAULT_LEAD_MINUTES), DEFAULT_LEAD_MINUTES);
    }
  }

  async function ensureSchedule() {
    if (!state.recipe || state.scheduledFor === state.recipe.id) return;
    // Primera vez por receta: horario de demo siempre válido, para que el Gantt aparezca dibujado de entrada.
    setTarget(minutesFromNow(DEFAULT_LEAD_MINUTES), DEFAULT_LEAD_MINUTES);
    await computeSchedule();
  }

  function resetSchedule() {
    clear($('gantt-svg'));
    $('gantt-card').hidden = true;
    $('schedule-kpis').hidden = true;
    $('schedule-alert').hidden = true;
  }

  async function computeSchedule() {
    if (!state.recipe || !state.targetIso) return;
    const recipeId = state.recipe.id;
    state.scheduledFor = recipeId;
    $('schedule-loading').hidden = false;
    try {
      const schedule = await api('GET',
        `/recipes/${recipeId}/schedule?targetServeTimeUtc=${encodeURIComponent(state.targetIso)}`, undefined, { quiet: true });
      if (!state.recipe || state.recipe.id !== recipeId) return;
      renderSchedule(schedule);
    } catch (error) {
      if (error instanceof ProblemError) renderScheduleProblem(error);
      else reportUnexpected(error);
    } finally {
      $('schedule-loading').hidden = true;
    }
  }

  function showScheduleAlert(kind, title, detail, violations = [], earliestIso = null) {
    const alert = $('schedule-alert');
    alert.className = `alert alert-${kind}`;
    $('schedule-alert-title').textContent = title;
    $('schedule-alert-detail').textContent = detail;
    const list = $('violations');
    clear(list);
    for (const v of violations) list.append(el('li', { text: describeViolation(v) }));
    const useEarliest = $('use-earliest');
    useEarliest.hidden = !earliestIso;
    useEarliest.dataset.iso = earliestIso || '';
    alert.hidden = false;
  }

  function renderScheduleProblem(error) {
    resetSchedule();
    if (error.code === 'target-serve-time-too-soon') {
      const earliest = error.problem.earliestFeasibleServeTimeUtc;
      showScheduleAlert('danger', 'Horario inviable: el motor no llega al despacho.',
        `Pediste despachar a las ${fmtHm(state.targetIso)} y el plan necesita arrancar antes de ahora.` +
        (earliest ? ` El despacho más temprano posible es a las ${fmtHm(earliest)} (${fmtRelative(earliest)}).` : ''),
        [], earliest || null);
      return;
    }
    showScheduleAlert('danger', error.problem.title || 'No se pudo calcular el plan.', error.detail || '',
      error.problem.violations || []);
  }

  function renderSchedule(schedule) {
    $('schedule-alert').hidden = true;
    // La consulta de plan no rechaza arranques en el pasado; la sesión sí (TargetServeTimeTooSoon),
    // con el mismo criterio: el despacho más temprano es ahora + duración total.
    const lateSeconds = Math.round((Date.now() - new Date(schedule.planStartUtc).getTime()) / 1000);
    const tooSoon = lateSeconds > 0;
    if (tooSoon) {
      const earliest = new Date(Date.now() + schedule.makespanSeconds * 1000).toISOString();
      showScheduleAlert('danger', 'Horario inviable: no llegás al despacho.',
        `Para despachar a las ${fmtHm(schedule.targetServeTimeUtc)} el plan tendría que haber arrancado a las ` +
        `${fmtHm(schedule.planStartUtc)} (hace ${fmtDuration(lateSeconds)}). ` +
        `El despacho más temprano posible es a las ${fmtHm(earliest)}. Una sesión de pase con este horario se rechaza.`,
        schedule.violations, earliest);
    } else if (!schedule.isFeasible || schedule.violations.length > 0) {
      showScheduleAlert('warn', 'Plan con violaciones de ventana térmica',
        'El horario es alcanzable, pero algunos pasos esperan más de lo que su ventana térmica permite.',
        schedule.violations);
    }

    $('schedule-kpis').hidden = false;
    $('sk-start').textContent = fmtHm(schedule.planStartUtc);
    $('sk-serve').textContent = fmtHm(schedule.targetServeTimeUtc);
    $('sk-makespan').textContent = fmtDuration(schedule.makespanSeconds);
    $('sk-path').textContent = schedule.criticalPath.join(' → ');
    const feasible = $('sk-feasible');
    const ok = schedule.isFeasible && !tooSoon;
    feasible.textContent = tooSoon ? 'Inviable' : (schedule.isFeasible ? 'Factible' : 'No factible');
    feasible.className = ok ? 'ok-text' : 'bad-text';

    $('gantt-card').hidden = false;
    drawGantt(schedule);
  }

  function drawGantt(schedule) {
    const canvas = $('gantt-svg');
    clear(canvas);

    const labelW = 230;
    const chartW = 720;
    const rightW = 190;
    const axisH = 40;
    const rowH = 34;
    const groupH = 24;
    const makespan = Math.max(schedule.makespanSeconds, 1);
    const scale = chartW / makespan;
    const x0 = labelW;
    const planStart = new Date(schedule.planStartUtc).getTime();

    const groups = STATIONS
      .map((station) => ({
        station,
        steps: schedule.steps
          .filter((s) => s.station === station)
          .sort((a, b) => a.startOffsetSeconds - b.startOffsetSeconds || a.code.localeCompare(b.code)),
      }))
      .filter((g) => g.steps.length > 0);
    const height = axisH + groups.reduce((sum, g) => sum + groupH + g.steps.length * rowH, 0) + 12;
    const width = labelW + chartW + rightW;
    canvas.setAttribute('viewBox', `0 0 ${width} ${height}`);

    canvas.append(svg('defs', {}, svg('pattern', {
      id: 'hatch', width: 6, height: 6, patternUnits: 'userSpaceOnUse', patternTransform: 'rotate(45)',
    }, svg('line', { class: 'g-hatch-line', x1: 0, y1: 0, x2: 0, y2: 6 }))));

    canvas.append(svg('rect', { class: 'g-axis-bg', x: 0, y: 0, width, height: axisH }));

    const tickEvery = niceTick(makespan);
    for (let t = 0; t <= makespan; t += tickEvery) {
      const x = x0 + t * scale;
      canvas.append(svg('line', { class: 'g-grid', x1: x, y1: axisH - 6, x2: x, y2: height }));
      canvas.append(svg('text', {
        class: 'g-tick', x, y: 24, 'text-anchor': 'middle', text: fmtHm(new Date(planStart + t * 1000).toISOString()),
      }));
    }

    let y = axisH;
    for (const group of groups) {
      canvas.append(svg('rect', { class: 'g-group-bg', x: 0, y, width, height: groupH }));
      canvas.append(svg('circle', { class: `g-dot st-${group.station}`, cx: 14, cy: y + groupH / 2, r: 4 }));
      canvas.append(svg('text', {
        class: `g-group-label st-${group.station}`, x: 24, y: y + groupH / 2 + 4, text: `${group.station} · ${group.steps.length}`,
      }));
      y += groupH;

      group.steps.forEach((step, index) => {
        if (index % 2 === 1) canvas.append(svg('rect', { class: 'g-row-alt', x: 0, y, width, height: rowH }));
        const cy = y + rowH / 2;
        canvas.append(svg('text', { class: 'g-label-code', x: 14, y: cy + 4, text: step.code }));
        canvas.append(svg('text', { class: 'g-label-name', x: 46, y: cy + 4, text: truncate(step.name, 26) }));

        if (step.slackSeconds > 0) {
          canvas.append(svg('rect', {
            class: 'g-slack',
            x: x0 + step.earliestStartOffsetSeconds * scale,
            y: y + 9,
            width: step.slackSeconds * scale,
            height: rowH - 18,
            rx: 3,
          }, svg('title', { text: `${step.code}: holgura ${fmtDuration(step.slackSeconds)}` })));
        }

        const barX = x0 + step.startOffsetSeconds * scale;
        const barW = Math.max(step.durationSeconds * scale, 3);
        canvas.append(svg('rect', {
          class: `g-bar st-${step.station}${step.isCritical ? ' critical' : ''}`,
          x: barX, y: y + 6, width: barW, height: rowH - 12, rx: 4,
        }, svg('title', {
          text: `${step.code} ${step.name} (${step.station}) · ${fmtTime(step.plannedStartUtc)} → ${fmtTime(step.plannedEndUtc)}` +
            ` · ${fmtDuration(step.durationSeconds)} · holgura ${fmtDuration(step.slackSeconds)}` +
            (step.isCritical ? ' · ruta crítica' : ''),
        })));
        if (step.isCritical) {
          canvas.append(svg('rect', { class: 'g-crit-mark', x: barX, y: y + 6, width: 4, height: rowH - 12, rx: 2 }));
        }
        if (barW >= 30) {
          canvas.append(svg('text', { class: 'g-bar-code', x: barX + (step.isCritical ? 10 : 7), y: cy + 4, text: step.code }));
        }

        // Horario a la derecha de la barra; si cruzaría la línea de despacho, va al margen derecho.
        const label = `${fmtHm(step.plannedStartUtc)}–${fmtHm(step.plannedEndUtc)}`;
        const slack = step.isCritical ? 'ruta crítica' : `holgura ${fmtDuration(step.slackSeconds)}`;
        const afterX = barX + barW + 8;
        const textX = afterX + 84 <= x0 + chartW ? afterX : x0 + chartW + 10;
        canvas.append(svg('text', { class: 'g-bar-time', x: textX, y: cy, text: label }));
        canvas.append(svg('text', { class: `g-bar-slack${step.isCritical ? ' is-critical' : ''}`, x: textX, y: cy + 12, text: slack }));
        y += rowH;
      });
    }

    // Tramo ya vencido del plan (sólo en horarios inviables): sombreado hasta la línea de "Ahora".
    const nowOffset = (Date.now() - planStart) / 1000;
    if (nowOffset > 0) {
      const nowX = x0 + Math.min(nowOffset, makespan) * scale;
      canvas.append(svg('rect', { class: 'g-past', x: x0, y: axisH, width: nowX - x0, height: height - axisH }));
      canvas.append(svg('line', { class: 'g-now', x1: nowX, y1: axisH - 10, x2: nowX, y2: height }));
      canvas.append(svg('text', { class: 'g-now-label', x: nowX - 6, y: 36, 'text-anchor': 'end', text: 'Ahora' }));
    }

    const serveX = x0 + makespan * scale;
    canvas.append(svg('line', { class: 'g-start', x1: x0, y1: axisH - 6, x2: x0, y2: height }));
    canvas.append(svg('line', { class: 'g-serve', x1: serveX, y1: axisH - 10, x2: serveX, y2: height }));
    canvas.append(svg('text', { class: 'g-start-label', x: x0 + 4, y: 10, text: 'Arranque' }));
    canvas.append(svg('text', {
      class: 'g-serve-label', x: serveX + 6, y: 24, text: `Despacho ${fmtHm(schedule.targetServeTimeUtc)}`,
    }));
  }

  function truncate(text, max) {
    return text.length > max ? `${text.slice(0, max - 1)}…` : text;
  }

  function niceTick(makespan) {
    const candidates = [60, 120, 300, 600, 900, 1800, 3600];
    return candidates.find((c) => makespan / c <= 10) || 7200;
  }

  function useScenario(minutes) {
    setTarget(minutesFromNow(minutes), minutes);
    state.scheduledFor = null;
    computeSchedule();
  }

  function submitCustomTarget(event) {
    event.preventDefault();
    const value = $('target-time').value;
    if (!value) return;
    setTarget(new Date(value));
    state.scheduledFor = null;
    computeSchedule();
  }

  function useEarliestFeasible() {
    const iso = $('use-earliest').dataset.iso;
    if (!iso) return;
    const date = new Date(iso);
    // Se redondea al minuto siguiente: el mínimo exacto queda en el borde y vence en segundos.
    date.setSeconds(0, 0);
    date.setMinutes(date.getMinutes() + 2);
    setTarget(date);
    state.scheduledFor = null;
    computeSchedule();
  }

  // ---------------------------------------------------------------- Modo Pase: sesión

  function renderStationSwitch(container, onPick) {
    clear(container);
    for (const station of STATIONS) {
      container.append(el('button', {
        type: 'button',
        class: `station-btn station-${station}`,
        'aria-pressed': station === state.station ? 'true' : 'false',
        text: station,
        onClick: () => onPick(station),
      }));
    }
  }

  function renderSetup() {
    if (!state.targetIso) return;
    $('setup-target').textContent = `${fmtHm(state.targetIso)} · ${dateFormat.format(new Date(state.targetIso))}`;
    $('setup-target-rel').textContent = `(${fmtRelative(state.targetIso)})`;
  }

  function pickStation(station) {
    state.station = station;
    renderStationSwitch($('setup-stations'), pickStation);
    if (state.session && state.connection) joinSession().catch(reportUnexpected);
    else renderPass();
  }

  async function openService() {
    if (!state.recipe) return;
    ensureTarget();
    const button = $('open-service');
    const progress = $('open-progress');
    button.disabled = true;
    try {
      progress.textContent = 'Creando sesión con el plan congelado…';
      await stopConnection();
      state.session = await api('POST', '/kitchen-sessions', { recipeId: state.recipe.id, targetServeTimeUtc: state.targetIso });
      logSystem('Sesión creada', `Despacho ${fmtHm(state.session.targetServeTimeUtc)}`);

      // Primero se suscribe y después arranca: así llega también el evento SessionStarted.
      progress.textContent = 'Conectando al canal en vivo…';
      await joinSession();

      progress.textContent = 'Iniciando servicio…';
      state.session = await api('POST', `/kitchen-sessions/${state.session.id}/start`);
      progress.textContent = '';
      renderPass();
    } catch (error) {
      progress.textContent = '';
      reportUnexpected(error);
      renderPass();
    } finally {
      button.disabled = false;
    }
  }

  async function startSession() {
    if (!state.session) return;
    try {
      state.session = await api('POST', `/kitchen-sessions/${state.session.id}/start`);
      renderPass();
    } catch (error) {
      reportUnexpected(error);
    }
  }

  async function cancelSession() {
    if (!state.session) return;
    try {
      state.session = await api('POST', `/kitchen-sessions/${state.session.id}/cancel`);
      renderPass();
    } catch (error) {
      reportUnexpected(error);
    }
  }

  async function newSession() {
    await stopConnection();
    state.session = null;
    ensureTarget();
    renderPass();
  }

  async function refreshSession() {
    if (!state.session || !state.token) return;
    try {
      state.session = await api('GET', `/kitchen-sessions/${state.session.id}`);
      renderPass();
    } catch (error) {
      reportUnexpected(error);
    }
  }

  async function stepAction(step, action) {
    state.localActions.set(`${step.stepId}:${action}`, Date.now());
    try {
      const updated = await api('POST', `/kitchen-sessions/${state.session.id}/steps/${step.stepId}/${action}`);
      replaceStep(updated);
      // Completar el último paso cierra la sesión: se relee para reflejar su estado.
      if (action === 'complete') await refreshSession();
    } catch (error) {
      reportUnexpected(error);
    }
  }

  function replaceStep(updated) {
    if (!state.session) return;
    state.session.steps = state.session.steps.map((s) => (s.stepId === updated.stepId ? updated : s));
    renderPass();
  }

  function stepPhase(step, doneCodes) {
    if (step.status === 'Done') return { key: 'done', label: 'Completado' };
    if (step.status === 'InProgress') return { key: 'running', label: 'En curso' };
    return step.predecessorCodes.every((c) => doneCodes.has(c))
      ? { key: 'ready', label: 'Listo para iniciar' }
      : { key: 'waiting', label: 'Esperando dependencias' };
  }

  function renderPass() {
    const session = state.session;
    $('pass-setup').hidden = Boolean(session);
    $('pass-board').hidden = !session;
    renderStationSwitch($('setup-stations'), pickStation);
    if (!session) {
      ensureTarget();
      renderSetup();
      return;
    }

    renderStationSwitch($('pass-stations'), pickStation);
    const finished = session.status === 'Completed' || session.status === 'Cancelled';
    const running = session.status === 'Running';
    $('pass-serve-time').textContent = fmtHm(session.targetServeTimeUtc);
    const chip = $('session-status');
    chip.textContent = SESSION_STATUS[session.status] || session.status;
    chip.className = `status-chip s-${session.status}`;
    $('start-session').hidden = session.status !== 'Planned';
    $('cancel-session').hidden = finished;
    $('new-session').hidden = !finished;

    const done = session.steps.filter((s) => s.status === 'Done');
    const doneCodes = new Set(done.map((s) => s.code));
    $('pass-progress').max = session.steps.length || 1;
    $('pass-progress').value = done.length;
    $('pass-progress-text').textContent = `${done.length}/${session.steps.length} pasos`;
    renderNextUp(session, doneCodes);
    updateCountdown();

    const list = $('pass-steps');
    clear(list);
    const steps = [...session.steps].sort((a, b) => a.startOffsetSeconds - b.startOffsetSeconds || a.code.localeCompare(b.code));
    for (const step of steps) {
      const phase = stepPhase(step, doneCodes);
      const mine = step.station === state.station;
      let action = null;
      if (step.status === 'Pending') {
        action = el('button', {
          type: 'button',
          class: `btn ${mine ? 'btn-primary' : 'btn-ghost btn-sm'}`,
          disabled: !running || phase.key !== 'ready',
          text: 'Iniciar',
          onClick: () => stepAction(step, 'start'),
        });
      } else if (step.status === 'InProgress') {
        action = el('button', {
          type: 'button',
          class: `btn ${mine ? 'btn-ok' : 'btn-ghost btn-sm'}`,
          disabled: !running,
          text: 'Completar',
          onClick: () => stepAction(step, 'complete'),
        });
      }

      const actual = step.actualStartUtc
        ? `Real ${fmtHm(step.actualStartUtc)}${step.actualEndUtc ? ` → ${fmtHm(step.actualEndUtc)}` : ' → …'}`
        : null;

      list.append(el('li', {
        class: `op-card state-${phase.key}${mine ? ' is-mine' : ''}`,
        'data-step-id': step.stepId,
      }, [
        el('div', { class: 'op-top' }, [
          codeChip(step.code),
          stationBadge(step.station),
          step.isCritical ? el('span', { class: 'tag tag-critical', text: 'Crítico' }) : null,
        ]),
        el('div', { class: 'op-name', text: step.name }),
        el('div', { class: 'op-times' }, [
          `Plan ${fmtHm(step.plannedStartUtc)} → ${fmtHm(step.plannedEndUtc)} · ${fmtDuration(step.durationSeconds)}`,
          actual ? el('br') : null,
          actual,
        ]),
        step.predecessorCodes.length
          ? el('div', { class: 'op-deps' }, [
            'Depende de',
            ...step.predecessorCodes.map((c) => el('span', { class: `dep-chip${doneCodes.has(c) ? ' is-done' : ''}`, text: c })),
          ])
          : null,
        el('span', { class: `op-status state-${phase.key}`, text: phase.label }),
        action ? el('div', { class: 'op-action' }, action) : null,
      ]));
    }
  }

  function renderNextUp(session, doneCodes) {
    const next = $('pass-next');
    clear(next);
    if (session.status === 'Completed') { next.textContent = 'Servicio completado. ¡Buen pase!'; return; }
    if (session.status === 'Cancelled') { next.textContent = 'La sesión fue cancelada.'; return; }
    const mine = session.steps
      .filter((s) => s.station === state.station && s.status !== 'Done')
      .sort((a, b) => a.startOffsetSeconds - b.startOffsetSeconds);
    if (mine.length === 0) {
      next.textContent = `La estación ${state.station} no tiene pasos pendientes.`;
      return;
    }
    const step = mine[0];
    const phase = stepPhase(step, doneCodes);
    append(next, [
      `Próximo en ${state.station}: `,
      el('strong', { text: step.code }),
      ` ${step.name} · ${phase.label.toLowerCase()} · plan ${fmtHm(step.plannedStartUtc)} `,
      el('span', { id: 'next-countdown', 'data-at': step.plannedStartUtc }),
    ]);
    updateCountdown();
  }

  function updateCountdown() {
    const session = state.session;
    if (!session) return;
    const end = session.completedAtUtc || session.cancelledAtUtc;
    const reference = end ? new Date(end).getTime() : Date.now();
    const remaining = Math.round((new Date(session.targetServeTimeUtc).getTime() - reference) / 1000);
    const node = $('countdown');
    node.textContent = `${remaining >= 0 ? 'T-' : 'T+'}${fmtClock(remaining)}`;
    node.classList.toggle('is-late', remaining < 0);
    node.classList.toggle('is-soon', remaining >= 0 && remaining < 300);

    const nextNode = $('next-countdown');
    if (nextNode) {
      const s = Math.round((new Date(nextNode.dataset.at).getTime() - Date.now()) / 1000);
      nextNode.textContent = s >= 0 ? `(en ${fmtClock(s)})` : `(atrasado ${fmtClock(s)})`;
    }
  }

  // ---------------------------------------------------------------- Modo Pase: SignalR

  const EVENT_DESCRIPTIONS = {
    SessionStarted: (e) => `Servicio iniciado · despacho ${fmtHm(e.targetServeTimeUtc)}`,
    StepUpcoming: (e) => `${e.stepCode} ${e.stepName} (${e.station}) arranca en ${fmtClock(e.secondsUntilStart)}`,
    StepDue: (e) => `${e.stepCode} (${e.station}) tiene que arrancar ya` +
      (e.blockedByStepCodes.length ? ` · bloqueado por ${e.blockedByStepCodes.join(', ')}` : ''),
    StepStarted: (e) => `${e.stepCode} (${e.station}) iniciado · desvío ${signed(e.deviationSeconds)}`,
    StepCompleted: (e) => `${e.stepCode} (${e.station}) terminado` +
      (e.unblockedStepCodes.length ? ` · libera ${e.unblockedStepCodes.join(', ')}` : ''),
    DependencyResolved: (e) => `${e.stepCode} (${e.station}) listo: ${e.resolvedByStepCode} terminó`,
    CriticalStepDelayed: (e) => `${e.stepCode} crítico demorado ${fmtClock(e.delaySeconds)} · despacho proyectado ${fmtHm(e.projectedServeTimeUtc)}`,
    HoldingWindowExceeded: (e) => `${e.stepCode} superó su ventana por ${fmtClock(e.exceededBySeconds)} · esperan ${e.pendingConsumerStepCodes.join(', ')}`,
    SessionCompleted: (e) => `Sesión completada · desvío de despacho ${signed(e.serveDeviationSeconds)}`,
    SessionCancelled: () => 'Sesión cancelada',
  };

  // El badge de color usa el nombre del evento; CriticalStepDelayed se muestra como StepDelayed.
  const EVENT_BADGES = { CriticalStepDelayed: 'StepDelayed' };
  const ALERT_EVENTS = new Set(['StepDue', 'CriticalStepDelayed', 'HoldingWindowExceeded']);
  const REFRESH_EVENTS = new Set(['StepStarted', 'StepCompleted', 'SessionStarted', 'SessionCompleted', 'SessionCancelled']);

  function signed(seconds) {
    return `${seconds >= 0 ? '+' : '−'}${fmtClock(seconds)}`;
  }

  function eventTime(e) {
    return e.actualStartUtc || e.actualEndUtc || e.completedAtUtc || e.startedAtUtc || e.cancelledAtUtc || new Date().toISOString();
  }

  function logEntry({ badge, badgeClass, time, text, extraClass = '' }) {
    const log = $('event-log');
    log.prepend(el('li', { class: extraClass }, [
      el('span', { class: `ev-badge ${badgeClass}`, text: badge }),
      el('time', { datetime: time, text: fmtTime(time) }),
      el('span', { class: 'ev-text', text }),
    ]));
    $('event-empty').hidden = true;
    while (log.children.length > 200) log.lastChild.remove();
  }

  function logSystem(badge, text) {
    logEntry({ badge, badgeClass: 'ev-system', time: new Date().toISOString(), text });
  }

  function isLocalEcho(name, payload) {
    const action = name === 'StepStarted' ? 'start' : name === 'StepCompleted' ? 'complete' : null;
    if (!action) return false;
    const key = `${payload.stepId}:${action}`;
    const at = state.localActions.get(key);
    if (at === undefined) return false;
    state.localActions.delete(key);
    return Date.now() - at < LOCAL_ECHO_MS;
  }

  function onHubEvent(name, payload) {
    if (!state.session || payload.sessionId !== state.session.id) return;
    const alert = ALERT_EVENTS.has(name);
    const local = isLocalEcho(name, payload);
    const badge = EVENT_BADGES[name] || name;
    const text = EVENT_DESCRIPTIONS[name](payload);

    logEntry({
      badge,
      badgeClass: `ev-${badge}`,
      time: eventTime(payload),
      text,
      extraClass: alert ? 'is-alert' : (local ? '' : 'is-remote'),
    });
    flash($('event-panel'));
    if (payload.stepId) flash(document.querySelector(`.op-card[data-step-id="${payload.stepId}"]`));
    if (!local) showLiveToast(`${alert ? 'Alerta' : 'Evento remoto'} · ${text}`, alert);

    if (REFRESH_EVENTS.has(name)) refreshSession();
  }

  function showLiveToast(text, alert) {
    const toast = $('live-toast');
    toast.textContent = text;
    toast.classList.toggle('is-alert', alert);
    toast.hidden = false;
    clearTimeout(state.toastTimer);
    state.toastTimer = setTimeout(() => { toast.hidden = true; }, 3500);
  }

  const LIVE_LABELS = { offline: 'Sin conexión', connecting: 'Conectando…', live: 'En vivo', reconnecting: 'Reconectando…' };

  function setLive(liveState) {
    state.liveState = liveState;
    for (const [pill, text] of [['live-pill', 'live-text'], ['pass-live', 'pass-live-text']]) {
      $(pill).dataset.state = liveState;
      $(text).textContent = liveState === 'live' && state.joinedSessionId
        ? `En vivo · ${state.station}` : LIVE_LABELS[liveState];
    }
  }

  function buildConnection() {
    const connection = new signalR.HubConnectionBuilder()
      .withUrl(HUB_PATH, { accessTokenFactory: () => state.token })
      .withAutomaticReconnect()
      .configureLogging(signalR.LogLevel.Warning)
      .build();

    for (const name of Object.keys(EVENT_DESCRIPTIONS)) {
      connection.on(name, (payload) => onHubEvent(name, payload));
    }
    connection.onreconnecting(() => {
      setLive('reconnecting');
      logSystem('Conexión', 'Reconectando…');
    });
    connection.onreconnected(async () => {
      logSystem('Conexión', 'Reconectado: se vuelve a suscribir a la sesión.');
      // Los grupos de SignalR no sobreviven a una reconexión: hay que volver a unirse.
      if (state.session) await joinSession();
    });
    connection.onclose(() => {
      if (state.connection !== connection) return;
      state.joinedSessionId = null;
      setLive('offline');
    });
    return connection;
  }

  async function joinSession() {
    if (!state.session) return;
    const station = state.station;
    try {
      if (!state.connection) state.connection = buildConnection();
      if (state.connection.state === signalR.HubConnectionState.Disconnected) {
        setLive('connecting');
        await state.connection.start();
      }
      if (state.joinedSessionId) await state.connection.invoke('LeaveSession', state.joinedSessionId);

      const snapshot = await state.connection.invoke('JoinSession', state.session.id, station);
      state.session = snapshot;
      state.joinedSessionId = snapshot.id;
      setLive('live');
      logSystem('JoinSession', `Suscripto a la estación ${station}`);
      renderPass();
    } catch (error) {
      setLive('offline');
      const message = String((error && error.message) || error);
      showProblem('No se pudo conectar al Modo Pase.',
        message.includes('resource-not-found') ? 'La sesión no existe o pertenece a otro chef.' : message);
    }
  }

  async function stopConnection() {
    const connection = state.connection;
    state.connection = null;
    state.joinedSessionId = null;
    setLive('offline');
    if (connection) await connection.stop();
  }

  // ---------------------------------------------------------------- pestañas e inicio

  function currentView() {
    const selected = document.querySelector('.tab[aria-selected="true"]');
    return selected ? selected.dataset.view : 'steps';
  }

  function selectView(view, focus = false) {
    for (const tab of document.querySelectorAll('.tab')) {
      const selected = tab.dataset.view === view;
      tab.setAttribute('aria-selected', selected ? 'true' : 'false');
      tab.setAttribute('tabindex', selected ? '0' : '-1');
      if (selected && focus) tab.focus();
    }
    for (const panel of document.querySelectorAll('.view')) {
      panel.hidden = panel.dataset.view !== view;
    }
    if (view === 'schedule') ensureSchedule().catch(reportUnexpected);
    if (view === 'pass') renderPass();
  }

  function onTabKeydown(event) {
    const tabs = [...document.querySelectorAll('.tab')];
    const index = tabs.indexOf(event.currentTarget);
    let next = null;
    if (event.key === 'ArrowRight') next = tabs[(index + 1) % tabs.length];
    else if (event.key === 'ArrowLeft') next = tabs[(index - 1 + tabs.length) % tabs.length];
    else if (event.key === 'Home') next = tabs[0];
    else if (event.key === 'End') next = tabs[tabs.length - 1];
    if (!next) return;
    event.preventDefault();
    selectView(next.dataset.view, true);
  }

  function init() {
    $('demo-login').addEventListener('click', () => loginAs(DEMO_HANDLE));
    $('login-form').addEventListener('submit', (event) => {
      event.preventDefault();
      loginAs($('chef-handle').value.trim());
    });
    $('logout').addEventListener('click', () => logout(null));
    $('problem-close').addEventListener('click', hideProblem);
    $('reload-recipes').addEventListener('click', () => loadRecipes().catch(reportUnexpected));

    $('toggle-axes').addEventListener('change', applyCadToggles);
    $('toggle-halos').addEventListener('change', applyCadToggles);

    for (const chip of document.querySelectorAll('.chip-btn')) {
      chip.setAttribute('aria-pressed', 'false');
      chip.addEventListener('click', () => useScenario(Number(chip.dataset.minutes)));
    }
    $('schedule-form').addEventListener('submit', submitCustomTarget);
    $('use-earliest').addEventListener('click', useEarliestFeasible);

    $('open-service').addEventListener('click', openService);
    $('setup-plus50').addEventListener('click', () => setTarget(minutesFromNow(DEFAULT_LEAD_MINUTES), DEFAULT_LEAD_MINUTES));
    $('setup-goto-plan').addEventListener('click', () => selectView('schedule', true));
    $('start-session').addEventListener('click', startSession);
    $('cancel-session').addEventListener('click', cancelSession);
    $('new-session').addEventListener('click', () => newSession().catch(reportUnexpected));
    $('clear-log').addEventListener('click', () => {
      clear($('event-log'));
      $('event-empty').hidden = false;
    });

    for (const tab of document.querySelectorAll('.tab')) {
      tab.addEventListener('click', () => selectView(tab.dataset.view));
      tab.addEventListener('keydown', onTabKeydown);
    }

    setTarget(minutesFromNow(DEFAULT_LEAD_MINUTES), DEFAULT_LEAD_MINUTES);
    setInterval(() => {
      updateCountdown();
      if (!state.session && currentView() === 'pass') renderSetup();
    }, 1000);
    $('demo-login').focus();
  }

  document.addEventListener('DOMContentLoaded', init);
})();
