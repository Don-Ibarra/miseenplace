'use strict';

// Visor de MiseEnPlace (SPEC §7.8): JS vanilla sin scripts inline ni estilos inline, compatible con la CSP.
(() => {
  const API = '/api/v1';
  const HUB_PATH = '/hubs/kitchen-pass';
  const SVG_NS = 'http://www.w3.org/2000/svg';
  const PROBLEM_PREFIX = 'urn:miseenplace:problem:';

  // El token vive solo en memoria: no se persiste en localStorage ni en cookies.
  const state = {
    token: null,
    chefHandle: null,
    recipes: [],
    recipe: null,
    session: null,
    connection: null,
    joinedSessionId: null,
    joinedStation: null,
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
      if (child === null || child === undefined) continue;
      node.append(child instanceof Node ? child : document.createTextNode(String(child)));
    }
  }

  function clear(node) {
    while (node.firstChild) node.removeChild(node.firstChild);
  }

  const timeFormat = new Intl.DateTimeFormat('es-AR', { hour: '2-digit', minute: '2-digit', second: '2-digit' });
  const fmtTime = (iso) => (iso ? timeFormat.format(new Date(iso)) : '—');

  function fmtDuration(seconds) {
    const m = Math.floor(seconds / 60);
    const s = seconds % 60;
    return s === 0 ? `${m} min` : `${m} min ${s} s`;
  }

  // ---------------------------------------------------------------- errores

  class ProblemError extends Error {
    constructor(problem) {
      super(problem.title || 'Error');
      this.problem = problem;
    }
  }

  async function handleProblem(response) {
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
        detail = `${detail} Despacho más temprano posible: ${new Date(problem.earliestFeasibleServeTimeUtc).toLocaleString('es-AR')}.`;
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

    showProblem(problem.title || `Error HTTP ${response.status}`, detail);
    throw new ProblemError(problem);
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
      showProblem('No se pudo completar la operación.', error.message);
    }
  }

  async function api(method, path, body) {
    const headers = { Accept: 'application/json' };
    if (state.token) headers.Authorization = `Bearer ${state.token}`;
    if (body !== undefined) headers['Content-Type'] = 'application/json';

    const response = await fetch(API + path, {
      method,
      headers,
      body: body === undefined ? undefined : JSON.stringify(body),
    });
    if (!response.ok) return handleProblem(response);
    hideProblem();
    return response.status === 204 ? null : response.json();
  }

  // ---------------------------------------------------------------- acceso

  async function login(event) {
    event.preventDefault();
    const chefHandle = $('chef-handle').value.trim();
    try {
      await stopConnection();
      const token = await api('POST', '/auth/demo-token', { chefHandle });
      state.token = token.accessToken;
      state.chefHandle = chefHandle;
      $('login-status').textContent = `Conectado como ${chefHandle}`;
      $('app').hidden = false;
      resetRecipe();
      await loadRecipes();
    } catch (error) {
      reportUnexpected(error);
    }
  }

  function logout(message) {
    state.token = null;
    stopConnection().catch(() => {});
    $('app').hidden = true;
    $('login-status').textContent = message;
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
    state.session = null;
    $('recipe-detail').hidden = true;
  }

  async function selectRecipe(recipeId) {
    await stopConnection();
    const recipe = await api('GET', `/recipes/${recipeId}`);
    state.recipe = recipe;
    state.session = null;

    for (const button of $('recipe-list').querySelectorAll('button')) {
      button.setAttribute('aria-current', button.dataset.id === recipeId ? 'true' : 'false');
    }

    $('recipe-detail').hidden = false;
    $('recipe-name').textContent = recipe.name;
    $('recipe-meta').textContent = `${recipe.steps.length} pasos · ${recipe.servings} porciones`;
    $('recipe-description').textContent = recipe.description || '';
    renderSteps(recipe);
    renderSession();
    clear($('gantt-svg'));
    clear($('violations'));
    $('schedule-summary').textContent = '';
    await loadBlueprint(recipe);
  }

  function renderSteps(recipe) {
    const body = $('steps-body');
    clear(body);
    for (const step of recipe.steps) {
      const predecessors = recipe.dependencies
        .filter((d) => d.successorStepId === step.id)
        .map((d) => d.predecessorCode);
      body.append(el('tr', {}, [
        el('td', { text: step.code }),
        el('td', { text: step.name }),
        el('td', { text: step.station }),
        el('td', { text: fmtDuration(step.durationSeconds) }),
        el('td', { text: fmtDuration(step.holdingWindowSeconds) }),
        el('td', { text: predecessors.join(', ') || '—' }),
      ]));
    }
  }

  // ---------------------------------------------------------------- plano de emplatado

  async function loadBlueprint(recipe) {
    const canvas = $('plating-svg');
    clear(canvas);
    clear($('plating-legend'));
    $('plating-info').textContent = '';
    $('plating-empty').hidden = recipe.hasBlueprint;
    if (!recipe.hasBlueprint) return;

    const blueprint = await api('GET', `/recipes/${recipe.id}/blueprint`);
    renderBlueprint(blueprint);
  }

  function renderBlueprint(blueprint) {
    const canvas = $('plating-svg');
    const half = blueprint.plateDiameterMm / 2;

    // El SVG tiene Y hacia abajo; el plano usa Y hacia arriba (SPEC §2.6): se invierte el eje.
    const world = svg('g', { transform: 'scale(1,-1)' });
    world.append(blueprint.plateShape === 'Square'
      ? svg('rect', { class: 'plate', x: -half, y: -half, width: half * 2, height: half * 2, rx: 6 })
      : svg('circle', { class: 'plate', cx: 0, cy: 0, r: half }));
    world.append(svg('line', { class: 'plate-axis', x1: -half, y1: 0, x2: half, y2: 0 }));
    world.append(svg('line', { class: 'plate-axis', x1: 0, y1: -half, x2: 0, y2: half }));

    // Los textos se dibujan fuera del grupo invertido para que no queden espejados.
    const labels = svg('g');
    const elements = [...blueprint.elements].sort((a, b) => a.layer - b.layer || a.sortOrder - b.sortOrder);
    for (const element of elements) {
      world.append(renderElement(element));
      labels.append(svg('text', {
        class: 'element-label',
        x: element.xMm,
        y: -element.yMm - element.footprintMm / 2 - 3,
        text: `${element.label} · ${element.weightGrams} g`,
      }));
    }

    canvas.append(world, labels);
    $('plating-info').textContent =
      `Plato ${blueprint.plateShape === 'Square' ? 'cuadrado' : 'redondo'} de ${blueprint.plateDiameterMm} mm` +
      ` · ${blueprint.coordinateSystem}${blueprint.notes ? ` · ${blueprint.notes}` : ''}`;

    const legend = $('plating-legend');
    for (const element of elements) {
      legend.append(el('li', {
        text: `Capa ${element.layer} · ${element.label} (${element.sourceStepCode}) · ${element.shape} · ` +
          `${element.weightGrams} g · Ø ${element.footprintMm} mm · ${element.rotationDegrees}° · ${element.tool}`,
      }));
    }
  }

  function renderElement(element) {
    const r = element.footprintMm / 2;
    const group = svg('g', {
      transform: `translate(${element.xMm} ${element.yMm}) rotate(${element.rotationDegrees})`,
      tabindex: 0,
    });
    group.append(svg('title', {
      text: `${element.label} — ${element.weightGrams} g — herramienta: ${element.tool} — paso ${element.sourceStepCode}`,
    }));
    // La huella marca la tolerancia que el dominio usa para validar que el elemento entre en el plato.
    group.append(svg('circle', { class: 'footprint', cx: 0, cy: 0, r }));

    const shapeClass = `element shape-${element.shape}`;
    switch (element.shape) {
      case 'Dot':
        group.append(svg('circle', { class: shapeClass, cx: 0, cy: 0, r: Math.min(r, 4) }));
        break;
      case 'Circle':
        group.append(svg('circle', { class: shapeClass, cx: 0, cy: 0, r }));
        break;
      case 'Quenelle':
        group.append(svg('ellipse', { class: shapeClass, cx: 0, cy: 0, rx: r, ry: r / 2.5 }));
        break;
      case 'Swoosh':
        group.append(svg('path', {
          class: `${shapeClass} swoosh`,
          d: `M ${-r} 0 A ${r} ${r * 0.6} 0 0 1 ${r} 0`,
        }));
        break;
      default:
        group.append(svg('circle', { class: shapeClass, cx: 0, cy: 0, r }));
    }

    return group;
  }

  // ---------------------------------------------------------------- plan ALAP (Gantt)

  function defaultTargetTime() {
    const date = new Date(Date.now() + 60 * 60 * 1000);
    date.setSeconds(0, 0);
    date.setMinutes(Math.ceil(date.getMinutes() / 5) * 5);
    const pad = (n) => String(n).padStart(2, '0');
    return `${date.getFullYear()}-${pad(date.getMonth() + 1)}-${pad(date.getDate())}` +
      `T${pad(date.getHours())}:${pad(date.getMinutes())}`;
  }

  function targetServeTimeUtc() {
    const value = $('target-time').value;
    if (!value) {
      showProblem('Falta el horario de despacho.', 'Elegí fecha y hora en «Plan ALAP».');
      return null;
    }
    return new Date(value).toISOString();
  }

  async function loadSchedule(event) {
    event.preventDefault();
    const target = targetServeTimeUtc();
    if (!state.recipe || !target) return;
    try {
      const schedule = await api('GET',
        `/recipes/${state.recipe.id}/schedule?targetServeTimeUtc=${encodeURIComponent(target)}`);
      renderSchedule(schedule);
    } catch (error) {
      reportUnexpected(error);
    }
  }

  function describeViolation(v) {
    return `${v.stepCode} espera ${v.waitSeconds} s a ${v.consumerStepCode} (ventana ${v.holdingWindowSeconds} s, excede ${v.excessSeconds} s)`;
  }

  function renderSchedule(schedule) {
    $('schedule-summary').textContent =
      `Arranque ${fmtTime(schedule.planStartUtc)} · despacho ${fmtTime(schedule.targetServeTimeUtc)} · ` +
      `duración total ${fmtDuration(schedule.makespanSeconds)} · ruta crítica ${schedule.criticalPath.join(' → ')}` +
      (schedule.isFeasible ? ' · factible' : ' · NO factible');

    const steps = [...schedule.steps].sort((a, b) => a.startOffsetSeconds - b.startOffsetSeconds || a.code.localeCompare(b.code));
    const labelWidth = 190;
    const chartWidth = 640;
    const rowHeight = 26;
    const top = 24;
    const height = top + steps.length * rowHeight + 8;
    const scale = chartWidth / Math.max(schedule.makespanSeconds, 1);

    const canvas = $('gantt-svg');
    clear(canvas);
    canvas.setAttribute('viewBox', `0 0 ${labelWidth + chartWidth + 20} ${height}`);

    const tickEvery = niceTick(schedule.makespanSeconds);
    for (let t = 0; t <= schedule.makespanSeconds; t += tickEvery) {
      const x = labelWidth + t * scale;
      canvas.append(svg('line', { class: 'gantt-grid', x1: x, y1: top - 4, x2: x, y2: height }));
      canvas.append(svg('text', { class: 'gantt-tick', x, y: 12, 'text-anchor': 'middle', text: `${Math.round(t / 60)}′` }));
    }
    const serveX = labelWidth + schedule.makespanSeconds * scale;
    canvas.append(svg('line', { class: 'gantt-serve', x1: serveX, y1: top - 4, x2: serveX, y2: height }));

    steps.forEach((step, index) => {
      const y = top + index * rowHeight;
      canvas.append(svg('rect', { class: 'gantt-row-bg', x: labelWidth, y: y + 2, width: chartWidth, height: rowHeight - 4 }));
      canvas.append(svg('text', {
        class: 'gantt-label',
        x: 4,
        y: y + rowHeight / 2 + 4,
        text: `${step.code} · ${step.name}`.slice(0, 28),
      }));
      if (step.slackSeconds > 0) {
        canvas.append(svg('rect', {
          class: 'gantt-slack',
          x: labelWidth + step.earliestStartOffsetSeconds * scale,
          y: y + 6,
          width: step.slackSeconds * scale,
          height: rowHeight - 12,
        }));
      }
      canvas.append(svg('rect', {
        class: step.isCritical ? 'gantt-bar critical' : 'gantt-bar',
        x: labelWidth + step.startOffsetSeconds * scale,
        y: y + 4,
        width: Math.max(step.durationSeconds * scale, 2),
        height: rowHeight - 8,
        rx: 3,
      }, svg('title', {
        text: `${step.code} ${step.name} (${step.station}) · ${fmtTime(step.plannedStartUtc)}–${fmtTime(step.plannedEndUtc)}` +
          ` · holgura ${step.slackSeconds} s${step.isCritical ? ' · crítico' : ''}`,
      })));
    });

    const violations = $('violations');
    clear(violations);
    for (const v of schedule.violations) violations.append(el('li', { text: describeViolation(v) }));
  }

  function niceTick(makespan) {
    const candidates = [60, 120, 300, 600, 900, 1800, 3600];
    return candidates.find((c) => makespan / c <= 12) || 7200;
  }

  // ---------------------------------------------------------------- Modo Pase

  async function createSession() {
    const target = targetServeTimeUtc();
    if (!state.recipe || !target) return;
    try {
      await stopConnection();
      state.session = await api('POST', '/kitchen-sessions', { recipeId: state.recipe.id, targetServeTimeUtc: target });
      logEvent('system', 'Sesión creada', `${state.session.id} · despacho ${fmtTime(state.session.targetServeTimeUtc)}`);
      renderSession();
    } catch (error) {
      reportUnexpected(error);
    }
  }

  async function startSession() {
    if (!state.session) return;
    try {
      state.session = await api('POST', `/kitchen-sessions/${state.session.id}/start`);
      renderSession();
    } catch (error) {
      reportUnexpected(error);
    }
  }

  async function refreshSession() {
    if (!state.session || !state.token) return;
    try {
      state.session = await api('GET', `/kitchen-sessions/${state.session.id}`);
      renderSession();
    } catch (error) {
      reportUnexpected(error);
    }
  }

  async function stepAction(step, action) {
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
    renderSession();
  }

  function renderSession() {
    const session = state.session;
    $('start-session').disabled = !session || session.status !== 'Planned';
    $('join-session').disabled = !session;
    $('session-status').textContent = session
      ? `Sesión ${session.status} · despacho ${fmtTime(session.targetServeTimeUtc)}` +
        (state.joinedSessionId === session.id ? ` · conectado a ${state.joinedStation}` : '')
      : 'Sin sesión';

    const body = $('session-steps');
    clear(body);
    if (!session) return;

    const running = session.status === 'Running';
    const doneCodes = new Set(session.steps.filter((s) => s.status === 'Done').map((s) => s.code));
    const steps = [...session.steps].sort((a, b) => a.startOffsetSeconds - b.startOffsetSeconds || a.code.localeCompare(b.code));
    for (const step of steps) {
      const ready = step.predecessorCodes.every((code) => doneCodes.has(code));
      body.append(el('tr', {}, [
        el('td', {}, [step.code, step.isCritical ? el('span', { class: 'critical-tag', text: ' ●', title: 'Crítico' }) : null]),
        el('td', { text: step.name }),
        el('td', { text: step.station }),
        el('td', { text: fmtTime(step.plannedStartUtc) }),
        el('td', {}, el('span', { class: `status status-${step.status}`, text: step.status })),
        el('td', { class: 'actions' }, [
          el('button', {
            type: 'button',
            class: 'secondary',
            disabled: !running || step.status !== 'Pending' || !ready,
            onClick: () => stepAction(step, 'start'),
            text: 'Iniciar paso',
          }),
          el('button', {
            type: 'button',
            disabled: !running || step.status !== 'InProgress',
            onClick: () => stepAction(step, 'complete'),
            text: 'Completar paso',
          }),
        ]),
      ]));
    }
  }

  const ALERT_EVENTS = new Set(['StepDue', 'CriticalStepDelayed', 'HoldingWindowExceeded']);

  const EVENT_DESCRIPTIONS = {
    SessionStarted: (e) => `Servicio iniciado · despacho ${fmtTime(e.targetServeTimeUtc)}`,
    StepUpcoming: (e) => `${e.stepCode} (${e.station}) arranca en ${e.secondsUntilStart} s`,
    StepDue: (e) => `${e.stepCode} (${e.station}) tiene que arrancar ya` +
      (e.blockedByStepCodes.length ? ` · bloqueado por ${e.blockedByStepCodes.join(', ')}` : ''),
    StepStarted: (e) => `${e.stepCode} (${e.station}) iniciado · desvío ${e.deviationSeconds} s`,
    StepCompleted: (e) => `${e.stepCode} (${e.station}) terminado` +
      (e.unblockedStepCodes.length ? ` · libera ${e.unblockedStepCodes.join(', ')}` : ''),
    DependencyResolved: (e) => `${e.stepCode} (${e.station}) listo: ${e.resolvedByStepCode} terminó`,
    CriticalStepDelayed: (e) => `${e.stepCode} crítico demorado ${e.delaySeconds} s · despacho proyectado ${fmtTime(e.projectedServeTimeUtc)}`,
    HoldingWindowExceeded: (e) => `${e.stepCode} superó su ventana por ${e.exceededBySeconds} s · esperan ${e.pendingConsumerStepCodes.join(', ')}`,
    SessionCompleted: (e) => `Sesión completada · desvío de despacho ${e.serveDeviationSeconds} s`,
    SessionCancelled: () => 'Sesión cancelada',
  };

  function logEvent(kind, name, text) {
    const log = $('event-log');
    log.prepend(el('li', { class: kind }, [
      el('time', { text: timeFormat.format(new Date()) }),
      el('span', { class: 'name', text: name }),
      text,
    ]));
    while (log.children.length > 200) log.lastChild.remove();
  }

  function onHubEvent(name, payload) {
    if (!state.session || payload.sessionId !== state.session.id) return;
    logEvent(ALERT_EVENTS.has(name) ? 'alert' : 'info', name, EVENT_DESCRIPTIONS[name](payload));
    if (['StepStarted', 'StepCompleted', 'SessionStarted', 'SessionCompleted', 'SessionCancelled'].includes(name)) {
      refreshSession();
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
    connection.onreconnecting(() => logEvent('system', 'Conexión', 'Reconectando…'));
    connection.onreconnected(async () => {
      logEvent('system', 'Conexión', 'Reconectado: se vuelve a suscribir a la sesión.');
      // Los grupos de SignalR no sobreviven a una reconexión: hay que volver a unirse.
      if (state.joinedSessionId) await joinSession();
    });
    connection.onclose(() => {
      state.joinedSessionId = null;
      renderSession();
    });
    return connection;
  }

  async function joinSession() {
    if (!state.session) return;
    const station = $('station').value;
    try {
      if (!state.connection) state.connection = buildConnection();
      if (state.connection.state === signalR.HubConnectionState.Disconnected) await state.connection.start();
      if (state.joinedSessionId) await state.connection.invoke('LeaveSession', state.joinedSessionId);

      const snapshot = await state.connection.invoke('JoinSession', state.session.id, station);
      state.session = snapshot;
      state.joinedSessionId = snapshot.id;
      state.joinedStation = station;
      logEvent('system', 'JoinSession', `Suscripto a la estación ${station}`);
      renderSession();
    } catch (error) {
      const message = String(error && error.message || error);
      showProblem('No se pudo conectar al Modo Pase.',
        message.includes('resource-not-found') ? 'La sesión no existe o pertenece a otro chef.' : message);
    }
  }

  async function stopConnection() {
    const connection = state.connection;
    state.connection = null;
    state.joinedSessionId = null;
    if (connection) await connection.stop();
  }

  // ---------------------------------------------------------------- pestañas e inicio

  function selectView(view) {
    for (const tab of document.querySelectorAll('.tab')) {
      tab.setAttribute('aria-selected', tab.dataset.view === view ? 'true' : 'false');
    }
    for (const panel of document.querySelectorAll('.view')) {
      panel.hidden = panel.dataset.view !== view;
    }
  }

  function init() {
    $('login-form').addEventListener('submit', login);
    $('problem-close').addEventListener('click', hideProblem);
    $('reload-recipes').addEventListener('click', () => loadRecipes().catch(reportUnexpected));
    $('schedule-form').addEventListener('submit', loadSchedule);
    $('create-session').addEventListener('click', createSession);
    $('start-session').addEventListener('click', startSession);
    $('join-session').addEventListener('click', joinSession);
    $('clear-log').addEventListener('click', () => clear($('event-log')));
    for (const tab of document.querySelectorAll('.tab')) {
      tab.addEventListener('click', () => selectView(tab.dataset.view));
    }
    $('target-time').value = defaultTargetTime();
  }

  document.addEventListener('DOMContentLoaded', init);
})();
