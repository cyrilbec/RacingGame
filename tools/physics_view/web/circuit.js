// Circuit d'un tour de l'IA : bande de terrain lue par le solveur, trajectoire colorée par les pédales, et plan cliquable.
import * as THREE from 'three';
import { COLOR } from './colors.js';

// Matières du solveur (SurfaceMaterialId) : bitume, vibreur, herbe, gravier, sable, neige, glace, terre.
const GROUND = ['#2b3038', '#c23a35', '#2f4b30', '#6d6149', '#7d6f4c', '#d5dbe2', '#a9c3d4', '#54452f'].map((hex) => new THREE.Color(hex));
const KERB = 1, WHITE = new THREE.Color('#e4e4e4'), STRIPE_ROWS = 5;
export const PEDAL = { throttle: COLOR.good, brake: COLOR.critical, coast: '#c3c8d0' };

const pedalAt = (clip, frame) => (clip.at('controls', frame, 2) > 0.05 ? PEDAL.brake : clip.at('controls', frame, 1) > 0.3 ? PEDAL.throttle : PEDAL.coast);

function mesh(positions, colors, index, options) {
  const geometry = new THREE.BufferGeometry();
  geometry.setAttribute('position', new THREE.BufferAttribute(positions, 3));
  geometry.setAttribute('color', new THREE.BufferAttribute(colors, 3, true));
  geometry.setIndex(new THREE.BufferAttribute(index, 1));
  const result = new THREE.Mesh(geometry, options.material);
  result.frustumCulled = false;
  return result;
}

/** Sol du circuit, dans le repère du monde. Une couleur par carreau : les bords des vibreurs restent nets. */
function buildGround(stage) {
  const { rows, columns, columnSpacing } = stage, half = ((columns - 1) * columnSpacing) / 2, quads = (rows.length - (stage.loop ? 0 : 1)) * (columns - 1);
  const positions = new Float32Array(quads * 12), colors = new Uint8Array(quads * 12), index = new Uint32Array(quads * 6), paint = new THREE.Color();
  let quad = 0;
  const put = (row, column, corner) => {
    const [x, y, z, lx, ly, heights] = row, offset = column * columnSpacing - half;
    positions.set([x + lx * offset, y + ly * offset, z + heights[column] / 100], (quad * 4 + corner) * 3);
  };
  for (let r = 0; r + (stage.loop ? 0 : 1) < rows.length; r++) {
    const a = rows[r], b = rows[(r + 1) % rows.length];
    for (let c = 0; c + 1 < columns; c++) {
      if (a[5][c] === null || a[5][c + 1] === null || b[5][c] === null || b[5][c + 1] === null) continue;
      put(a, c, 0); put(a, c + 1, 1); put(b, c, 2); put(b, c + 1, 3);
      const near = Number(a[6][c]), material = near === KERB || Number(a[6][c + 1]) !== KERB ? near : KERB;
      paint.copy(material === KERB && r % 2 ? WHITE : GROUND[material] ?? GROUND[0]);
      // Une bande un peu plus claire tous les dix mètres donne la sensation de vitesse.
      if (material !== KERB && r % STRIPE_ROWS === 0) paint.lerp(WHITE, 0.035);
      // Les couleurs écrites en octets sont déjà linéaires.
      for (let k = 0; k < 4; k++) colors.set([paint.r * 255, paint.g * 255, paint.b * 255], (quad * 4 + k) * 3);
      const p = quad * 4;
      index.set([p, p + 2, p + 1, p + 1, p + 2, p + 3], quad * 6);
      quad++;
    }
  }
  return mesh(positions, colors, index.subarray(0, quad * 6), { material: new THREE.MeshStandardMaterial({ vertexColors: true, flatShading: true, roughness: 1, side: THREE.DoubleSide, polygonOffset: true, polygonOffsetFactor: 2, polygonOffsetUnits: 2 }) });
}

/** Ruban sur la trajectoire du centre de gravité : vert aux gaz, rouge au frein. */
function buildTrace(clip) {
  const step = 5, count = Math.floor((clip.frames - 1) / step), positions = new Float32Array(count * 12), colors = new Uint8Array(count * 12), index = new Uint32Array(count * 6);
  const q = new THREE.Quaternion(), point = new THREE.Vector3(), paint = new THREE.Color();
  const put = (frame, side, vertex) => {
    q.set(clip.at('road', frame, 3), clip.at('road', frame, 4), clip.at('road', frame, 5), clip.at('road', frame, 6));
    point.set(0, side * 0.07, 0.03).applyQuaternion(q);
    positions.set([clip.at('road', frame, 0) + point.x, clip.at('road', frame, 1) + point.y, clip.at('road', frame, 2) + point.z], vertex * 3);
  };
  for (let i = 0; i < count; i++) {
    const p = i * 4;
    put(i * step, -1, p); put(i * step, 1, p + 1); put((i + 1) * step, -1, p + 2); put((i + 1) * step, 1, p + 3);
    paint.set(pedalAt(clip, i * step));
    for (let k = 0; k < 4; k++) colors.set([paint.r * 255, paint.g * 255, paint.b * 255], (p + k) * 3);
    index.set([p, p + 2, p + 1, p + 1, p + 2, p + 3], i * 6);
  }
  return mesh(positions, colors, index, { material: new THREE.MeshBasicMaterial({ vertexColors: true, side: THREE.DoubleSide }) });
}

export class Circuit {
  constructor(stage, clip) {
    this.clip = clip;
    this.root = new THREE.Group();
    this.root.matrixAutoUpdate = false;
    this.root.add(buildGround(stage), buildTrace(clip));
    this.origin = new THREE.Vector3();
    this.turn = new THREE.Quaternion();
    this.one = new THREE.Vector3(1, 1, 1);
  }

  /** La voiture reste en place : le circuit prend la pose inverse de la route sous elle. */
  update() {
    const { clip } = this;
    this.origin.set(clip.get('road', 0), clip.get('road', 1), clip.get('road', 2));
    this.turn.set(clip.get('road', 3), clip.get('road', 4), clip.get('road', 5), clip.get('road', 6)).normalize();
    this.root.matrix.compose(this.origin, this.turn, this.one).invert();
    this.root.matrixWorldNeedsUpdate = true;
  }

  dispose() {
    for (const item of this.root.children) { item.geometry.dispose(); item.material.dispose(); }
  }
}

/** Plan du circuit : trajectoire, numéros des virages, position de la voiture. Un clic amène la lecture au point le plus proche. */
export class TrackMap {
  constructor(host, onSeek) {
    this.host = host;
    host.addEventListener('pointerdown', (event) => {
      const svg = host.querySelector('svg'), at = new DOMPoint(event.clientX, event.clientY).matrixTransform(svg.getScreenCTM().inverse());
      let best = 0, least = Infinity;
      for (let frame = 0; frame < this.clip.frames; frame += 5) {
        const [x, y] = this.project(frame), distance = (x - at.x) ** 2 + (y - at.y) ** 2;
        if (distance < least) { least = distance; best = frame; }
      }
      onSeek(best / this.clip.hz);
    });
  }

  project(frame) { return [this.clip.at('road', frame, 0), -this.clip.at('road', frame, 1)]; }

  show(clip) {
    this.host.hidden = !clip.lap;
    this.clip = clip;
    if (!clip.lap) return;
    const points = [];
    for (let frame = 0; frame < clip.frames; frame += 10) points.push([frame, ...this.project(frame)]);
    const xs = points.map((p) => p[1]), ys = points.map((p) => p[2]), left = Math.min(...xs), top = Math.min(...ys), width = Math.max(...xs) - left, height = Math.max(...ys) - top;
    const unit = Math.max(width / 210, height / 150), pad = 14 * unit;
    // Un tracé par suite de points de même pédale.
    let paths = '', run = [], color = null;
    const flush = () => { if (run.length > 1) paths += `<path d="M${run.map((p) => `${p[1].toFixed(1)} ${p[2].toFixed(1)}`).join('L')}" stroke="${color}"/>`; };
    for (const point of points) {
      const next = pedalAt(clip, point[0]);
      run.push(point);
      if (next !== color) { flush(); run = [point]; color = next; }
    }
    flush();
    const marks = clip.steps.map((step, i) => [step, clip.steps[i + 1]?.t ?? clip.duration]).filter(([step]) => step.mark).map(([step, end]) => {
      const frame = Math.round(((step.t + end) / 2) * clip.hz), [x, y] = this.project(frame), cx = left + width / 2, cy = top + height / 2, far = Math.hypot(x - cx, y - cy) || 1;
      return `<text x="${(x + ((x - cx) / far) * 9 * unit).toFixed(1)}" y="${(y + ((y - cy) / far) * 9 * unit + 3.5 * unit).toFixed(1)}">${step.mark}</text>`;
    });
    this.host.innerHTML = `<svg viewBox="${left - pad} ${top - pad} ${width + 2 * pad} ${height + 2 * pad}" style="--u:${unit}"><g class="line">${paths}</g><g class="marks">${marks.join('')}</g><circle r="${5 * unit}"/></svg>`;
    this.dot = this.host.querySelector('circle');
  }

  update() {
    if (!this.clip?.lap) return;
    this.dot.setAttribute('cx', this.clip.get('road', 0));
    this.dot.setAttribute('cy', -this.clip.get('road', 1));
  }
}
