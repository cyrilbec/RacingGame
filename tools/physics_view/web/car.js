// La voiture dessinée : chaque organe suit l'enregistrement. Aucun calcul de physique ici, seulement de la mise en place.
import * as THREE from 'three';
import { GLTFLoader } from 'three/addons/loaders/GLTFLoader.js';
import { POINT, WHEELS } from './data.js';
import { COLOR, discColor, gripColor, mix, tireHeatColor } from './colors.js';
import { Arrow, CoilOver, Rod, Tire, material, wheelCore } from './shapes.js';

// Une seule échelle pour les efforts des pneus, des suspensions et de l'air ; le poids total et l'élan ont la leur (dit dans leur fiche).
const NEWTONS_PER_METER = 7500, WEIGHT_NEWTONS_PER_METER = 26000, METERS_PER_G = 0.75;
// Le modèle est en Y haut, avant vers -Z ; la scène suit la physique : X avant, Y gauche, Z haut.
const FROM_GLTF = new THREE.Matrix4().makeBasis(new THREE.Vector3(0, -1, 0), new THREE.Vector3(0, 0, 1), new THREE.Vector3(-1, 0, 0));
const Z = new THREE.Vector3(0, 0, 1), Y = new THREE.Vector3(0, 1, 0);
const v = Array.from({ length: 12 }, () => new THREE.Vector3());
const q = new THREE.Quaternion(), basis = new THREE.Matrix4();

function yawOf(orientation) {
  const { x, y, z, w } = orientation;
  return Math.atan2(2 * (w * z + x * y), 1 - 2 * (y * y + z * z));
}

/** Pose de caisse d'un instant : hauteur, inclinaison sans le cap, et cap. */
function readPose(clip) {
  const orientation = new THREE.Quaternion(clip.get('orientation', 0), clip.get('orientation', 1), clip.get('orientation', 2), clip.get('orientation', 3)).normalize();
  const yaw = yawOf(orientation);
  return { height: clip.get('position', 2), tilt: new THREE.Quaternion().setFromAxisAngle(Z, -yaw).multiply(orientation), yaw };
}

function amplifyTilt(tilt, rest, factor) {
  const delta = rest.clone().invert().multiply(tilt);
  if (delta.w < 0) delta.set(-delta.x, -delta.y, -delta.z, -delta.w);
  const angle = 2 * Math.acos(Math.min(1, delta.w)), sine = Math.sqrt(Math.max(1 - delta.w * delta.w, 0));
  if (sine < 1e-7) return rest.clone();
  return rest.clone().multiply(new THREE.Quaternion().setFromAxisAngle(new THREE.Vector3(delta.x, delta.y, delta.z).divideScalar(sine), angle * factor));
}

export class Car {
  constructor(sheet, entry) {
    this.sheet = sheet;
    this.root = new THREE.Group();
    this.chassis = new THREE.Group();
    this.parts = new Map();
    this.anchors = new Map();
    this.labels = [];
    this.spin = [0, 0, 0, 0];
    this.crank = 0;
    this.half = sheet.wheelbase / 2;
    this.root.add(this.chassis);
    this.layout = { ...entry.layout };
    for (const name of ['engine', 'gearbox', 'fuel']) {
      const mass = sheet.masses.find((item) => item.name === name);
      if (mass) this.layout[name] = mass.position;
    }
    this.buildWheels();
    this.buildPowertrain();
    this.buildSteering(entry.model.steeringWheel);
    this.buildArrows();
  }

  /** Rattache des objets à un organe cliquable et à ses rubriques. */
  part(id, objects, parent = this.root) {
    for (const object of objects) {
      object.traverse((node) => { node.userData.part = id; });
      parent.add(object);
    }
    this.parts.set(id, [...(this.parts.get(id) ?? []), ...objects]);
  }

  buildWheels() {
    this.wheels = WHEELS.map((_, wheel) => {
      const left = wheel % 2 === 0, radius = this.sheet.wheelRadius[wheel < 2 ? 0 : 1], frame = new THREE.Group();
      const core = wheelCore(radius, this.sheet.tireWidth, left), tire = new Tire(radius, this.sheet.tireWidth), coil = new CoilOver();
      const arms = Array.from({ length: 5 }, () => new Rod(0.013, COLOR.steel)), tie = new Rod(0.011, '#b9c0cb'), shaft = wheel > 1 ? new Rod(0.02, COLOR.torque, true) : null;
      tire.renderOrder = 2;
      frame.add(core.hub, tire);
      this.root.add(frame);
      tire.userData.part = `tire${wheel}`;
      core.spinner.traverse((node) => { node.userData.part = `tire${wheel}`; });
      this.parts.set(`tire${wheel}`, [tire]);
      for (const mesh of [core.disc, core.caliper]) mesh.userData.part = `brake${wheel}`;
      this.parts.set(`brake${wheel}`, [core.disc, core.caliper]);
      this.part(`spring${wheel}`, [coil]);
      this.part(`arm${wheel}`, arms);
      this.part(wheel < 2 ? 'steering' : `arm${wheel}`, [tie]);
      if (shaft) this.part('shafts', [shaft]);
      return { left, radius, frame, core, tire, coil, arms, tie, shaft, center: new THREE.Vector3() };
    });
    this.bars = [0, 1].map((axle) => {
      const rods = [new Rod(0.012, COLOR.bar), new Rod(0.012, COLOR.bar), new Rod(0.012, COLOR.bar), new Rod(0.007, COLOR.bar), new Rod(0.007, COLOR.bar)];
      if (this.sheet.hasAntiRollBar[axle]) this.part(`bar${axle}`, rods);
      return rods;
    });
  }

  buildPowertrain() {
    const block = new THREE.Group(), body = new THREE.Mesh(new THREE.BoxGeometry(0.5, 0.42, 0.26), material('#59616f'));
    block.add(body);
    for (const side of [-1, 1]) for (let i = 0; i < 3; i++) {
      const cylinder = new THREE.Mesh(new THREE.CylinderGeometry(0.052, 0.052, 0.16, 18), material('#7a8393'));
      cylinder.position.set(-0.16 + i * 0.16, side * 0.24, 0.07);
      cylinder.rotation.x = side * 0.9;
      block.add(cylinder);
    }
    this.pulley = new THREE.Group();
    const wheel = new THREE.Mesh(new THREE.CylinderGeometry(0.085, 0.085, 0.03, 28).rotateZ(Math.PI / 2), material('#c3c8d0')), mark = new THREE.Mesh(new THREE.BoxGeometry(0.034, 0.022, 0.085).translate(0, 0, 0.042), material(COLOR.torque));
    this.pulley.add(wheel, mark);
    this.engineBody = body;
    this.engine = block;
    this.gearbox = new THREE.Mesh(new THREE.CylinderGeometry(0.105, 0.15, 0.42, 20).rotateZ(Math.PI / 2), material('#59616f'));
    this.clutch = new THREE.Mesh(new THREE.CylinderGeometry(0.14, 0.14, 0.045, 28).rotateZ(Math.PI / 2), material(COLOR.torque));
    this.differential = new THREE.Mesh(new THREE.SphereGeometry(0.115, 24, 16), material('#7a8393'));
    this.driveshaft = new Rod(0.024, COLOR.torque, true);
    this.part('engine', [block, this.pulley], this.chassis);
    this.part('clutch', [this.clutch], this.chassis);
    this.part('gearbox', [this.gearbox, this.driveshaft], this.chassis);
    this.part('differential', [this.differential], this.chassis);
    if (this.layout.fuel && this.sheet.fuelCapacityKg > 0) {
      this.tank = new THREE.Group();
      const size = [0.42, 0.6, 0.26], shell = new THREE.Mesh(new THREE.BoxGeometry(...size), material('#9aa3b2', { transparent: true, opacity: 0.22, depthWrite: false }));
      this.fuel = new THREE.Mesh(new THREE.BoxGeometry(size[0] * 0.95, size[1] * 0.95, 1).translate(0, 0, 0.5), material('#c98a2b', { transparent: true, opacity: 0.7 }));
      this.fuel.position.z = -size[2] / 2;
      this.tank.add(shell, this.fuel);
      this.part('fuel', [this.tank], this.chassis);
    }
  }

  buildSteering(transform) {
    this.rack = new Rod(0.017, '#b9c0cb');
    this.column = new Rod(0.012, COLOR.steel);
    this.handwheel = new THREE.Group();
    const paint = material('#d7dbe2'), ring = new THREE.Mesh(new THREE.TorusGeometry(0.15, 0.014, 10, 40), paint), spoke = new THREE.Mesh(new THREE.BoxGeometry(0.28, 0.028, 0.012), paint);
    const mark = new THREE.Mesh(new THREE.BoxGeometry(0.03, 0.036, 0.036).translate(0, 0.15, 0), material(COLOR.torque, { emissive: COLOR.torque, emissiveIntensity: 0.5 }));
    this.handwheel.add(ring, spoke, mark);
    this.handwheelPose = transform;
    this.part('steering', [this.rack, this.column, this.handwheel], this.chassis);
  }

  buildArrows() {
    const make = (id, color, thickness) => {
      const arrow = new Arrow(color, thickness);
      this.part(id, [arrow]);
      return arrow;
    };
    this.arrows = {
      load: WHEELS.map((_, wheel) => make(`tire${wheel}`, COLOR.load, 0.02)), long: WHEELS.map((_, wheel) => make(`tire${wheel}`, COLOR.long)), lat: WHEELS.map((_, wheel) => make(`tire${wheel}`, COLOR.lat)),
      spring: WHEELS.map((_, wheel) => make(`spring${wheel}`, COLOR.load, 0.016)), damper: WHEELS.map((_, wheel) => make(`spring${wheel}`, COLOR.lat, 0.013)),
      airFront: make('air', COLOR.air, 0.03), airRear: make('air', COLOR.air, 0.03), drag: make('air', COLOR.long, 0.026), weight: make('mass', COLOR.mass, 0.024), inertia: make('mass', COLOR.warning, 0.024),
    };
    this.massBall = new THREE.Mesh(new THREE.SphereGeometry(0.055, 24, 16), material(COLOR.mass, { emissive: '#ffffff', emissiveIntensity: 0.25 }));
    this.part('mass', [this.massBall]);
  }

  /** Pose de référence (voiture à l'arrêt) : les mouvements de caisse s'amplifient autour d'elle. */
  setRest(clip) {
    clip.seek(1);
    this.rest = readPose(clip);
    this.restCenters = WHEELS.map((_, wheel) => clip.point(wheel, POINT.center, new THREE.Vector3()));
    this.placeOrgans();
  }

  /** Place les organes fixes dans la caisse : les cotes du manifeste partent du milieu des essieux et du sol, et l'origine de la caisse est le centre de gravité nominal. */
  placeOrgans() {
    const middle = (this.restCenters[0].x + this.restCenters[2].x) / 2, toChassis = (position) => new THREE.Vector3(position[0] + middle, position[1], position[2] - this.sheet.centerOfMassHeight);
    this.toChassis = toChassis;
    const engine = toChassis(this.layout.engine), gearbox = toChassis(this.layout.gearbox), rear = this.restCenters[2], differential = new THREE.Vector3(rear.x, 0, rear.z);
    // Boîte collée au moteur ou près des roues arrière (arbre long) : l'arbre relie les deux.
    const toward = Math.sign(gearbox.x - engine.x) || -1;
    this.engine.position.copy(engine);
    this.pulley.position.set(engine.x - toward * 0.28, engine.y, engine.z);
    this.gearbox.position.copy(gearbox);
    this.gearbox.rotation.z = toward > 0 ? Math.PI : 0;
    this.clutch.position.set(engine.x + toward * 0.29, engine.y, engine.z);
    this.shaftEnds = [new THREE.Vector3(engine.x + toward * 0.31, 0, engine.z), gearbox.clone(), differential];
    this.differential.position.copy(differential);
    this.tank?.position.copy(toChassis(this.layout.fuel));
  }

  /** Charge la carrosserie du jeu et la cale sur les roues de la physique. */
  async loadBody(url, length) {
    // La carrosserie est repeinte en transparence : ses textures, l'essentiel du temps de chargement, ne servent pas.
    const plain = new THREE.MeshBasicMaterial();
    const { scene } = await new GLTFLoader().register(() => ({ name: 'sans-textures', loadMaterial: () => Promise.resolve(plain) })).loadAsync(url);
    scene.updateMatrixWorld(true);
    const bounds = new THREE.Box3().setFromObject(scene), scale = length / (bounds.max.z - bounds.min.z), names = ['WheelFrontLeft', 'WheelFrontRight', 'WheelRearLeft', 'WheelRearRight'];
    const wheels = names.map((name) => scene.getObjectByName(name)), centers = wheels.map((wheel) => (wheel ? new THREE.Box3().setFromObject(wheel).getCenter(new THREE.Vector3()) : null));
    const ghost = new THREE.ShaderMaterial({
      uniforms: { opacity: { value: 0.35 }, tint: { value: new THREE.Color('#a9c4e6') } }, transparent: true, depthWrite: false, depthFunc: THREE.EqualDepth, side: THREE.DoubleSide,
      vertexShader: 'varying vec3 n; varying vec3 e; void main(){ vec4 p = modelViewMatrix * vec4(position,1.); n = normalMatrix * normal; e = -p.xyz; gl_Position = projectionMatrix * p; }',
      fragmentShader: 'uniform float opacity; uniform vec3 tint; varying vec3 n; varying vec3 e; void main(){ float rim = 1. - abs(dot(normalize(n), normalize(e))); gl_FragColor = vec4(mix(tint * .55, vec3(1.), rim * rim * .7), opacity * (.28 + .9 * pow(rim, 1.6))); }',
    });
    const shell = new THREE.ShaderMaterial({ colorWrite: false, transparent: true, side: THREE.DoubleSide, vertexShader: 'void main(){ vec4 p = modelViewMatrix * vec4(position,1.); gl_Position = projectionMatrix * p; }', fragmentShader: 'void main(){ gl_FragColor = vec4(0.); }' });
    const body = new THREE.Group();
    body.matrixAutoUpdate = false;
    scene.traverse((node) => {
      if (!node.isMesh || wheels.some((wheel) => wheel && isInside(node, wheel))) return;
      // Deux passes : la profondeur seule, puis la teinte de la première surface visible. L'intérieur ne brouille pas les organes.
      for (const [paint, order] of [[shell, 11], [ghost, 12]]) {
        const mesh = new THREE.Mesh(node.geometry, paint);
        mesh.matrixAutoUpdate = false;
        mesh.matrix.copy(node.matrixWorld);
        mesh.renderOrder = order;
        mesh.raycast = () => {};
        body.add(mesh);
      }
    });
    const toPhysics = new THREE.Matrix4().makeScale(scale, scale, scale).premultiply(FROM_GLTF), offset = new THREE.Vector3(bounds.getCenter(v[0]).z * scale, 0, -bounds.min.y * scale - this.rest.height);
    if (centers.every(Boolean)) {
      const model = centers.reduce((sum, center) => sum.add(center.applyMatrix4(toPhysics)), new THREE.Vector3()).divideScalar(4);
      const physics = this.restCenters.reduce((sum, center) => sum.add(center), new THREE.Vector3()).divideScalar(4);
      offset.subVectors(physics, model);
    }
    body.matrix.copy(toPhysics).premultiply(new THREE.Matrix4().makeTranslation(offset));
    // Efface la profondeur des organes juste avant la carrosserie : elle se superpose sans les cacher.
    const clear = new THREE.Mesh(new THREE.PlaneGeometry(0.001, 0.001), new THREE.MeshBasicMaterial({ transparent: true, opacity: 0, depthWrite: false }));
    clear.renderOrder = 10;
    clear.frustumCulled = false;
    clear.onAfterRender = (renderer) => renderer.clearDepth();
    clear.raycast = () => {};
    this.body = new THREE.Group();
    this.body.add(body, clear);
    this.ghost = ghost;
    this.chassis.add(this.body);
    if (this.handwheelPose) {
      // Repère de la scène du jeu : boîte centrée, sol à zéro.
      const m = this.handwheelPose, origin = bounds.getCenter(new THREE.Vector3()).multiplyScalar(scale).setY(bounds.min.y * scale);
      const pose = new THREE.Matrix4().set(m[0], m[1], m[2], m[9] + origin.x, m[3], m[4], m[5], m[10] + origin.y, m[6], m[7], m[8], m[11] + origin.z, 0, 0, 0, 1);
      pose.premultiply(FROM_GLTF).premultiply(new THREE.Matrix4().makeTranslation(offset));
      this.handwheelMatrix = pose;
    }
  }

  setBodyOpacity(value) {
    if (!this.body) return;
    this.body.visible = value > 0.01;
    this.ghost.uniforms.opacity.value = value;
  }

  /** Met chaque organe à la pose de l'instant courant du clip. */
  update(clip, view, elapsed) {
    const pose = readPose(clip), k = view.amplify;
    this.pose = pose;
    const height = this.rest.height + (pose.height - this.rest.height) * k, tilt = amplifyTilt(pose.tilt, this.rest.tilt, k);
    this.chassis.position.set(0, 0, height);
    this.chassis.quaternion.copy(tilt);
    const onBody = (out) => out.applyQuaternion(tilt).setZ(out.z + height), onRoad = (out) => out.applyQuaternion(pose.tilt).setZ(out.z + pose.height);
    this.labels.length = 0;
    this.wheels.forEach((parts, wheel) => this.updateWheel(clip, view, elapsed, parts, wheel, onBody, onRoad));
    this.updateBars(clip, onBody, onRoad);
    this.updatePowertrain(clip, view, elapsed);
    this.updateSteering(clip);
    this.updateBodyArrows(clip, view, onBody);
    this.emphasize(view);
  }

  updateWheel(clip, view, elapsed, parts, wheel, onBody, onRoad) {
    const P = POINT, get = (point, out) => clip.point(wheel, point, out), side = parts.left ? 1 : -1;
    onRoad(get(P.center, parts.center));
    // Axe Y local vers la gauche pour les quatre roues : rotations et déformations ont le même sens partout.
    const axis = get(P.axis, v[0]).applyQuaternion(this.pose.tilt).multiplyScalar(side).normalize(), forward = v[1].crossVectors(axis, Z).normalize(), up = v[2].crossVectors(forward, axis);
    parts.frame.position.copy(parts.center);
    parts.frame.quaternion.setFromRotationMatrix(basis.makeBasis(forward, axis, up));
    this.spin[wheel] = (this.spin[wheel] + clip.get('wheelSpeed', wheel) * elapsed) % (2 * Math.PI);
    parts.core.spinner.rotation.y = this.spin[wheel];
    parts.core.disc.material.color.set(discColor(clip.get('discTemperature', wheel)));
    const brake = clip.get('brakeTorque', wheel);
    parts.core.caliper.material.color.set(mix('#3b414b', COLOR.critical, brake / 2500));
    this.paintTire(clip, view, parts, wheel);

    const upper = onRoad(get(P.upperOuter, v[3])), lower = onRoad(get(P.lowerOuter, v[4]));
    const guided = clip.get('linkage', (wheel * P.count + P.lowerInner0) * 3) !== 0;
    parts.arms.forEach((arm) => { arm.visible = guided; });
    if (guided) {
      parts.arms[0].between(onBody(get(P.upperInner0, v[5])), upper);
      parts.arms[1].between(onBody(get(P.upperInner1, v[5])), upper);
      parts.arms[2].between(onBody(get(P.lowerInner0, v[5])), lower);
      parts.arms[3].between(onBody(get(P.lowerInner1, v[5])), lower);
      parts.arms[4].between(upper, lower);
      parts.tie.between(onBody(get(P.tieInner, v[5])), onRoad(get(P.tieOuter, v[6])));
    }
    parts.tie.visible = guided;
    const inner = onBody(get(P.springInner, v[5])), outer = onRoad(get(P.springOuter, v[6]));
    parts.coil.between(inner, outer);
    parts.coil.coil.material.color.set(mix('#9dc8f7', '#1757ac', clip.get('travel01', wheel)));
    if (parts.shaft) {
      parts.shaft.spin = this.spin[wheel] * side;
      parts.shaft.between(this.differential.getWorldPosition(v[7]), parts.center);
      parts.shaft.material.color.set(mix('#8b93a1', COLOR.torque, Math.abs(clip.get('driveTorque', wheel)) / 1500));
    }
    this.updateWheelArrows(clip, view, parts, wheel, inner, forward);
  }

  paintTire(clip, view, parts, wheel) {
    const share = clip.get('grip', wheel), window = this.sheet.tireWindow, k = wheel < 2 ? 0 : 2;
    const heat = [0, 1, 2].map((band) => tireHeatColor(clip.get('bandTemperature', wheel * 3 + band), window[k], window[k + 1]));
    const rubber = view.tirePaint === 'heat' ? heat : Array(3).fill(gripColor(share));
    // La gomme écrasée se voit à peine à l'échelle 1 : même facteur que la caisse.
    parts.tire.deform(clip.get('deflection', wheel) * view.amplify, clip.get('deflectionLat', wheel) * view.amplify, clip.get('deflectionLong', wheel) * view.amplify, rubber, gripColor(share));
  }

  updateWheelArrows(clip, view, parts, wheel, springTop, forward) {
    const { arrows } = this, load = clip.smooth('load', wheel, 0.05), ground = v[8].copy(parts.center).setZ(parts.center.z - parts.radius + clip.get('deflection', wheel) + 0.01), side = parts.left ? 1 : -1;
    const outside = v[9].copy(ground);
    outside.y += side * (this.sheet.tireWidth / 2 + 0.09);
    const flat = v[10].copy(forward).setZ(0).normalize(), left = v[11].set(-flat.y, flat.x, 0);
    // Les flèches suivent les vibrations ; leurs étiquettes affichent la même moyenne que le panneau.
    const show = view.arrows;
    if (show.has('load') && arrows.load[wheel].set(outside, v[0].set(0, 0, load / NEWTONS_PER_METER))) this.label(arrows.load[wheel].tip, 'load', clip.smooth('load', wheel), `tire${wheel}`);
    else arrows.load[wheel].visible = false;
    const long = clip.smooth('forceLong', wheel, 0.05), lat = clip.smooth('forceLat', wheel, 0.05);
    if (show.has('long') && arrows.long[wheel].set(ground, v[0].copy(flat).multiplyScalar(long / NEWTONS_PER_METER))) this.label(arrows.long[wheel].tip, 'long', Math.abs(clip.smooth('forceLong', wheel)), `tire${wheel}`, 400);
    else arrows.long[wheel].visible = false;
    if (show.has('lat') && arrows.lat[wheel].set(ground, v[0].copy(left).multiplyScalar(lat / NEWTONS_PER_METER))) this.label(arrows.lat[wheel].tip, 'lat', Math.abs(clip.smooth('forceLat', wheel)), `tire${wheel}`, 400);
    else arrows.lat[wheel].visible = false;
    const spring = clip.get('springForce', wheel) + clip.get('heaveForce', wheel), damper = clip.get('damperForce', wheel), base = v[9].copy(springTop).setZ(springTop.z + 0.04);
    if (show.has('spring') && arrows.spring[wheel].set(base, v[0].set(0, 0, spring / NEWTONS_PER_METER))) this.label(arrows.spring[wheel].tip, 'load', clip.smooth('springForce', wheel) + clip.smooth('heaveForce', wheel), `spring${wheel}`);
    else arrows.spring[wheel].visible = false;
    base.y += side * 0.09;
    if (show.has('spring') && arrows.damper[wheel].set(base, v[0].set(0, 0, damper / NEWTONS_PER_METER))) this.label(arrows.damper[wheel].tip, 'lat', Math.abs(clip.smooth('damperForce', wheel)), `spring${wheel}`, 250);
    else arrows.damper[wheel].visible = false;
  }

  label(position, kind, newtons, part, minimum = 150) {
    if (newtons >= minimum) this.labels.push({ position: position.clone(), kind, newtons, part });
  }

  updateBars(clip, onBody, onRoad) {
    this.bars.forEach((rods, axle) => {
      if (!this.sheet.hasAntiRollBar[axle]) return;
      const force = Math.abs(clip.get('antiRollForce', axle * 2)), color = mix('#8a6377', COLOR.bar, force / 400), back = axle ? 0.22 : -0.22;
      const ends = [0, 1].map((side) => {
        const wheel = axle * 2 + side, rest = this.restCenters[wheel], sign = side ? -1 : 1;
        const pivot = onBody(new THREE.Vector3(rest.x + back, sign * 0.36, rest.z - 0.02)), low = onRoad(clip.point(wheel, POINT.lowerOuter, new THREE.Vector3()));
        const link = pivot.clone().lerp(low, 0.55).setX(low.x + back * 0.25);
        return { pivot, tip: link.clone().setZ(pivot.z + (link.z - pivot.z) * 0.5), link };
      });
      rods[0].between(ends[0].pivot, ends[1].pivot);
      rods[1].between(ends[0].pivot, ends[0].tip);
      rods[2].between(ends[1].pivot, ends[1].tip);
      rods[3].between(ends[0].tip, ends[0].link);
      rods[4].between(ends[1].tip, ends[1].link);
      rods.forEach((rod) => rod.material.color.set(color));
    });
  }

  updatePowertrain(clip, view, elapsed) {
    const rpm = clip.get('rpm'), torque = clip.get('engineTorque', 0), peak = Math.max(...this.sheet.torqueCurve.map((point) => point[1]), 1);
    this.crank = (this.crank + (rpm / 60) * 2 * Math.PI * elapsed) % (2 * Math.PI);
    this.pulley.rotation.x = this.crank;
    this.engineBody.material.color.set(mix('#59616f', COLOR.torque, torque / peak));
    const state = clip.near('clutch', 0);
    this.clutch.material.color.set(state === 2 ? COLOR.good : state === 1 ? COLOR.warning : COLOR.idle);
    const input = clip.get('clutch', 3);
    this.driveshaft.spin = (this.driveshaft.spin + (input / 60) * 2 * Math.PI * elapsed) % (2 * Math.PI);
    this.driveshaft.between(this.shaftEnds[0], this.shaftEnds[1].distanceTo(this.shaftEnds[0]) > 0.9 ? this.shaftEnds[1] : this.shaftEnds[2]);
    this.driveshaft.material.color.set(mix('#8b93a1', COLOR.torque, Math.abs(clip.get('clutch', 1)) / peak));
    if (this.fuel) this.fuel.scale.z = Math.max(0.01, 0.25 * Math.min(1, clip.get('fuel') / this.sheet.fuelCapacityKg));
  }

  updateSteering(clip) {
    const left = clip.point(0, POINT.tieInner, v[0]), right = clip.point(1, POINT.tieInner, v[1]);
    this.rack.between(left, right);
    if (this.handwheelMatrix) this.handwheelMatrix.decompose(this.handwheel.position, this.handwheel.quaternion, v[2]);
    else this.handwheel.position.set(this.restCenters[0].x - 1.3, 0, 0.2);
    // Le volant se voit du siège : un angle positif tourne à gauche.
    this.column.between(v[3].addVectors(left, right).multiplyScalar(0.5), this.handwheel.position);
    this.handwheel.quaternion.multiply(q.setFromAxisAngle(Z, clip.get('controls', 0)));
  }

  updateBodyArrows(clip, view, onBody) {
    const { arrows } = this, show = view.arrows, set = (arrow, enabled, origin, vector, kind, newtons, part, pointTo = false) => {
      if (enabled && arrow.set(origin, vector, pointTo)) this.label(pointTo ? arrow.position : arrow.tip, kind, Math.abs(newtons), part, 100);
      else arrow.visible = false;
    };
    const drag = clip.get('aero', 0), top = 0.62, front = onBody(v[0].set(this.restCenters[0].x, 0, top)), rear = onBody(v[1].set(this.restCenters[2].x, 0, top));
    if (drag !== null) {
      const down = [clip.get('aero', 1), clip.get('aero', 2)];
      set(arrows.airFront, show.has('air'), front, v[2].set(0, 0, -down[0] / NEWTONS_PER_METER), 'air', down[0], 'air', true);
      set(arrows.airRear, show.has('air'), rear, v[2].set(0, 0, -down[1] / NEWTONS_PER_METER), 'air', down[1], 'air', true);
      set(arrows.drag, show.has('air'), onBody(v[3].set(this.restCenters[2].x - 1, 0, 0.15)), v[2].set(-drag / NEWTONS_PER_METER, 0, 0), 'long', drag, 'air');
    } else arrows.airFront.visible = arrows.airRear.visible = arrows.drag.visible = false;
    const center = onBody(this.toChassis([clip.get('centerOfMass', 0), clip.get('centerOfMass', 1), clip.get('centerOfMass', 2)])), weight = clip.get('mass') * 9.80665;
    this.massBall.position.copy(center);
    this.massBall.visible = show.has('mass');
    const down = v[2].set(0, 0, -weight / WEIGHT_NEWTONS_PER_METER);
    // Sur un circuit la voiture est dessinée dans le repère de la route : le poids, lui, reste vertical.
    if (clip.channels.road) down.applyQuaternion(q.set(clip.get('road', 3), clip.get('road', 4), clip.get('road', 5), clip.get('road', 6)).normalize().invert());
    set(arrows.weight, show.has('mass'), center, down, 'mass', weight, 'mass');
    const ax = clip.smooth('acceleration', 0, 0.1), ay = clip.smooth('acceleration', 1, 0.1);
    set(arrows.inertia, show.has('mass'), center, v[2].set(-ax, -ay, 0).multiplyScalar(METERS_PER_G), 'inertia', Math.hypot(ax, ay) * weight, 'mass');
  }

  /** Les organes hors de la rubrique s'effacent ; l'organe choisi ressort. */
  emphasize(view) {
    for (const [id, objects] of this.parts) {
      const chosen = view.selected === id;
      for (const object of objects) object.traverse((node) => {
        if (!node.isMesh) return;
        // Une flèche affichée reste nette, même si son pneu n'est pas de la rubrique.
        const active = node.parent instanceof Arrow && !view.selected ? true : view.active(id);
        const paint = node.material;
        if (paint.userData.opacity === undefined) paint.userData.opacity = paint.opacity;
        const opacity = active ? paint.userData.opacity : paint.userData.opacity * 0.16;
        if (paint.opacity !== opacity) {
          if (paint.transparent !== opacity < 1) { paint.transparent = opacity < 1; paint.needsUpdate = true; }
          paint.opacity = opacity;
          paint.depthWrite = active;
        }
        if (paint.emissive && !(node.parent instanceof Arrow)) {
          if (paint.userData.glow === undefined) { paint.userData.glow = paint.emissiveIntensity; paint.userData.emissive = paint.emissive.clone(); }
          paint.emissive.copy(chosen ? CHOSEN : paint.userData.emissive);
          paint.emissiveIntensity = chosen ? 0.35 : paint.userData.glow;
        }
      });
    }
  }

  /** Point visé quand un organe est choisi. */
  anchor(id) {
    const box = new THREE.Box3();
    for (const object of this.parts.get(id) ?? []) if (!(object instanceof Arrow)) box.expandByObject(object);
    return box.isEmpty() ? null : box.getCenter(new THREE.Vector3());
  }
}

const CHOSEN = new THREE.Color('#5aa7ff');

function isInside(node, ancestor) {
  for (let item = node; item; item = item.parent) if (item === ancestor) return true;
  return false;
}
