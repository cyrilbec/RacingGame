// Lecture des relevés : entiers et écarts du fichier rendus en mètres, m/s et secondes.
const read = async (url) => { const answer = await fetch(url); if (!answer.ok) throw new Error(`${url} : ${answer.status}`); return answer.json(); };
const scaled = (values, scale) => Float64Array.from(values, (value) => value * scale);
const summed = (steps) => { let at = 0; return Float64Array.from(steps, (step) => (at += step) / 100); };

export const board = () => read('api/board');
export const live = (id) => read(`api/live/${id}`);

/** Couloir du circuit : axe, droite et limites, nœud par nœud. */
export async function course(id) {
  const raw = await read(`api/file/${id}/course.json`);
  return { ...raw, x: scaled(raw.x, 0.01), y: scaled(raw.y, 0.01), rightX: scaled(raw.rightX, 0.001), rightY: scaled(raw.rightY, 0.001), lower: scaled(raw.lower, 0.01), upper: scaled(raw.upper, 0.01) };
}

const tuning = (raw) => ({ offsets: scaled(raw.offsets, 0.01), speed: scaled(raw.speed, 0.001), brake: scaled(raw.brake, 0.001) });
const plain = (raw) => raw && { offsets: raw.offsetsMeters, speed: raw.speedScale, brake: raw.brakeScale };

/** Générations d'un couple, relevées ou, à défaut, lues dans le journal du calcul (courbe seule). */
export async function session(id) {
  const raw = await read(`api/session/${id}`);
  let series = raw.generations.map((g) => ({ ...g, centre: g.scores[0], best: g.bestScore, lost: g.losses.length }));
  if (!series.length) series = raw.journal.map((line) => /étape (\d), génération (\d+)\/(\d+) : centre (\S+) s, meilleur (\S+) s, perdus (\d+)/.exec(line)).filter(Boolean).map((m) => {
    const number = (text) => (Number.isFinite(parseFloat(text)) ? parseFloat(text) : null);
    return { step: +m[1], attempt: 0, generation: m[2] - 1, generations: +m[3], centre: number(m[4]), best: number(m[5]), lost: +m[6], scores: null, losses: [] };
  });
  // Une étape recommence quand le numéro de génération repart : c'est une nouvelle recherche, ses temps ne se comparent pas à la précédente.
  let phase = -1;
  series.forEach((g, i) => { if (!i || g.step !== series[i - 1].step || g.attempt !== series[i - 1].attempt || g.generation <= series[i - 1].generation) phase++; g.phase = phase; });
  return { ...raw, series, before: plain(raw.before), after: plain(raw.after) };
}

const kept = new Map();
/** Une génération entière, avec ses trajectoires ; les dernières lues restent en mémoire. */
export async function generation(id, file) {
  const key = `${id}/${file}`;
  if (!kept.has(key)) {
    if (kept.size > 40) kept.delete(kept.keys().next().value);
    kept.set(key, read(`api/file/${key}`).then((raw) => ({
      ...raw, centre: tuning(raw.centre), best: tuning(raw.best),
      trials: raw.trials.map((t) => ({ ...t, x: summed(t.x), y: summed(t.y), speed: scaled(t.speed, 0.01), duration: Math.max(0, t.x.length - 1) * raw.sampleSeconds })),
    })).catch((error) => { kept.delete(key); throw error; }));
  }
  return kept.get(key);
}

/** Position d'un essai à un instant : courbe de Catmull-Rom entre les relevés, assez fine pour un relevé tous les 0,2 s. */
export function at(trial, seconds, step) {
  const last = trial.x.length - 1;
  if (last < 0) return null;
  const u = Math.min(Math.max(seconds / step, 0), last), i = Math.min(Math.floor(u), Math.max(0, last - 1)), t = u - i;
  const point = (values) => {
    const b = values[i], c = values[Math.min(i + 1, last)], a = i ? values[i - 1] : 2 * b - c, d = i + 2 <= last ? values[i + 2] : 2 * c - b;
    return [b + 0.5 * t * (c - a + t * (2 * a - 5 * b + 4 * c - d + t * (3 * (b - c) + d - a))), 0.5 * (c - a) + t * (2 * a - 5 * b + 4 * c - d) + 1.5 * t * t * (3 * (b - c) + d - a)];
  };
  const [x, dx] = point(trial.x), [y, dy] = point(trial.y);
  return { x, y, heading: Math.atan2(dy, dx), speed: trial.speed[Math.min(Math.round(u), last)], done: u >= last };
}

/** Retard (s) d'un essai sur un autre au même endroit du tour : quand la référence est-elle passée là ? Nul si l'essai est arrêté ou trop loin. */
export function gap(trial, reference, seconds, step) {
  const place = at(trial, seconds, step), middle = Math.round(seconds / step);
  if (!place || (place.done && trial.lost)) return null;
  let best = 400, when = null;
  for (let i = Math.max(0, middle - 40); i < Math.min(reference.x.length - 1, middle + 40); i++) {
    const dx = reference.x[i + 1] - reference.x[i], dy = reference.y[i + 1] - reference.y[i];
    const t = Math.min(Math.max(((place.x - reference.x[i]) * dx + (place.y - reference.y[i]) * dy) / (dx * dx + dy * dy || 1), 0), 1);
    const distance = (place.x - reference.x[i] - t * dx) ** 2 + (place.y - reference.y[i] - t * dy) ** 2;
    if (distance < best) { best = distance; when = (i + t) * step; }
  }
  return when === null ? null : Math.min(seconds, trial.duration) - when;
}

/** Nœuds où un réglage agit : la vitesse en virage sous 300 m de rayon ; le freinage là où l'IA ralentit vraiment (inconnu sans relevé). */
export function cornering(course, offsets) {
  const n = course.nodes, x = (i) => course.x[(i + n) % n] + course.rightX[(i + n) % n] * offsets[(i + n) % n], y = (i) => course.y[(i + n) % n] + course.rightY[(i + n) % n] * offsets[(i + n) % n];
  return Array.from({ length: n }, (_, i) => {
    const a = Math.atan2(y(i) - y(i - 3), x(i) - x(i - 3)), b = Math.atan2(y(i + 3) - y(i), x(i + 3) - x(i)), turn = Math.abs(Math.atan2(Math.sin(b - a), Math.cos(b - a)));
    return turn / (3 * course.spacingMeters) > 1 / 300;
  });
}
export function braking(course, trial, step) {
  const found = new Array(course.nodes).fill(false);
  let node = 0;
  for (let i = 1; i < trial.x.length; i++) {
    let best = Infinity, from = node;
    for (let k = 0; k < 40; k++) { const j = (from + k) % course.nodes, d = (course.x[j] - trial.x[i]) ** 2 + (course.y[j] - trial.y[i]) ** 2; if (d < best) { best = d; node = j; } }
    if ((trial.speed[i - 1] - trial.speed[i]) / step > 3) for (let j = from; j !== node; j = (j + 1) % course.nodes) found[j] = true;
  }
  return found;
}
