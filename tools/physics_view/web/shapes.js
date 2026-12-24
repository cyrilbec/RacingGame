// Formes simples réutilisées par la voiture : barres, ressorts, flèches, pneus. Repère : X avant, Y gauche, Z haut (m).
import * as THREE from 'three';
import { COLOR } from './colors.js';

const UP = new THREE.Vector3(0, 1, 0), Z = new THREE.Vector3(0, 0, 1);
const a = new THREE.Vector3(), b = new THREE.Vector3(), c = new THREE.Vector3();

export function material(color, options = {}) {
  return new THREE.MeshStandardMaterial({ color, roughness: 0.55, metalness: 0.15, ...options });
}

/** Barre entre deux points ; `stripes` rend sa rotation visible. */
export class Rod extends THREE.Mesh {
  constructor(radius, color, stripes = false) {
    super(new THREE.CylinderGeometry(radius, radius, 1, 12), material(color));
    if (stripes) {
      // Quatre bandes claires et sombres le long de la barre, une couleur par triangle.
      this.geometry = this.geometry.toNonIndexed();
      const position = this.geometry.attributes.position, colors = new Float32Array(position.count * 3);
      for (let i = 0; i < position.count; i += 3) {
        const x = position.getX(i) + position.getX(i + 1) + position.getX(i + 2), z = position.getZ(i) + position.getZ(i + 1) + position.getZ(i + 2);
        colors.fill(x * z > 0 ? 1 : 0.4, i * 3, i * 3 + 9);
      }
      this.geometry.setAttribute('color', new THREE.BufferAttribute(colors, 3));
      this.material.vertexColors = true;
    }
    this.spin = 0;
  }

  between(from, to) {
    a.subVectors(to, from);
    const length = a.length();
    this.position.addVectors(from, to).multiplyScalar(0.5);
    this.quaternion.setFromUnitVectors(UP, a.divideScalar(length || 1));
    if (this.spin) this.rotateY(this.spin);
    this.scale.set(1, Math.max(length, 1e-4), 1);
  }
}

/** Ressort hélicoïdal entre deux points, avec son amortisseur au centre. */
export class CoilOver extends THREE.Group {
  constructor(radius = 0.042) {
    super();
    const turns = 7, points = [];
    for (let i = 0; i <= turns * 18; i++) {
      const angle = (i / 18) * 2 * Math.PI;
      points.push(new THREE.Vector3(Math.cos(angle) * radius, i / (turns * 18), Math.sin(angle) * radius));
    }
    this.coil = new THREE.Mesh(new THREE.TubeGeometry(new THREE.CatmullRomCurve3(points), turns * 18, 0.0075, 6), material(COLOR.load));
    this.body = new Rod(0.02, COLOR.dark);
    this.rod = new Rod(0.009, '#d7dbe2');
    this.add(this.coil, this.body, this.rod);
  }

  between(inner, outer) {
    a.subVectors(outer, inner);
    const length = a.length();
    this.coil.position.copy(inner);
    this.coil.quaternion.setFromUnitVectors(UP, b.copy(a).divideScalar(length));
    this.coil.scale.set(1, length, 1);
    c.copy(inner).addScaledVector(b, Math.min(0.2, length * 0.55));
    this.body.between(inner, c);
    this.rod.between(c, outer);
  }
}

/** Flèche d'effort : part de `origin`, longueur proportionnelle à l'effort. */
export class Arrow extends THREE.Group {
  constructor(color, thickness = 0.018) {
    super();
    const paint = new THREE.MeshStandardMaterial({ color, emissive: color, emissiveIntensity: 0.45, roughness: 0.6 });
    this.shaft = new THREE.Mesh(new THREE.CylinderGeometry(thickness, thickness, 1, 12).translate(0, 0.5, 0), paint);
    this.head = new THREE.Mesh(new THREE.ConeGeometry(thickness * 2.6, thickness * 6, 16).translate(0, -thickness * 3, 0), paint);
    this.headLength = thickness * 6;
    this.tip = new THREE.Vector3();
    this.add(this.shaft, this.head);
  }

  /** `vector` en mètres dessinés ; masquée sous 3 cm. `pointTo` : la pointe touche l'origine (effort qui appuie). */
  set(origin, vector, pointTo = false) {
    const length = vector.length();
    this.visible = length > 0.03;
    if (!this.visible) return false;
    this.quaternion.setFromUnitVectors(UP, a.copy(vector).divideScalar(length));
    this.position.copy(origin);
    if (pointTo) this.position.sub(vector);
    const shaft = Math.max(length - this.headLength, 0.004);
    this.shaft.scale.set(1, shaft, 1);
    this.head.position.set(0, length, 0);
    this.head.scale.setScalar(Math.min(1, length / this.headLength));
    this.tip.copy(this.position).addScaledVector(vector, pointTo ? 0 : 1);
    return true;
  }
}

/** Pneu dont la gomme s'écrase et se décale au sol. Axe de la roue : Y local ; les sommets sont recalculés à chaque image. */
export class Tire extends THREE.Mesh {
  constructor(radius, width) {
    const sectors = 56, half = width / 2, side = radius * 0.2;
    // Profil de l'intérieur vers l'extérieur : flanc, épaule, bande de roulement (trois bandes), épaule, flanc.
    const profile = [[-half * 0.86, radius - side], [-half, radius - side * 0.55], [-half * 0.97, radius - 0.012], [-half * 0.84, radius],
      [-half * 0.3, radius], [-half * 0.28, radius], [half * 0.28, radius], [half * 0.3, radius], [half * 0.84, radius], [half * 0.97, radius - 0.012], [half, radius - side * 0.55], [half * 0.86, radius - side]];
    const bands = [0, 0, 0, 0, 0, 1, 1, 2, 2, 2, 2, 2];
    const rows = profile.length, positions = new Float32Array((sectors + 1) * rows * 3), index = [];
    for (let s = 0; s < sectors; s++)
      for (let r = 0; r < rows - 1; r++) {
        const p = s * rows + r, q = p + rows;
        index.push(p, q, p + 1, q, q + 1, p + 1);
      }
    const geometry = new THREE.BufferGeometry();
    geometry.setAttribute('position', new THREE.BufferAttribute(positions, 3).setUsage(THREE.DynamicDrawUsage));
    geometry.setAttribute('color', new THREE.BufferAttribute(new Float32Array(positions.length), 3).setUsage(THREE.DynamicDrawUsage));
    geometry.setIndex(index);
    super(geometry, material('#ffffff', { vertexColors: true, transparent: true, opacity: 0.62, side: THREE.DoubleSide, roughness: 0.9 }));
    Object.assign(this, { radius, width, sectors, profile, bands, paint: [new THREE.Color(), new THREE.Color(), new THREE.Color()], patch: new THREE.Color() });
    this.deform(0, 0, 0);
    geometry.computeBoundingSphere();
  }

  /** Écrasement vertical et décalages latéral et longitudinal (m) ; `bandColors` de la gauche à la droite de la voiture. */
  deform(squash, lateral, longitudinal, bandColors, patchColor) {
    const position = this.geometry.attributes.position, color = this.geometry.attributes.color, floor = -(this.radius - squash);
    if (bandColors) bandColors.forEach((value, k) => this.paint[k].set(value));
    if (patchColor) this.patch.set(patchColor);
    let i = 0;
    for (let s = 0; s <= this.sectors; s++) {
      const angle = (s / this.sectors) * 2 * Math.PI, sin = Math.sin(angle), cos = Math.cos(angle);
      const low = Math.max(0, -cos) ** 6;
      for (let r = 0; r < this.profile.length; r++, i++) {
        const [y, radial] = this.profile[r], share = (radial - this.radius * 0.8) / (this.radius * 0.2);
        const z = radial * cos, touching = z < floor;
        // Le flanc gonfle à l'endroit de l'écrasement ; la bande suit le sol.
        const bulge = 1 + low * squash * 2.2 * (1 - share * 0.5) / this.width;
        position.setXYZ(i, radial * sin + longitudinal * low * share, y * bulge + lateral * low * share, touching ? floor : z);
        const paint = touching && r > 2 && r < 9 ? this.patch : this.paint[2 - this.bands[r]];
        color.setXYZ(i, paint.r, paint.g, paint.b);
      }
    }
    position.needsUpdate = color.needsUpdate = true;
    this.geometry.computeVertexNormals();
  }
}

/** Jante à cinq branches, disque de frein et étrier. L'ensemble tournant est `spinner`. */
export function wheelCore(radius, width, left) {
  const hub = new THREE.Group(), spinner = new THREE.Group(), rim = material('#c3c8d0', { metalness: 0.5, roughness: 0.35 });
  const ring = new THREE.Mesh(new THREE.TorusGeometry(radius * 0.79, 0.011, 8, 48).rotateX(Math.PI / 2), rim), side = left ? 1 : -1;
  ring.position.y = side * width * 0.36;
  const back = ring.clone();
  back.position.y = -side * width * 0.36;
  spinner.add(ring, back);
  for (let i = 0; i < 5; i++) {
    const spoke = new THREE.Mesh(new THREE.BoxGeometry(0.034, 0.012, radius * 0.74).translate(0, 0, radius * 0.4), i ? rim : material('#ffffff', { emissive: '#ffffff', emissiveIntensity: 0.35 }));
    spoke.rotation.y = (i / 5) * 2 * Math.PI;
    spoke.position.y = side * width * 0.36;
    spinner.add(spoke);
  }
  const disc = new THREE.Mesh(new THREE.CylinderGeometry(radius * 0.54, radius * 0.54, 0.03, 40), material('#7b828e', { metalness: 0.4 }));
  disc.position.y = -side * width * 0.1;
  const caliper = new THREE.Mesh(new THREE.TorusGeometry(radius * 0.5, 0.034, 8, 14, 0.95).rotateX(Math.PI / 2), material('#3b414b'));
  caliper.position.y = -side * width * 0.1;
  caliper.rotation.y = -0.5;
  spinner.add(disc);
  hub.add(spinner, caliper);
  return { hub, spinner, disc, caliper };
}

export { UP, Z };
