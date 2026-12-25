import * as data from './data.js';
import { Chart } from './chart.js';
import { CourseMap } from './map.js';
import { Board } from './board.js';
import { Live } from './live.js';

const $ = (id) => document.getElementById(id), COLOR = { centre: '#338ced', best: '#e76624', other: '#8b93a1', bad: '#dc3c3d' };
const query = new URLSearchParams(location.search), decimal = (value, digits) => value.toFixed(digits).replace('.', ','), seconds = (value, digits = 3) => (value === null || value === undefined ? '–' : `${decimal(value, digits)} s`);
const LOSS = { offline: 'sortie de sa ligne', spin: 'tête-à-queue', timeout: 'trop lente, arrêtée', fuel: 'panne sèche' };
const MODES = {
  cars: { name: 'Les essais' }, gain: { name: 'Temps gagné' }, line: { name: 'Trajectoire' }, speed: { name: 'Vitesse en virage' }, brake: { name: 'Freinage' }, losses: { name: 'Voitures perdues' },
};
const live = new Live(), STATES = { attend: 'attend son tour', roule: 'roule', fini: 'arrivée', perdue: '✕ perdue' };
const state = { list: [], live: false, id: null, session: null, course: null, index: 0, shown: null, first: null, mode: MODES[query.get('mode')] ? query.get('mode') : 'cars', time: +query.get('t') || 0, playing: false, speed: 5, picked: null, view: query.get('view') === 'follow' ? 'follow' : 'all' };

const element = (name, text, attributes = {}) => { const made = document.createElement(name); if (text !== undefined) made.textContent = text; for (const [key, value] of Object.entries(attributes)) made.setAttribute(key, value); return made; };
const phaseName = (g) => (g.step === 2 ? 'Affinage large' : g.attempt ? 'Affinage fin, 2e essai' : 'Affinage fin');
const board = new Board({ open: (id, now) => open(id, undefined, now).catch(report), changed: () => refresh() });
const map = new CourseMap($('map'), (zoomed) => { if (!(zoomed && state.view === 'follow')) state.view = 'free'; draw(); buttons(); });
const chart = new Chart($('chart'), { select: (i) => go(i, true), hover: tip });

// Écart signé en couleur : bleu d'un côté, rouge de l'autre, gris au milieu.
const mix = (a, b, t) => `rgb(${a.map((v, k) => Math.round(v + (b[k] - v) * t)).join(' ')})`;
const diverging = (value) => mix([92, 92, 92], value > 0 ? [51, 140, 237] : [235, 98, 99], Math.min(Math.abs(value), 1));

function tip(g, event) {
  $('tip').hidden = !g;
  if (!g) return;
  const row = (color, name, value) => { const line = element('div'); if (color) line.append(element('i', undefined, { style: `--c:${color}` })); line.append(element('b', value), ` ${name}`); return line; };
  $('tip').replaceChildren(row(null, `${phaseName(g).toLowerCase()}`, `Génération ${g.generation + 1}`), row(COLOR.best, 'meilleur', seconds(g.best)), row(COLOR.centre, "ce que l'IA sait faire", g.centre === null ? 'voiture perdue' : seconds(g.centre)), row(null, 'voitures perdues', `${g.lost}`));
  $('tip').style.left = `${Math.min(event.clientX + 14, innerWidth - 290)}px`;
  $('tip').style.top = `${event.clientY + 14}px`;
}

const current = () => state.session?.series[state.index];
/** L'essai le plus rapide de la génération : temps jugé, sans les voitures perdues. */
const leader = () => state.shown.trials.reduce((best, t, i, all) => (t.score !== null && (best < 0 || t.score < all[best].score) ? i : best), -1);
const followed = () => state.picked ?? Math.max(leader(), 0);

async function open(id, index, direct = false) {
  Object.assign(state, { id, session: null, course: null, shown: null, first: null, picked: null, playing: false, live: direct });
  live.reset();
  board.mark(id);
  const [session, course] = await Promise.all([data.session(id), data.course(id).catch(() => null)]);
  if (state.id !== id) return;
  Object.assign(state, { session, course });
  if (course) map.fit(course);
  if (!available(state.mode)) state.mode = 'cars';
  if (!available(state.mode)) state.mode = available('speed') ? 'speed' : 'cars';
  chart.show(session.series, phaseName);
  await go(index ?? Math.max(0, session.series.length - 1), false, direct);
}

const recorded = () => Boolean(current()?.file);
const available = (mode) => (recorded() ? true : ['line', 'speed', 'brake'].includes(mode) && Boolean(state.session?.after));

async function go(index, restart = false, direct = false) {
  if (!direct) state.live = false;
  const { series } = state.session;
  state.index = Math.min(Math.max(index, 0), Math.max(0, series.length - 1));
  const g = current(), ticket = (state.ticket = {});
  let shown = null, first = null;
  if (g?.file) {
    const start = series.find((other) => other.phase === g.phase);
    [shown, first] = await Promise.all([data.generation(state.id, g.file), data.generation(state.id, start.file)]);
    // La suivante d'avance, pour enchaîner sans attente.
    if (series[state.index + 1]?.file) data.generation(state.id, series[state.index + 1].file).catch(() => {});
  }
  if (state.ticket !== ticket) return;
  Object.assign(state, { shown, first });
  if (restart) state.time = 0;
  if (state.picked >= (shown?.trials.length ?? 0)) state.picked = null;
  panel();
  draw();
}

const longest = () => (state.shown ? Math.max(...state.shown.trials.map((t) => t.duration)) : 0);
const median = (values) => { const known = values.filter((v) => v >= 0).sort((a, b) => a - b); return known.length > 2 ? known[Math.floor(known.length / 2)] / 1000 : null; };
/** Temps médian des essais dans chaque zone : un seul essai chanceux n'y fait pas croire à un progrès. */
const zoneTimes = (g) => g.winners.map((_, z) => median(g.trials.map((t) => t.zoneCost[z])));

function panel() {
  const g = current(), { session, shown } = state, info = state.list.find((item) => item.id === state.id);
  $('title').textContent = info ? `${info.stageName}, ${info.vehicleName}` : '';
  $('summary').textContent = info ? `${info.observed ? 'Essai, rien ne va dans le jeu' : 'Ligne destinée au jeu'} ${info.now ? '' : ` · ${session.journal.at(-1)?.startsWith('fin : ') ? 'terminé' : 'pas terminé'}`}` : '';
  $('direct').hidden = !info?.now;
  $('journal').replaceChildren(...session.journal.map((line) => element('li', line)));
  $('trials-block').hidden = !shown && !state.live;
  $('phase').textContent = g ? `${phaseName(g)}, génération ${g.generation + 1} sur ${g.generations}` : info?.live ? "Choix de la première ligne" : 'Aucune génération';
  $('explain').textContent = !g ? (session.busy ? 'Un calcul écrit peut-être cet état : il sera lisible quinze minutes après sa dernière écriture.' : "L'IA calcule une ligne théorique et vérifie qu'elle tient la piste. Les générations commencent ensuite.")
    : g.lineSpreadMeters ? `Chaque voiture s'écarte au hasard d'environ ${decimal(g.lineSpreadMeters * 100, 0)} cm sur la trajectoire, ${decimal(g.speedSpread * 100, 1)} % sur la vitesse en virage et ${decimal(g.brakeSpread * 100, 1)} % sur le freinage.`
      : 'Apprentissage fait avant les relevés : les temps viennent du journal, sans les voitures.';
  const start = g && session.series.find((other) => other.phase === g.phase && other.best !== null), tiles = g ? [['Meilleur tour jugé', seconds(g.best)], ["Gagné dans l'étape", start && g.best !== null ? seconds(Math.max(0, start.best - g.best)) : '–'], ['Voitures perdues', g.scores ? `${g.lost} sur ${g.scores.length}` : `${g.lost}`]] : [];
  $('tiles').replaceChildren(...tiles.map(([name, value]) => { const tile = element('div'); tile.append(element('small', name), element('b', value)); return tile; }));
  if (state.live && live.now) direct(); else if (shown) trials();
  chart.mark(state.index);
  Object.assign($('generation'), { max: Math.max(0, session.series.length - 1), value: state.index, disabled: session.series.length < 2 });
  Object.assign($('time'), { max: longest(), disabled: !shown });
  $('which').textContent = g ? `génération ${state.index + 1} sur ${session.series.length} au total` : '';
  $('play').disabled = !shown;
  $('notice').hidden = Boolean(state.course) || !g;
  if (!state.course) $('notice').textContent = "Tracé du circuit absent : relancer l'outil le calcule.";
  buttons();
}

/** Dans un affinage, la voiture 0 roule avec ce que l'IA a retenu ; ailleurs, toutes sont des essais. */
const centre = (i) => i === 0 && live.now.generations > 0;

/** Ce que le calcul fait à l'instant, à la place de la dernière génération finie. */
function direct() {
  const { now } = live, count = (name) => now.cars.filter((car) => car.state === name).length, over = count('fini') + count('perdue');
  $('phase').textContent = now.activity;
  $('explain').textContent = `${over} voiture${over > 1 ? 's' : ''} sur ${now.cars.length} ${over > 1 ? 'ont' : 'a'} fini, ${count('roule')} roule${count('roule') > 1 ? 'nt' : ''} en ce moment. Les tours sont calculés bien plus vite que le temps réel.`;
  $('trials-title').textContent = 'Voitures en cours de calcul';
  $('third').textContent = 'Tour';
  $('trials').replaceChildren(...now.cars.map((car, i) => {
    const row = element('tr'), name = element('td');
    name.append(element('i', undefined, { style: `--c:${car.state === 'perdue' ? COLOR.bad : centre(i) ? COLOR.centre : COLOR.other}` }), car.name ?? (centre(i) ? "L'IA" : `n° ${i}`));
    row.append(name, element('td', seconds(car.score ?? null)), element('td', car.state === 'attend' ? '' : `tour ${Math.min((car.lap ?? 0) + 1, car.laps)} / ${car.laps}`), element('td', STATES[car.state]));
    return row;
  }));
}

function trials() {
  const { shown } = state, best = leader(), order = shown.trials.map((t, i) => i).sort((a, b) => (shown.trials[a].score ?? Infinity) - (shown.trials[b].score ?? Infinity) || a - b);
  $('third').textContent = 'Zones apprises';
  $('trials-title').textContent = `Les ${shown.trials.length} essais de cette génération`;
  $('trials').replaceChildren(...order.map((i) => {
    const t = shown.trials[i], row = element('tr'), name = element('td'), pick = element('button', i ? `n° ${i}` : "L'IA", { 'aria-label': `Suivre l'essai ${i}` });
    name.append(element('i', undefined, { style: `--c:${color(i, best)}` }), pick);
    const faults = [t.contacts && `${t.contacts} contact${t.contacts > 1 ? 's' : ''}`, t.offences && `${t.offences} sortie${t.offences > 1 ? 's' : ''}`].filter(Boolean).join(', ');
    row.append(name, element('td', seconds(t.score)), element('td', `${shown.winners.filter((w) => w === i).length} / ${shown.winners.length}`), element('td', t.lost ? `✕ ${LOSS[t.lost] ?? t.lost}` : faults || 'propre'));
    row.className = state.picked === i ? 'on' : '';
    row.addEventListener('click', () => { state.picked = state.picked === i ? null : i; if (state.picked !== null) state.view = 'follow'; panel(); draw(); });
    return row;
  }));
}

const color = (i, best) => (i === 0 ? COLOR.centre : i === best ? COLOR.best : COLOR.other);

function buttons() {
  $('modes').replaceChildren(...Object.entries(MODES).map(([mode, { name }]) => {
    const button = element('button', name, { 'aria-pressed': mode === state.mode });
    button.className = mode === state.mode && !state.live ? 'on' : '';
    button.disabled = !state.session || !available(mode);
    button.addEventListener('click', () => { state.mode = mode; state.live = false; panel(); draw(); });
    return button;
  }));
  for (const button of $('views').querySelectorAll('[data-view]')) { button.className = button.dataset.view === state.view ? 'on' : ''; button.disabled = !state.course || (button.dataset.view === 'follow' && (!state.shown || state.live)); }
  $('direct').className = state.live ? 'on' : '';
  $('direct').disabled = false;
  for (const button of $('speeds').children) button.className = +button.dataset.speed === state.speed ? 'on' : '';
  $('play').textContent = state.playing ? 'Pause' : 'Lecture';
  legend();
}

function legend() {
  const swatch = (shade, text) => { const row = element('div'); row.append(element('i', undefined, { style: `--c:${shade}` }), text); return row; };
  const scale = (left, right, note) => { const row = element('div'); row.append(left, element('i', undefined, { class: 'scale', style: '--c:linear-gradient(90deg, rgb(235 98 99), rgb(92 92 92), rgb(51 140 237))' }), right); return [row, element('p', note)]; };
  const reference = state.shown ? 'au début de l’étape' : "avant l'affinage fin";
  if (state.live) { $('legend').hidden = !live.now; $('legend').replaceChildren(...(live.now?.generations ? [swatch(COLOR.centre, "Ce que l'IA sait faire")] : []), swatch(COLOR.other, 'Essais en train de rouler'), swatch(COLOR.bad, '✕ Voiture perdue')); return; }
  $('legend').hidden = !state.session || !available(state.mode);
  $('legend').replaceChildren(...{
    cars: () => [swatch(COLOR.centre, "Ce que l'IA sait faire"), swatch(COLOR.best, 'Meilleur essai de la génération'), swatch(COLOR.other, 'Autres essais'), swatch(COLOR.bad, '✕ Voiture perdue')],
    gain: () => scale('Plus lent', 'Plus rapide', `Temps médian des essais par zone, comparé au début de l'étape. Couleur pleine à 0,1 s.${gained()}`),
    line: () => [swatch('#d9dde3', `Trajectoire ${reference}`), swatch(COLOR.centre, 'Trajectoire apprise'), element('p', `${moved()} Zoomer pour voir l'écart.`)],
    speed: () => scale('Moins vite', 'Plus vite', 'Vitesse apprise dans les virages, par rapport à la théorie. Couleur pleine à 5 %.'),
    brake: () => scale('Moins fort', 'Plus fort', `Freinage appris, par rapport à la théorie. Couleur pleine à 15 %.${state.shown ? '' : ' Sans relevé des voitures, tout le tour est coloré : seules les zones de freinage comptent.'}`),
    losses: () => [swatch(COLOR.bad, "✕ Endroits où des voitures ont été perdues, jusqu'à cette génération"), element('p', `${lossCounts().total} depuis le début de l'étape`)],
  }[state.mode]());
}

const pair = () => (state.shown ? [state.first.trials.length ? state.first.centre : null, state.shown.centre] : [state.session?.before, state.session?.after]);
function moved() {
  const [before, after] = pair();
  if (!before || !after) return '';
  return `Écart maximal : ${decimal(Math.max(...after.offsets.map((v, i) => Math.abs(v - before.offsets[i]))), 2)} m.`;
}
function gained() {
  if (!state.shown) return '';
  const from = zoneTimes(state.first), to = zoneTimes(state.shown), total = to.reduce((sum, v, z) => sum + (v === null || from[z] === null ? 0 : from[z] - v), 0);
  return ` Total : ${decimal(Math.abs(total), 2)} s ${total >= 0 ? 'gagnées' : 'perdues'}.`;
}
function lossCounts() {
  const g = current(), zones = g?.zones ?? 1, counts = new Array(zones).fill(0);
  for (const other of state.session.series.slice(0, state.index + 1)) if (other.phase === g.phase) for (const [zone] of other.losses) counts[zone]++;
  return { counts, total: counts.reduce((a, b) => a + b, 0) };
}

function drawLive(course) {
  const now = performance.now();
  $('gaps').hidden = true;
  $('clock').textContent = '';
  map.begin();
  map.track(course);
  if (!live.now) return;
  live.now.cars.map((car, i) => i).sort((a, b) => b - a).forEach((i) => {
    const car = live.now.cars[i], place = live.place(course, i, now);
    if (!place || car.state === 'attend' || car.state === 'fini') return;
    if (car.state === 'perdue') map.cross(place.x, place.y, COLOR.bad); else map.car(place, centre(i) ? COLOR.centre : COLOR.other, centre(i) ? 7 : 5);
  });
}

function draw() {
  const { course, shown, mode } = state;
  if (!course || !state.session) { map.begin(); return; }
  if (state.live) return drawLive(course);
  const best = shown ? leader() : -1, step = shown?.sampleSeconds;
  if (shown && state.view === 'follow') {
    const place = data.at(shown.trials[followed()], state.time, step);
    if (place) map.view = { x: place.x, y: place.y, scale: state.near ? map.view.scale : 7 };
  }
  state.near = state.view === 'follow';
  gaps();
  map.begin();
  map.track(course);
  const [before, after] = pair(), zones = (value) => { const count = Math.round(course.nodes / 4); return Array.from({ length: count }, (_, k) => value(Math.floor(((k + 0.5) * course.nodes) / count))); };
  if (mode === 'gain' && shown) {
    const from = zoneTimes(state.first), to = zoneTimes(shown);
    map.bands(course, to.map((value, z) => (value === null || from[z] === null ? null : diverging((from[z] - value) / 0.1))));
  } else if ((mode === 'speed' || mode === 'brake') && after?.[mode].length === course.nodes) {
    const acts = mode === 'speed' ? data.cornering(course, after.offsets) : shown && !shown.trials[0].lost ? data.braking(course, shown.trials[0], step) : null;
    map.bands(course, zones((i) => (acts && !acts[i] ? null : diverging((after[mode][i] - 1) / (mode === 'speed' ? 0.05 : 0.15)))));
  }
  else if (mode === 'line' && after?.offsets.length === course.nodes) { if (before) map.line(course, before.offsets, '#d9dde3', 1.5); map.line(course, after.offsets, COLOR.centre, 2.5); }
  else if (mode === 'losses' && shown) {
    const { counts } = lossCounts();
    counts.forEach((count, z) => { if (count) { const [x, y] = map.offset(course, Math.floor(((z + 0.5) * course.nodes) / counts.length), 0); map.cross(x, y, COLOR.bad); map.text(x, y, `${count}`); } });
  }
  if (shown && mode !== 'losses') {
    const near = map.view.scale > 0.7, order = shown.trials.map((_, i) => i).filter((i) => i && i !== best);
    if (mode === 'cars' && state.picked !== null) map.bands(course, shown.winners.map((w) => (w === state.picked ? '#d28e05' : null)));
    for (const i of mode === 'cars' ? [...order, ...(best > 0 ? [best] : []), 0] : [followed()]) {
      const t = shown.trials[i], place = data.at(t, state.time, step), chosen = i === state.picked;
      if (!place) continue;
      if (mode === 'cars' && (near || i === best || i === 0)) map.trail(t, Math.floor(state.time / step) + 1, chosen ? '#efefef' : color(i, best), i === best || i === 0 || chosen ? 1.8 : 0.8);
      if (t.lost && place.done) map.cross(place.x, place.y, COLOR.bad);
      else map.car(place, color(i, best), i === best || i === 0 || chosen ? 6 : 4);
    }
  }
  const place = shown && data.at(shown.trials[followed()], state.time, step);
  $('time').value = state.time;
  $('clock').textContent = place ? `${decimal(Math.min(state.time, longest()), 1)} s · ${followed() ? `n° ${followed()}` : "l'IA"} à ${Math.round(place.speed * 3.6)} km/h` : '';
}

/** Les écarts tiennent en quelques dixièmes, invisibles sur le circuit : une échelle à part les montre. */
function gaps() {
  const { shown, time } = state, axis = $('gap-axis');
  $('gaps').hidden = !shown || state.mode !== 'cars' || shown.trials[0].lost;
  if ($('gaps').hidden) return;
  const best = leader(), step = shown.sampleSeconds, values = shown.trials.map((t) => data.gap(t, shown.trials[0], time, step));
  // Échelle stable dans une génération : la moitié au moins des essais y tient jusqu'à l'arrivée, les autres restent au bord.
  const spread = shown.trials.map((t) => (t.lost ? 0 : Math.abs(t.duration - shown.trials[0].duration))).sort((a, b) => a - b), span = [0.5, 1, 2, 5].find((s) => spread[Math.floor(spread.length / 2)] < 0.7 * s) ?? 10;
  const NS = 'http://www.w3.org/2000/svg', width = axis.clientWidth, x = (value) => width / 2 + Math.min(Math.max(value / span, -1), 1) * (width / 2 - 10);
  const make = (name, attributes, text) => { const made = document.createElementNS(NS, name); for (const [key, value] of Object.entries(attributes)) made.setAttribute(key, value); if (text) made.textContent = text; return made; };
  axis.replaceChildren(make('line', { x1: x(-span), x2: x(span), y1: 12, y2: 12 }), ...[-1, -0.5, 0, 0.5, 1].flatMap((k) => [make('line', { x1: x(k * span), x2: x(k * span), y1: 8, y2: 16 }), make('text', { x: x(k * span), y: 30 }, k ? `${k > 0 ? '+' : '−'}${decimal(Math.abs(k * span), span < 2 ? 2 : 1)} s` : "l'IA")]));
  const order = values.map((_, i) => i).filter((i) => values[i] !== null).sort((a, b) => (a === 0 || a === best) - (b === 0 || b === best) || b - a);
  for (const i of order) {
    const dot = make('circle', { cx: x(values[i]), cy: 12, r: i === 0 || i === best || i === state.picked ? 7 : 5, style: `fill:${color(i, best)}${i === state.picked ? ';stroke:#efefef' : ''}` });
    dot.append(make('title', {}, `${i ? `n° ${i}` : "l'IA"} : ${values[i] >= 0 ? '+' : '−'}${decimal(Math.abs(values[i]), 2)} s`));
    dot.addEventListener('click', () => { state.picked = state.picked === i ? null : i; panel(); draw(); });
    axis.append(dot);
  }
}

let last = 0, waiting = false;
function tick(now) {
  const elapsed = Math.min((now - last) / 1000, 0.1);
  last = now;
  if (state.playing && state.shown && !waiting) {
    state.time += elapsed * state.speed;
    if (state.time >= longest() + state.speed * 0.4) {
      if ($('chain').checked && state.index < state.session.series.length - 1) { waiting = true; go(state.index + 1, true).catch(report).finally(() => { waiting = false; }); }
      else { state.time = longest(); state.playing = false; buttons(); }
    }
    draw();
  } else if (state.live && state.course) draw();
  requestAnimationFrame(tick);
}

function report(error) { $('notice').hidden = false; $('notice').textContent = `Lecture impossible : ${error.message}`; }

/** Le tableau toutes les deux secondes ; l'apprentissage montré n'est relu que s'il a avancé. */
async function refresh() {
  try {
    const read = await data.board(), names = (list) => Object.fromEntries(list.map((item) => [item.id, item.name])), stages = names(read.stages), vehicles = names(read.vehicles);
    state.list = read.sessions.map((s) => ({ ...s, stageName: stages[s.stage], vehicleName: vehicles[s.vehicle] }));
    board.show(read);
    const info = state.list.find((item) => item.id === state.id), running = state.list.find((item) => item.live && item.now && item.tree === board.tree);
    // En direct, on suit le calcul d'un couple au suivant.
    if (state.live && !info?.now && running) return await open(running.id, undefined, true);
    if (!info) return;
    if (state.live && !info.now) state.live = false;
    const stamp = `${info.updated} ${info.live} ${Boolean(info.now)}`;
    if (!state.session || stamp === state.stamp) return;
    state.stamp = stamp;
    const id = state.id, known = state.session.series.length, atEnd = state.index >= known - 1, session = await data.session(id);
    if (state.id !== id) return;
    state.session = session;
    if (!state.course) { state.course = await data.course(id).catch(() => null); if (state.course) map.fit(state.course); }
    chart.show(session.series, phaseName);
    if (atEnd && !state.playing) await go(session.series.length - 1, false, state.live); else panel();
  } catch (error) { report(error); }
}

/** Positions du calcul en cours, deux fois par seconde. */
async function follow() {
  if (state.live && state.course) {
    const id = state.id, now = await data.live(id).catch(() => null);
    if (now && state.live && state.id === id) { live.read(state.course, now, performance.now()); direct(); buttons(); }
  }
  setTimeout(follow, 500);
}

async function main() {
  for (const speed of [1, 5, 20]) { const button = element('button', `× ${speed}`, { 'data-speed': speed }); button.addEventListener('click', () => { state.speed = speed; buttons(); }); $('speeds').append(button); }
  $('play').addEventListener('click', play);
  $('direct').addEventListener('click', () => { live.reset(); state.live = !state.live; panel(); draw(); });
  $('time').addEventListener('input', (event) => { state.time = +event.target.value; draw(); });
  $('generation').addEventListener('input', (event) => go(+event.target.value).catch(report));
  $('previous').addEventListener('click', () => go(state.index - 1, true).catch(report));
  $('next').addEventListener('click', () => go(state.index + 1, true).catch(report));
  for (const button of $('views').querySelectorAll('[data-view]')) button.addEventListener('click', () => { state.view = button.dataset.view; if (state.view === 'all') map.fit(state.course); draw(); buttons(); });
  $('help').addEventListener('click', () => $('guide').showModal());
  $('close').addEventListener('click', () => $('guide').close());
  addEventListener('resize', () => { if (state.course && state.view === 'all') map.fit(state.course); draw(); });
  addEventListener('keydown', (event) => {
    if (event.target.matches('input, select, button') || $('guide').open || !state.session) return;
    if (event.key === ' ') { event.preventDefault(); play(); }
    if (event.key === 'ArrowLeft') go(state.index - 1, true).catch(report);
    if (event.key === 'ArrowRight') go(state.index + 1, true).catch(report);
  });
  await refresh();
  // Rien d'écrit sur les lignes du jeu : on les lit une fois, pour savoir ce qui est à refaire.
  if (!board.data.campaigns.some((c) => c.tree === board.data.root && !c.observed)) board.send('start', { mode: 'status', couples: [], threads: 4 });
  const wanted = query.get('session') ?? (state.list.find((s) => s.live && s.now) ?? state.list.find((s) => s.live) ?? state.list.filter((s) => s.recorded).sort((x, y) => y.updated - x.updated)[0] ?? state.list[0])?.id;
  if (!wanted) { $('phase').textContent = 'Aucun apprentissage'; $('explain').textContent = 'Cocher des couples à gauche, puis Lancer.'; }
  else {
    await open(wanted, query.has('gen') ? query.get('gen') - 1 : undefined, !query.has('gen') && Boolean(state.list.find((s) => s.id === wanted)?.now));
    if (query.has('pick')) { state.picked = +query.get('pick'); panel(); draw(); }
  }
  follow();
  setInterval(refresh, 2000);
  requestAnimationFrame(tick);
}

function play() {
  if (!state.shown) return;
  if (state.live) { state.live = false; state.time = 0; panel(); }
  state.playing = !state.playing;
  if (state.playing && state.time >= longest()) state.time = 0;
  buttons();
}

main().catch(report);
