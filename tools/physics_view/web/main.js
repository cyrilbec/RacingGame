// Page : choix de la voiture et de la manœuvre, lecture, panneau d'explication, étiquettes des flèches.
import * as THREE from 'three';
import { OrbitControls } from 'three/addons/controls/OrbitControls.js';
import { loadClip, loadSheet, loadStage, loadStages, loadVehicles, requestLap, WHEELS } from './data.js';
import { Car } from './car.js';
import { Circuit, PEDAL, TrackMap } from './circuit.js';
import { Chart } from './chart.js';
import { COLOR } from './colors.js';
import { force, GEAR, number, partCard, units, VIEWS } from './texts.js';

const $ = (selector) => document.querySelector(selector);
const LABEL_COLOR = { load: COLOR.load, long: COLOR.long, lat: COLOR.lat, air: COLOR.air, mass: COLOR.mass, inertia: COLOR.warning };
const CAMERAS = { three: [3.65, 3.5, 1.9], side: [0, 6, 0.7], front: [6, 0.01, 0.8], top: [0, -0.02, 6], chase: [-7.2, 0.01, 2.4] };
const LAP = 'tour-';
const app = { vehicles: [], stages: [], car: null, clip: null, sheet: null, view: VIEWS[0], selected: null, playing: true, speed: 1, amplify: 2, tirePaint: 'grip', bodyOpacity: 0.35, token: 0 };

// --- Scène -------------------------------------------------------------------------------------------------------------
const renderer = new THREE.WebGLRenderer({ canvas: $('#canvas'), antialias: true });
renderer.setPixelRatio(Math.min(devicePixelRatio, 2));
const scene = new THREE.Scene();
scene.background = new THREE.Color('#14171c');
scene.fog = new THREE.Fog('#14171c', 14, 40);
const camera = new THREE.PerspectiveCamera(36, 1, 0.05, 80);
camera.up.set(0, 0, 1);
const controls = new OrbitControls(camera, renderer.domElement);
controls.enableDamping = true;
controls.minDistance = 0.8;
controls.maxDistance = 60;
controls.maxPolarAngle = Math.PI * 0.52;
scene.add(new THREE.HemisphereLight('#e8f0ff', '#3a3f48', 2.1));
const sun = new THREE.DirectionalLight('#ffffff', 2.2);
sun.position.set(3, 5, 7);
scene.add(sun);

const road = new THREE.Group(), GRID = 2;
const surface = new THREE.Mesh(new THREE.PlaneGeometry(120, 120), new THREE.MeshStandardMaterial({ color: '#23272e', roughness: 1, polygonOffset: true, polygonOffsetFactor: 2, polygonOffsetUnits: 2 }));
const grid = new THREE.GridHelper(120, 120 / GRID, '#3c434d', '#3c434d').rotateX(Math.PI / 2);
grid.position.z = 0.001;
road.add(surface, grid);
scene.add(road);
let kerb = null, circuit = null;

function buildKerb(data) {
  if (kerb) { scene.remove(kerb); kerb.geometry.dispose(); kerb = null; }
  if (!data) return;
  const count = data.heights.length, positions = new Float32Array(count * 12), colors = new Float32Array(count * 12), index = [], red = new THREE.Color('#c23a35'), white = new THREE.Color('#e8e8e8');
  data.heights.forEach((height, i) => {
    const x = data.start + i * data.step, paint = Math.floor((i * data.step) / 0.8) % 2 ? red : white;
    [[data.inner, 0], [data.inner, height], [data.outer, height], [data.outer, 0]].forEach(([y, z], k) => { positions.set([x, y, z], (i * 4 + k) * 3); paint.toArray(colors, (i * 4 + k) * 3); });
    if (i) for (let k = 0; k < 3; k++) { const p = (i - 1) * 4 + k, q = i * 4 + k; index.push(p, q, p + 1, q, q + 1, p + 1); }
  });
  const geometry = new THREE.BufferGeometry();
  geometry.setAttribute('position', new THREE.BufferAttribute(positions, 3));
  geometry.setAttribute('color', new THREE.BufferAttribute(colors, 3));
  geometry.setIndex(index);
  geometry.computeVertexNormals();
  kerb = new THREE.Mesh(geometry, new THREE.MeshStandardMaterial({ vertexColors: true, side: THREE.DoubleSide, roughness: 0.9 }));
  kerb.matrixAutoUpdate = false;
  kerb.frustumCulled = false;
  scene.add(kerb);
}

/** Remplace la route plate par le circuit d'un tour de l'IA, ou la remet. */
function setCircuit(next) {
  if (circuit) { scene.remove(circuit.root); circuit.dispose(); }
  circuit = next;
  road.visible = !next;
  scene.fog.near = next ? 60 : 14;
  scene.fog.far = next ? 320 : 40;
  camera.near = next ? 0.2 : 0.05;
  camera.far = next ? 400 : 80;
  camera.updateProjectionMatrix();
  if (next) scene.add(next.root);
}

/** La voiture reste au centre, face au même côté ; la route défile et tourne sous elle. */
const world = new THREE.Matrix4(), snapped = new THREE.Vector3();
function placeRoad() {
  if (circuit) return circuit.update();
  const x = app.clip.get('position', 0), y = app.clip.get('position', 1), yaw = app.car.pose.yaw;
  world.makeRotationZ(-yaw).multiply(new THREE.Matrix4().makeTranslation(-x, -y, 0));
  snapped.set(Math.round(x / GRID) * GRID, Math.round(y / GRID) * GRID, 0).applyMatrix4(world);
  road.position.copy(snapped);
  road.rotation.z = -yaw;
  kerb?.matrix.copy(world);
}

// --- Étiquettes --------------------------------------------------------------------------------------------------------
const tags = [];
const projected = new THREE.Vector3();
function placeLabels(width, height) {
  const labels = app.car.labels, taken = [];
  labels.forEach((label, i) => {
    let tag = tags[i];
    if (!tag) { tag = document.createElement('span'); $('#labels').append(tag); tags.push(tag); }
    projected.copy(label.position).project(camera);
    const hidden = projected.z > 1 || (app.selected && app.selected !== label.part);
    tag.hidden = hidden;
    if (hidden) return;
    const x = (projected.x + 1) * width / 2 + 8;
    let y = (1 - projected.y) * height / 2 - 10;
    // Deux étiquettes ne se recouvrent pas : la suivante descend.
    for (const box of taken) if (Math.abs(box.x - x) < 74 && Math.abs(box.y - y) < 21) y = box.y + 21;
    taken.push({ x, y });
    tag.textContent = label.kind === 'inertia' ? `${number(label.newtons / (app.clip.get('mass') * 9.80665), 1)} g` : force(label.newtons);
    tag.style.borderColor = LABEL_COLOR[label.kind];
    tag.style.transform = `translate(${x.toFixed(1)}px, ${y.toFixed(1)}px)`;
  });
  for (let i = labels.length; i < tags.length; i++) tags[i].hidden = true;
}

// --- Rubriques et organes ----------------------------------------------------------------------------------------------
const matches = (view, id) => view.parts === null || view.parts.some((part) => id === part || id.replace(/\d$/, '') === part);
const viewState = () => ({ amplify: app.amplify, tirePaint: app.view.paint ? app.tirePaint : 'grip', selected: app.selected, arrows: new Set(app.view.arrows), active: (id) => (app.selected ? app.selected === id : matches(app.view, id)) });
const chart = new Chart($('#chart'), (time) => seek(time)), map = new TrackMap($('#map'), (time) => seek(time));
const TRACE = [[PEDAL.throttle, 'Trajectoire : gaz'], [PEDAL.brake, 'Trajectoire : frein']];
let context = {}, card = null;

function selectView(view) {
  app.view = view;
  app.selected = null;
  renderPanel();
}
function selectPart(id) {
  app.selected = id;
  renderPanel();
}

function renderPanel() {
  const { view, selected } = app;
  card = selected ? partCard(selected, context) : null;
  document.querySelectorAll('#views button').forEach((button, i) => { button.classList.toggle('on', VIEWS[i] === view); button.setAttribute('aria-pressed', VIEWS[i] === view); });
  $('#back').hidden = !card;
  $('#panel h1').textContent = card?.title ?? view.name;
  $('#role').textContent = card?.role ?? view.intro;
  $('#tiles-block').hidden = Boolean(card) || !view.tile;
  $('#tiles-title').textContent = view.tileTitle ?? '';
  $('#paint-tool').hidden = !view.paint;
  $('#legend').replaceChildren(...[...view.legend, ...(app.clip.lap ? TRACE : [])].map(([color, text]) => { const item = document.createElement('span'); item.style.setProperty('--c', color); item.textContent = text; return item; }));
  const ids = [...app.car.parts.keys()].filter((id) => matches(view, id));
  $('#parts').replaceChildren(...ids.map((id) => { const button = document.createElement('button'); button.type = 'button'; button.textContent = partCard(id, context).title; button.classList.toggle('on', id === selected); button.addEventListener('click', () => selectPart(id)); return button; }));
  $('#rows').replaceChildren();
  $('#panel').scrollTop = 0;
  chart.show(app.clip, card?.chart ?? view.chart(app.clip));
  updatePanel();
}

const tiles = WHEELS.map((name, wheel) => {
  const button = document.createElement('button');
  button.type = 'button';
  button.innerHTML = `<small>${name[0].toUpperCase()}${name.slice(1)}</small><b></b><i></i>`;
  button.addEventListener('click', () => selectPart(`${{ suspension: 'spring', brakes: 'brake' }[app.view.id] ?? 'tire'}${wheel}`));
  $('#tiles').append(button);
  return { value: button.querySelector('b'), bar: button.querySelector('i') };
});

/** Une unité ou une ponctuation double ne passe pas seule à la ligne. */
const bind = (text) => text.replace(/ (?=[%°:;!?»])/g, '\u00a0').replace(/(\d) (?=(kg|N|km|cm|mm|s|g|tr|bar|ch|kW|m)\b)/g, '$1\u00a0');
function setText(element, raw) { const text = bind(String(raw)); if (element.textContent !== text) element.textContent = text; }

function updatePanel() {
  const { clip, view } = app, source = card ?? view, lines = source.now(clip, context), list = $('#now');
  while (list.children.length < lines.length) list.append(document.createElement('li'));
  while (list.children.length > lines.length) list.lastChild.remove();
  lines.forEach((line, i) => setText(list.children[i], line));
  if (!card && view.tile) tiles.forEach((tile, wheel) => {
    const { text, share, color } = view.tile(clip, wheel);
    setText(tile.value, text);
    tile.bar.style.setProperty('--w', `${(share * 100).toFixed(1)}%`);
    tile.bar.style.setProperty('--c', color);
  });
  const rows = source.rows?.(clip) ?? [], table = $('#rows');
  if (table.children.length !== rows.length * 2) table.replaceChildren(...rows.flatMap(([label, , , title]) => { const dt = document.createElement('dt'); dt.textContent = label; if (title) dt.title = title; return [dt, document.createElement('dd')]; }));
  rows.forEach(([, value, color], i) => { const cell = table.children[i * 2 + 1]; setText(cell, value); cell.style.setProperty('--c', color ?? 'transparent'); });
  chart.update();
}

/** Temps au tour : 2:02,4. */
const lapTime = (seconds, digits) => {
  const rounded = Number(seconds.toFixed(digits)), minutes = Math.floor(rounded / 60);
  return `${minutes}:${(rounded - minutes * 60).toFixed(digits).padStart(3 + digits, '0').replace('.', ',')}`;
};

function updateDriver() {
  const { clip } = app, step = clip.step(), index = clip.steps.indexOf(step);
  setText($('#story strong'), step.title);
  setText($('#story span'), step.text);
  document.querySelectorAll('#steps button').forEach((button, i) => button.classList.toggle('on', i === index));
  $('#steer').setAttribute('transform', `rotate(${(-clip.get('controls', 0) * 57.2958).toFixed(1)})`);
  $('#throttle').style.height = `${clip.get('controls', 1) * 100}%`;
  $('#brake').style.height = `${clip.get('controls', 2) * 100}%`;
  setText($('#speed'), number(clip.get('speed') * 3.6));
  setText($('#gear'), clip.near('gear') === 0 ? 'N' : GEAR(clip.near('gear')));
  setText($('#clock'), clip.lap ? `${lapTime(Math.max(0, clip.time - clip.lap.start), 1)} / ${lapTime(clip.lap.seconds, 1)}` : `${number(clip.time, 1)} / ${number(clip.duration, 1)} s`);
  map.update();
  if (document.activeElement !== $('#time') || app.playing) $('#time').value = clip.time;
}

// --- Lecture -----------------------------------------------------------------------------------------------------------
function setPlaying(playing) {
  app.playing = playing;
  $('#play').textContent = playing ? 'Pause' : 'Lecture';
  $('#play').setAttribute('aria-label', playing ? 'Mettre en pause' : 'Lire');
}
function seek(time) {
  app.clip.seek(time);
  dirty = true;
}
let previous = performance.now(), dirty = true, lastPanel = 0;

function frame(now) {
  requestAnimationFrame(frame);
  const real = Math.min((now - previous) / 1000, 0.1);
  previous = now;
  resize();
  controls.update();
  if (!app.clip || !app.car) return renderer.render(scene, camera);
  let elapsed = 0;
  if (app.playing) {
    elapsed = real * app.speed;
    // Fin de la manœuvre : une seconde d'arrêt sur image, puis reprise au début.
    app.ending = app.clip.time >= app.clip.duration ? (app.ending ?? 0) + real : 0;
    if (app.ending > 1) app.clip.seek(0);
    else { const before = app.clip.time; app.clip.seek(before + elapsed); elapsed = app.clip.time - before; }
  }
  if (app.playing || dirty) {
    app.car.update(app.clip, viewState(), elapsed);
    placeRoad();
    updateDriver();
    if (dirty || now - lastPanel > 120) { updatePanel(); lastPanel = now; }
    dirty = false;
  }
  renderer.render(scene, camera);
  placeLabels(renderer.domElement.clientWidth, renderer.domElement.clientHeight);
}

function resize() {
  const { clientWidth: width, clientHeight: height } = $('#stage'), size = renderer.getSize(new THREE.Vector2());
  if (size.x === width && size.y === height) return;
  renderer.setSize(width, height, false);
  camera.aspect = width / height;
  camera.updateProjectionMatrix();
}
function setCamera(name) {
  app.camera = name;
  controls.target.set(-0.05, 0, name === 'chase' ? 0.8 : 0.42);
  // Une fenêtre étroite recule la caméra pour garder la voiture entière.
  const { clientWidth: width, clientHeight: height } = $('#stage'), back = Math.max(1, 1.55 / (width / height)) * ((app.length ?? 4.6) / 4.6) * 1.08;
  camera.position.fromArray(CAMERAS[name]).multiplyScalar(back).add(controls.target);
  controls.update();
}

// --- Chargement --------------------------------------------------------------------------------------------------------
function status(text) {
  $('#status').hidden = !text;
  $('#status').textContent = text ?? '';
}

async function openManeuver(id) {
  app.maneuver = id;
  const token = ++app.token, vehicle = app.sheet.id, stage = app.stages.find((item) => LAP + item.id === id);
  if (stage) {
    // Le premier calcul d'un couple prend le temps de deux tours simulés ; la manœuvre en cours continue pendant ce temps.
    const started = performance.now(), tell = () => { if (token === app.token) status(`L'IA roule à ${stage.name} : un tour de chauffe, puis le tour enregistré. ${Math.round((performance.now() - started) / 1000)} s (environ une minute la première fois)`); };
    const timer = setInterval(tell, 1000);
    tell();
    // L'échec d'un tour abandonné entre-temps ne concerne plus la scène affichée.
    try { await requestLap(vehicle, stage.id); } catch (error) { if (token === app.token) throw error; } finally { clearInterval(timer); }
    if (token !== app.token) return;
  }
  const [clip, ground] = await Promise.all([loadClip(vehicle, id), stage ? loadStage(stage.id) : null]);
  if (token !== app.token) return;
  status(null);
  setCircuit(stage ? new Circuit(ground, clip) : null);
  // Sur un circuit la vue de derrière montre la route qui vient, sauf si un autre point de vue a été choisi.
  if (!app.cameraChosen && Boolean(stage) !== (app.camera === 'chase')) setCamera(stage ? 'chase' : 'three');
  clip.seek(0);
  app.clip = clip;
  app.ending = 0;
  buildKerb(clip.kerb);
  const item = app.sheet.maneuvers.find((maneuver) => maneuver.id === id);
  $('#maneuver').value = id;
  $('#summary').textContent = stage ? `L'IA du jeu fait un tour lancé en ${lapTime(clip.lap.seconds, 3)}, seule en piste, sur route sèche.${clip.lap.careful ? ' Pilote prudent : à la limite, elle sort de sa trajectoire ici.' : ''}` : item.summary;
  map.show(clip);
  $('#time').max = clip.duration;
  $('#steps').replaceChildren(...clip.steps.map((step, i) => {
    const button = document.createElement('button'), next = clip.steps.slice(i + 1).find((other) => !clip.lap || other.mark)?.t ?? clip.duration;
    button.type = 'button';
    button.title = step.title;
    // Un tour compte des dizaines d'étapes : la frise n'en montre que les numéros de virage.
    button.textContent = !clip.lap ? step.title : (next - step.t) / clip.duration > 0.028 ? step.mark ?? '' : '';
    button.hidden = Boolean(clip.lap) && !step.mark;
    button.style.setProperty('--x', `${(step.t / clip.duration) * 100}%`);
    button.style.setProperty('--w', `${((next - step.t) / clip.duration) * 100}%`);
    button.addEventListener('click', () => seek(step.t));
    return button;
  }));
  dirty = true;
  renderPanel();
}

async function openVehicle(id, maneuver, time = 0) {
  const token = ++app.token;
  status('Chargement de la voiture…');
  const entry = app.vehicles.find((item) => item.id === id), [sheet, rest] = await Promise.all([loadSheet(id), loadClip(id, 'arret')]);
  if (token !== app.token) return;
  const car = new Car(sheet, entry);
  car.setRest(rest);
  const load = [0, 1, 2, 3].map((k) => rest.at('load', 100, k));
  context = { sheet, restFront: (load[0] + load[1]) / load.reduce((a, b) => a + b, 0) };
  if (app.car) scene.remove(app.car.root);
  setCircuit(null);
  Object.assign(app, { car, sheet, clip: rest, selected: null });
  scene.add(car.root);
  $('#vehicle').value = id;
  const group = (label, options) => { const element = document.createElement('optgroup'); element.label = label; element.append(...options); return element; };
  $('#maneuver').replaceChildren(group('Manœuvres', sheet.maneuvers.map((item) => new Option(item.title, item.id))), group('Tour de l\'IA', app.stages.map((item) => new Option(item.name, LAP + item.id))));
  const known = sheet.maneuvers.some((item) => item.id === maneuver) || app.stages.some((item) => LAP + item.id === maneuver);
  let failure = null;
  try { await openManeuver(known ? maneuver : 'virage'); } catch (error) {
    // Un tour impossible ne bloque pas la voiture : retour à une manœuvre.
    if (!maneuver?.startsWith(LAP)) throw error;
    console.error(error);
    failure = `Tour impossible avec cette voiture, retour à une manœuvre : ${error.message}`;
    await openManeuver('virage');
  }
  if (time) seek(time);
  if (app.length !== entry.model.length) { app.length = entry.model.length ?? 4.6; setCamera(app.camera); }
  if (entry.model.file && entry.model.length) {
    status('Chargement de la carrosserie…');
    try {
      await car.loadBody(`/model/${id}`, entry.model.length);
      car.setBodyOpacity(app.bodyOpacity);
      dirty = true;
    } catch (error) {
      console.error(error);
      return status('La carrosserie ne s\'est pas chargée. Les organes restent affichés.');
    }
  }
  if (app.car === car) status(failure);
}

const fail = (error) => { console.error(error); status(`Chargement impossible : ${error.message}`); };

// --- Commandes ---------------------------------------------------------------------------------------------------------
$('#views').append(...VIEWS.map((view) => { const button = document.createElement('button'); button.type = 'button'; button.textContent = view.name; button.addEventListener('click', () => { selectView(view); dirty = true; }); return button; }));
$('#vehicle').addEventListener('change', (event) => openVehicle(event.target.value, app.maneuver).catch(fail));
$('#maneuver').addEventListener('change', (event) => openManeuver(event.target.value).catch((error) => { fail(error); app.maneuver = app.clip.maneuver; $('#maneuver').value = app.clip.maneuver; }));
$('#back').addEventListener('click', () => selectView(app.view));
$('#play').addEventListener('click', () => setPlaying(!app.playing));
$('#time').addEventListener('input', (event) => { setPlaying(false); seek(Number(event.target.value)); });
$('#body').addEventListener('input', (event) => { app.bodyOpacity = Number(event.target.value); app.car?.setBodyOpacity(app.bodyOpacity); });
$('#amplify').addEventListener('change', (event) => { app.amplify = Number(event.target.value); dirty = true; });
$('#units').addEventListener('change', (event) => { units.force = event.target.value; dirty = true; chart.key = null; renderPanel(); });
$('#paint').addEventListener('change', (event) => { app.tirePaint = event.target.value; dirty = true; });
$('#help').addEventListener('click', () => $('#guide').showModal());
document.querySelectorAll('[data-camera]').forEach((button) => button.addEventListener('click', () => { app.cameraChosen = true; setCamera(button.dataset.camera); }));
document.querySelectorAll('[data-speed]').forEach((button) => button.addEventListener('click', () => { app.speed = Number(button.dataset.speed); document.querySelectorAll('[data-speed]').forEach((other) => other.classList.toggle('on', other === button)); }));
addEventListener('keydown', (event) => {
  if (!app.clip || $('#guide').open || event.ctrlKey || event.altKey || event.metaKey || ['SELECT', 'INPUT'].includes(event.target.tagName)) return;
  if (event.key === ' ') { if (event.target.tagName !== 'BUTTON') { event.preventDefault(); setPlaying(!app.playing); } }
  else if (event.key === 'ArrowLeft' || event.key === 'ArrowRight') { setPlaying(false); seek(app.clip.time + (event.key === 'ArrowLeft' ? -1 : 1) / app.clip.hz); }
  else if (event.key === 'Escape' && app.selected) { selectView(app.view); dirty = true; }
  else if (VIEWS[Number(event.key) - 1]) { selectView(VIEWS[Number(event.key) - 1]); dirty = true; }
});

// Un clic sans glisser choisit l'organe sous le curseur, d'abord parmi ceux de la rubrique.
const pointer = new THREE.Vector2(), raycaster = new THREE.Raycaster();
let pressed = null;
function pick(event) {
  const box = renderer.domElement.getBoundingClientRect();
  pointer.set(((event.clientX - box.left) / box.width) * 2 - 1, 1 - ((event.clientY - box.top) / box.height) * 2);
  raycaster.setFromCamera(pointer, camera);
  const hits = raycaster.intersectObject(app.car.root, true).map((hit) => hit.object.userData.part).filter((id) => id && partCard(id, context)), inView = hits.filter((id) => matches(app.view, id));
  // Le pneu entoure le frein, la jante et les arbres : un organe caché derrière lui passe devant.
  return inView.find((id) => !id.startsWith('tire')) ?? inView[0] ?? hits[0] ?? null;
}
renderer.domElement.addEventListener('pointerdown', (event) => { pressed = { x: event.clientX, y: event.clientY }; });
renderer.domElement.addEventListener('pointerup', (event) => {
  if (!app.car || !pressed || Math.hypot(event.clientX - pressed.x, event.clientY - pressed.y) > 4) return;
  const id = pick(event);
  if (id) selectPart(id); else selectView(app.view);
  dirty = true;
});
renderer.domElement.addEventListener('pointermove', (event) => { if (app.car && !event.buttons) renderer.domElement.style.cursor = pick(event) ? 'pointer' : 'grab'; });

// --- Départ ------------------------------------------------------------------------------------------------------------
// Adresse directe : ?vehicle=…&maneuver=…&view=…&part=…&t=…&camera=… (à l'instant t, lecture en pause).
async function start() {
  const query = new URLSearchParams(location.search);
  setPlaying(!query.has('t'));
  app.cameraChosen = Boolean(CAMERAS[query.get('camera')]);
  setCamera(app.cameraChosen ? query.get('camera') : 'three');
  requestAnimationFrame(frame);
  [app.vehicles, app.stages] = await Promise.all([loadVehicles(), loadStages()]);
  $('#vehicle').replaceChildren(...app.vehicles.map((item) => new Option(item.name, item.id)));
  app.view = VIEWS.find((view) => view.id === query.get('view')) ?? VIEWS[0];
  const wanted = app.vehicles.find((item) => item.id === query.get('vehicle')) ?? app.vehicles[0];
  await openVehicle(wanted.id, query.get('maneuver'), Number(query.get('t')) || 0);
  if (query.has('part') && app.car.parts.has(query.get('part'))) selectPart(query.get('part'));
  document.body.dataset.ready = 'true';
}
start().catch(fail);
