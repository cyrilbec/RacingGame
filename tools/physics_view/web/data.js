// Lecture des enregistrements : un canal par grandeur, interpolé à l'instant courant.

/** Points de suspension d'une roue, dans l'ordre du canal « linkage » (PhysicsViewRecorder.cs). */
export const POINT = {
  center: 0, axis: 1, contact: 2, upperOuter: 3, lowerOuter: 4, tieInner: 5, tieOuter: 6,
  springInner: 7, springOuter: 8, upperInner0: 9, upperInner1: 10, lowerInner0: 11, lowerInner1: 12, count: 13,
};
export const VERSION = 1;
export const WHEELS = ['avant gauche', 'avant droit', 'arrière gauche', 'arrière droit'];

export class Clip {
  constructor(json) {
    if (json.version !== VERSION) throw new Error(`Enregistrement au format ${json.version}, page au format ${VERSION} : relancer view.py avec --rebuild.`);
    this.maneuver = json.maneuver;
    this.hz = json.hz;
    this.frames = json.frames;
    this.steps = json.steps;
    this.kerb = json.kerb ?? null;
    this.lap = json.lap ?? null;
    this.channels = json.channels;
    this.duration = (json.frames - 1) / json.hz;
    this.seek(0);
  }

  seek(time) {
    const x = Math.min(Math.max(time, 0), this.duration) * this.hz;
    this.time = x / this.hz;
    this.i = Math.min(Math.floor(x), this.frames - 1);
    this.j = Math.min(this.i + 1, this.frames - 1);
    this.f = x - this.i;
  }

  /** Valeur interpolée ; null si la voiture ne publie pas cette grandeur. */
  get(name, k = 0) {
    const { n, v } = this.channels[name];
    const a = v[this.i * n + k], b = v[this.j * n + k];
    return a === null || b === null ? null : a + (b - a) * this.f;
  }

  /** Valeur de l'image la plus proche, pour les états (rapport, embrayage). */
  near(name, k = 0) {
    const { n, v } = this.channels[name];
    return v[(this.f < 0.5 ? this.i : this.j) * n + k];
  }

  at(name, frame, k = 0) {
    const { n, v } = this.channels[name];
    return v[Math.min(Math.max(frame, 0), this.frames - 1) * n + k];
  }

  point(wheel, point, out) {
    const k = (wheel * POINT.count + point) * 3;
    return out.set(this.get('linkage', k), this.get('linkage', k + 1), this.get('linkage', k + 2));
  }

  /** Moyenne sur les dernières `seconds`, pour des chiffres lisibles malgré les vibrations. */
  smooth(name, k = 0, seconds = 0.15) {
    const from = Math.max(0, this.i - Math.round(seconds * this.hz));
    let sum = 0;
    for (let frame = from; frame <= this.i; frame++) {
      const value = this.at(name, frame, k);
      if (value === null) return null;
      sum += value;
    }
    return sum / (this.i - from + 1);
  }

  step() {
    let current = this.steps[0];
    for (const step of this.steps) if (this.time >= step.t - 1e-6) current = step;
    return current;
  }
}

const cache = new Map();

async function json(url) {
  const response = await fetch(url);
  if (!response.ok) throw new Error(`${url} : ${response.status}`);
  return response.json();
}

export const loadVehicles = () => json('/api/vehicles');
export const loadSheet = (vehicle) => json(`/data/${vehicle}/vehicle.json`);

export const loadStages = () => json('/api/stages');
export const loadStage = (stage) => json(`/data/stages/${stage}.json`);

/** Demande le tour de l'IA au serveur, qui le calcule s'il manque ou s'il est périmé. */
export async function requestLap(vehicle, stage) {
  const response = await fetch(`/api/lap/${vehicle}/${stage}`, { method: 'POST', headers: { 'X-Physics-View': '1' } });
  if (!response.ok) throw new Error(`tour de l'IA refusé (${response.status})`);
  const { error } = await response.json();
  if (error) throw new Error(error);
}

export async function loadClip(vehicle, maneuver) {
  const key = `${vehicle}/${maneuver}`;
  // Un tour pèse environ trente fois une manœuvre : un seul reste en mémoire.
  if (maneuver.startsWith('tour-')) for (const other of cache.keys()) if (other !== key && other.includes('/tour-')) cache.delete(other);
  if (!cache.has(key)) cache.set(key, json(`/data/${key}.json`).then((data) => new Clip(data)).catch((error) => { cache.delete(key); throw error; }));
  return cache.get(key);
}
