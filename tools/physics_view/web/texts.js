// Textes de l'outil, pour une personne qui ne connaît pas la mécanique. Chaque phrase « en ce moment » se lit dans l'enregistrement.
import { WHEELS } from './data.js';
import { COLOR, discColor, gripColor, gripState, tireHeatColor } from './colors.js';

const G = 9.80665;
const number = (value, digits = 0) => value.toLocaleString('fr-FR', { minimumFractionDigits: digits, maximumFractionDigits: digits, signDisplay: 'negative' });
export const units = { force: 'kg' };

/** Effort lisible : en kilos (le poids qui appuierait autant) ou en newtons. */
export function force(newtons) {
  if (newtons === null) return 'non disponible';
  return units.force === 'kg' ? `${number(newtons / G)} kg` : `${number(newtons)} N`;
}
const percent = (share) => `${number(share * 100)} %`;
const degrees = (value, digits = 1) => `${number(value, digits)}°`;
const heat = (value) => `${number(value)} °C`;
const torque = (value) => `${number(value)} N·m`;
const four = (clip, name) => [0, 1, 2, 3].map((k) => clip.smooth(name, k));
const sum = (values) => values.reduce((total, value) => total + value, 0);

/** État général, partagé par les phrases. */
function state(clip) {
  const load = four(clip, 'load'), total = Math.max(sum(load), 1);
  return {
    speed: clip.get('speed') * 3.6, ax: clip.smooth('acceleration', 0, 0.2), ay: clip.smooth('acceleration', 1, 0.2),
    load, total, front: (load[0] + load[1]) / total, left: (load[0] + load[2]) / total,
    throttle: clip.get('controls', 1), brake: clip.get('controls', 2), steer: clip.get('controls', 0),
  };
}

function motion(clip, ctx) {
  const s = state(clip), lines = [];
  if (s.speed < 2 && Math.abs(s.ax) < 0.1) return [`La voiture est arrêtée. Ses ${number(clip.get('mass'))} kg reposent sur les quatre pneus.`];
  if (s.ax < -0.25) lines.push(`La voiture freine à ${number(-s.ax, 1)} g : les pneus avant portent ${percent(s.front)} de la charge, contre ${percent(ctx.restFront)} à l'arrêt.`);
  else if (s.ax > 0.2) lines.push(`La voiture accélère à ${number(s.ax, 1)} g : les pneus arrière portent ${percent(1 - s.front)} de la charge, contre ${percent(1 - ctx.restFront)} à l'arrêt.`);
  if (Math.abs(s.ay) > 0.2) lines.push(`Elle tourne à ${s.ay > 0 ? 'gauche' : 'droite'} à ${number(Math.abs(s.ay), 1)} g : les pneus ${s.ay > 0 ? 'de droite' : 'de gauche'}, à l'extérieur, portent ${percent(s.ay > 0 ? 1 - s.left : s.left)} de la charge.`);
  if (!lines.length) lines.push(`Vitesse stable de ${number(s.speed)} km/h : aucun grand effort dans les pneus.`);
  return lines;
}

function worstGrip(clip) {
  const grip = four(clip, 'grip'), wheel = grip.indexOf(Math.max(...grip));
  return { wheel, share: grip[wheel] };
}

function gripLine(clip) {
  const { wheel, share } = worstGrip(clip);
  if (share < 0.05) return 'Les pneus roulent sans forcer.';
  if (share < 0.6) return `Le pneu le plus sollicité est l'${WHEELS[wheel]} : il utilise ${percent(share)} de son adhérence, il reste de la marge.`;
  if (share < 0.9) return `Le pneu ${WHEELS[wheel]} approche de sa limite (${percent(share)} de son adhérence).`;
  return `Le pneu ${WHEELS[wheel]} est à sa limite : il ne peut pas pousser ni tourner plus fort.`;
}

const GEAR = (gear) => (gear === 0 ? 'point mort' : gear < 0 ? 'marche arrière' : `${gear}${gear === 1 ? 're' : 'e'}`);
const CLUTCH = ['ouvert : le moteur est séparé des roues', 'en glissement : il transmet une partie du couple', 'collé : le moteur entraîne directement les roues'];

function engineLines(clip, ctx) {
  const lines = [], gear = clip.near('gear'), power = clip.smooth('engineTorque', 0), net = clip.smooth('engineTorque', 1), drive = clip.smooth('driveTorque', 2) + clip.smooth('driveTorque', 3);
  if (clip.near('shiftPhase') > 0) lines.push('Changement de rapport en cours : la poussée est coupée un instant.');
  else if (gear === 0) lines.push('Boîte au point mort : le moteur tourne, mais n\'entraîne pas les roues.');
  if (drive > 100) lines.push(`Le moteur donne ${torque(net)}. Après la boîte et le différentiel, les roues arrière reçoivent ${torque(drive)} en tout.`);
  else if (drive < -60) lines.push('Gaz fermés, rapport engagé : le moteur retient les roues arrière. C\'est le frein moteur.');
  else if (power < 40 && gear === 0) lines.push('Le moteur tourne presque à vide.');
  if (ctx.sheet.hasTractionControl && clip.near('tractionControl') < 0.97) lines.push('L\'antipatinage réduit la puissance : les roues arrière allaient patiner.');
  return lines.length ? lines : ['Le moteur compense seulement les frottements et la résistance de l\'air.'];
}

function brakeLines(clip, ctx) {
  const pedal = clip.get('controls', 2), discs = four(clip, 'discTemperature'), lines = [];
  if (pedal < 0.02) lines.push('La pédale est relâchée : les plaquettes ne serrent pas les disques.');
  else if (clip.get('speed') < 0.5) lines.push('Pédale appuyée, voiture arrêtée : les freins tiennent les roues, sans chauffer.');
  else {
    const work = four(clip, 'brakeTorque'), front = (work[0] + work[1]) / Math.max(sum(work), 1);
    lines.push(`Pédale à ${percent(pedal)}. Les freins avant font ${percent(front)} du freinage.`);
    if (ctx.sheet.hasAbs && Math.min(...[0, 1, 2, 3].map((k) => clip.near('abs', k))) < 0.97) lines.push('L\'ABS relâche un peu la pression : une roue allait se bloquer.');
  }
  lines.push(`Disque le plus chaud : ${heat(Math.max(...discs))}.`);
  return lines;
}

function airLines(clip) {
  const drag = clip.smooth('aero', 0);
  if (drag === null) return ['Cette voiture ne publie pas ses efforts d\'air.'];
  const down = clip.smooth('aero', 1) + clip.smooth('aero', 2), weight = clip.get('mass') * G;
  if (clip.get('speed') < 5) return ['À cette vitesse, l\'air n\'a presque aucun effet.'];
  return [`L'air appuie la voiture au sol avec ${force(down)}, soit ${percent(down / weight)} de son poids en plus.`, `Il la freine aussi avec ${force(drag)}. À vitesse double, ces deux efforts sont environ quatre fois plus forts.`];
}

/** Couple de la route au volant ; positif : vers la gauche. */
function steeringEffort(clip) {
  const effort = clip.smooth('steering', 0);
  return `${number(Math.abs(effort), 1)} N·m${Math.abs(effort) < 0.1 ? '' : effort > 0 ? ' vers la gauche' : ' vers la droite'}`;
}

function steeringLines(clip) {
  const wheel = clip.get('controls', 0) * 57.2958, front = (clip.get('wheelAngle', 0) + clip.get('wheelAngle', 1)) / 2, effort = clip.smooth('steering', 0), lines = [];
  if (Math.abs(wheel) < 2) lines.push('Le volant est droit.');
  else lines.push(`Volant tourné de ${degrees(Math.abs(wheel), 0)} à ${wheel > 0 ? 'gauche' : 'droite'} : les roues avant pivotent de ${degrees(Math.abs(front))} seulement.`);
  if (Math.abs(effort) > 1) lines.push(`La route renvoie ${number(Math.abs(effort), 1)} N·m dans le volant. Cet effort vient des pneus avant.`);
  const grip = Math.max(clip.get('grip', 0), clip.get('grip', 1));
  if (grip > 0.95 && Math.abs(wheel) > 20) lines.push('Les pneus avant sont à la limite : tourner plus n\'aide pas, et le volant devient plus léger.');
  return lines;
}

function suspensionLines(clip) {
  const speed = four(clip, 'travelSpeed'), travel = four(clip, 'travel01'), most = travel.indexOf(Math.max(...travel)), fastest = speed.reduce((best, value, k) => (Math.abs(value) > Math.abs(speed[best]) ? k : best), 0);
  const lines = [`La suspension la plus enfoncée est l'${WHEELS[most]} : ${percent(travel[most])} de sa course.`];
  if (Math.abs(speed[fastest]) > 0.02) lines.push(`À l'${WHEELS[fastest]}, la roue ${speed[fastest] > 0 ? 'monte' : 'descend'} de ${number(Math.abs(speed[fastest]) * 100)} cm/s : l'amortisseur freine ce mouvement.`);
  else lines.push('Les suspensions bougent à peine : les amortisseurs ne travaillent pas.');
  const bar = Math.max(Math.abs(clip.smooth('antiRollForce', 0)), Math.abs(clip.smooth('antiRollForce', 2)));
  if (bar > 80) lines.push(`La caisse penche : les barres antiroulis la redressent avec jusqu'à ${force(bar)} par roue.`);
  return lines;
}

/** Tuiles des quatre roues : valeur, part de la jauge (0 à 1) et couleur. */
const tile = (name, max, format, color, transform = (x) => x) => (clip, wheel) => {
  // Une température évolue lentement : sa moyenne serait en retard sur la courbe.
  const value = name.endsWith('Temperature') ? clip.get(name, wheel) : clip.smooth(name, wheel);
  return { text: format(value), share: Math.min(Math.abs(transform(value)) / max, 1), color: typeof color === 'function' ? color(value, wheel) : color };
};
const chart = (title, channel, k, color, format, scale = 1) => ({ title, channel, k, color, format, scale });
const legend = { load: [COLOR.load, 'Appui au sol'], long: [COLOR.long, 'Pousse ou freine'], lat: [COLOR.lat, 'Fait tourner'], air: [COLOR.air, 'Appui de l\'air'], drag: [COLOR.long, 'Résistance de l\'air'], mass: [COLOR.mass, 'Poids'], inertia: [COLOR.warning, 'Élan de la voiture'], spring: [COLOR.load, 'Ressort'], damper: [COLOR.lat, 'Amortisseur'], bar: [COLOR.bar, 'Barre antiroulis'], torque: [COLOR.torque, 'Couple'] };
/** Courbe du sens où la manœuvre secoue le plus : en long ou en travers. */
const accelerationChart = (clip) => {
  const peak = [0, 1].map((axis) => { let most = 0; for (let i = 0; i < clip.frames; i++) most = Math.max(most, Math.abs(clip.at('acceleration', i, axis) ?? 0)); return most; });
  const [axis, title] = peak[1] > peak[0] ? [1, 'Accélération vers la gauche (+) ou la droite (−)'] : [0, 'Accélération avant (+) ou freinage (−)'];
  return chart(title, 'acceleration', axis, COLOR.warning, (x) => `${number(x, 2)} g`);
};
const gripTile = tile('grip', 1, percent, (value) => gripColor(value));

export const VIEWS = [
  { id: 'overview', name: 'Vue d\'ensemble', arrows: ['load', 'long', 'lat'], parts: null, legend: [legend.load, legend.long, legend.lat],
    intro: 'Une voiture ne touche la route que par quatre surfaces grandes comme une main. Tout ce qu\'elle fait passe par là : porter son poids, pousser, freiner, tourner.',
    now: (clip, ctx) => [...motion(clip, ctx), gripLine(clip)], tileTitle: 'Adhérence utilisée par chaque pneu', tile: gripTile, chart: () => chart('Vitesse', 'speed', 0, COLOR.load, (x) => `${number(x)} km/h`, 3.6) },
  { id: 'mass', name: 'Poids', arrows: ['mass', 'load'], parts: ['mass', 'tire', 'fuel'], legend: [legend.mass, legend.inertia, legend.load],
    intro: 'Le poids agit comme s\'il était réuni en un point, la boule blanche. Quand la voiture freine, accélère ou tourne, son élan (flèche jaune) charge certains pneus et en soulage d\'autres.',
    now: motion, tileTitle: 'Charge portée par chaque pneu', tile: tile('load', 8000, force, COLOR.load), chart: accelerationChart },
  { id: 'tires', name: 'Pneus', arrows: ['load', 'long', 'lat'], parts: ['tire'], legend: [legend.load, legend.long, legend.lat], paint: true,
    intro: 'Un pneu agrippe la route en se tordant. Plus il est chargé, plus il peut tirer fort, mais son adhérence a une limite. Au-delà, il glisse.',
    now: (clip) => [gripLine(clip), tireHeatLine(clip)], tileTitle: 'Adhérence utilisée', tile: gripTile, chart: () => chart('Adhérence utilisée, pneu avant droit', 'grip', 1, COLOR.good, (x) => `${number(x)} %`, 100) },
  { id: 'suspension', name: 'Suspension', arrows: ['spring'], parts: ['spring', 'arm', 'bar'], legend: [legend.spring, legend.damper, legend.bar],
    intro: 'Le ressort porte la caisse. L\'amortisseur freine les mouvements pour qu\'elle ne rebondisse pas. La barre antiroulis relie la gauche et la droite pour que la caisse penche moins.',
    now: suspensionLines, tileTitle: 'Enfoncement de la suspension', tile: tile('travel01', 1, percent, COLOR.load), chart: () => chart('Enfoncement, suspension avant gauche', 'travel', 0, COLOR.load, (x) => `${number(x, 1)} mm`, 1000) },
  { id: 'engine', name: 'Moteur et boîte', arrows: ['long'], parts: ['engine', 'clutch', 'gearbox', 'differential', 'shafts', 'fuel'], legend: [legend.torque, legend.long],
    intro: 'Le moteur tourne vite avec peu de force. La boîte échange de la vitesse contre de la force. Le différentiel la partage entre les deux roues arrière et les laisse tourner à des vitesses différentes.',
    now: engineLines, tileTitle: 'Couple reçu par chaque roue', tile: tile('driveTorque', 2500, torque, COLOR.torque), chart: () => chart('Régime du moteur', 'rpm', 0, COLOR.torque, (x) => `${number(x)} tr/min`) },
  { id: 'brakes', name: 'Freins', arrows: ['long'], parts: ['brake'], legend: [legend.long],
    intro: 'Les plaquettes serrent un disque qui tourne avec la roue. Le frottement transforme la vitesse en chaleur. Mais c\'est toujours le pneu qui ralentit la voiture.',
    now: brakeLines, tileTitle: 'Température des disques', tile: tile('discTemperature', 600, heat, (value) => discColor(value)), chart: () => chart('Disque avant gauche', 'discTemperature', 0, COLOR.critical, (x) => `${number(x)} °C`) },
  { id: 'air', name: 'Air', arrows: ['air'], parts: ['air'], legend: [legend.air, legend.drag],
    intro: 'L\'air qui passe sur les ailerons et sous le plancher plaque la voiture au sol : les pneus adhèrent mieux sans que la voiture soit plus lourde. En échange, il la freine.',
    now: airLines, rows: (clip) => [['Appui avant', force(clip.smooth('aero', 1))], ['Appui arrière', force(clip.smooth('aero', 2))], ['Résistance', force(clip.smooth('aero', 0))], ['Hauteur de caisse avant', clip.get('rideHeight', 0) === null ? 'non disponible' : `${number(clip.smooth('rideHeight', 0) * 1000)} mm`], ['Hauteur de caisse arrière', clip.get('rideHeight', 1) === null ? 'non disponible' : `${number(clip.smooth('rideHeight', 1) * 1000)} mm`]],
    chart: () => chart('Appui de l\'air à l\'arrière', 'aero', 2, COLOR.air, force) },
  { id: 'steering', name: 'Direction', arrows: ['lat'], parts: ['steering', 'tire0', 'tire1'], legend: [legend.lat],
    intro: 'Le volant fait glisser une barre, la crémaillère, qui pousse les roues avant. En retour, les pneus avant renvoient un effort dans le volant : c\'est ainsi que le pilote sent la route.',
    now: steeringLines, rows: (clip) => [['Angle du volant', degrees(clip.get('controls', 0) * 57.2958, 0)], ['Roue avant gauche', degrees(clip.get('wheelAngle', 0))], ['Roue avant droite', degrees(clip.get('wheelAngle', 1))], ['Crémaillère', `${number(clip.get('rack') * 1000, 1)} mm`], ['Effort au volant', steeringEffort(clip)]],
    chart: () => chart('Effort au volant, vers la gauche (+) ou la droite (−)', 'steering', 0, COLOR.lat, (x) => `${number(x, 1)} N·m`) },
];

function tireHeatLine(clip) {
  const heats = four(clip, 'tireTemperature'), hot = heats.indexOf(Math.max(...heats));
  return `Pneu le plus chaud : ${WHEELS[hot]}, ${heat(heats[hot])} en surface.`;
}

const side = (wheel) => WHEELS[wheel];

/** Fiche d'un organe : nom, rôle, phrases du moment, valeurs et courbe. */
export function partCard(id, ctx) {
  const [, kind, digit] = /^([a-z]+)(\d)?$/.exec(id) ?? [], wheel = Number(digit), { sheet } = ctx;
  switch (kind) {
    case 'tire': {
      const k = wheel < 2 ? 0 : 2, low = sheet.tireWindow[k], high = sheet.tireWindow[k + 1];
      return {
        title: `Pneu ${side(wheel)}`, role: 'Seul lien avec la route. Il porte une part de la voiture et transmet tous les efforts.',
        now: (clip) => {
          const share = clip.smooth('grip', wheel), slide = clip.smooth('saturation', wheel), surface = clip.smooth('tireTemperature', wheel);
          if (clip.get('load', wheel) < 20) return ['Ce pneu ne touche presque plus le sol : il ne peut ni pousser ni tourner.'];
          return [share < 0.05 ? 'Il roule sans forcer.' : `Il utilise ${percent(share)} de son adhérence : ${gripState(share)}.`, slide > 0.05 ? `${percent(Math.min(slide, 1))} de la charge en contact porte sur de la gomme qui glisse.` : 'La gomme en contact ne glisse presque pas.',
            surface < low ? `Il est froid (${heat(surface)}) : il adhère mieux entre ${low} et ${high} °C.` : surface > high ? `Il est trop chaud (${heat(surface)}) : il adhère mieux entre ${low} et ${high} °C.` : `Sa température (${heat(surface)}) est dans la bonne plage.`];
        },
        rows: (clip) => [['Charge portée', force(clip.smooth('load', wheel)), COLOR.load], ['Pousse (+) ou freine (−)', force(clip.smooth('forceLong', wheel)), COLOR.long], ['Fait tourner', force(Math.abs(clip.smooth('forceLat', wheel))), COLOR.lat],
          ['Angle de dérive', degrees(clip.smooth('slipAngle', wheel)), null, 'Écart entre la direction de la roue et sa trajectoire réelle.'], ['Glissement', `${number(clip.smooth('slipRatio', wheel) * 100, 1)} %`, null, 'Différence entre la vitesse de la gomme et celle de la route. Positif : la roue patine. Négatif : elle freine.'],
          ['Gomme : gauche, milieu, droite', [0, 1, 2].map((band) => number(clip.smooth('bandTemperature', wheel * 3 + band))).join(' · ') + ' °C', tireHeatColor(clip.smooth('tireTemperature', wheel), low, high)], ['Cœur du pneu', heat(clip.smooth('carcassTemperature', wheel))],
          ['Pression', `${number(clip.smooth('pressure', wheel), 2)} bar`], ['Écrasement', `${number(clip.smooth('deflection', wheel) * 1000, 1)} mm`], ['Usure', `${number(clip.get('wear', wheel) * 100, 2)} %`]],
        chart: chart('Adhérence utilisée', 'grip', wheel, COLOR.good, (x) => `${number(x)} %`, 100),
      };
    }
    case 'spring': return {
      title: `Ressort et amortisseur, ${side(wheel)}`, role: 'Le ressort porte la caisse et suit les bosses. L\'amortisseur, au centre, freine le mouvement dans les deux sens.',
      now: (clip) => {
        const speed = clip.smooth('travelSpeed', wheel, 0.05);
        return [`Suspension enfoncée de ${number(clip.get('travel', wheel) * 1000)} mm sur ${number(sheet.suspensionTravel[wheel < 2 ? 0 : 1] * 1000)}.`, Math.abs(speed) < 0.01 ? 'Elle ne bouge presque pas : l\'amortisseur ne fait rien.' : speed > 0 ? 'La roue et la caisse se rapprochent : l\'amortisseur freine ce mouvement.' : 'La roue et la caisse s\'écartent : l\'amortisseur freine ce mouvement.'];
      },
      rows: (clip) => [['Ressort', force(clip.smooth('springForce', wheel) + clip.smooth('heaveForce', wheel)), COLOR.load, 'Effort ramené à la roue.'], ['Amortisseur', force(clip.smooth('damperForce', wheel, 0.03)), COLOR.lat, 'Frottement compris. Positif : pousse la caisse vers le haut.'], ['Barre antiroulis', force(clip.smooth('antiRollForce', wheel)), COLOR.bar], ['Total', force(clip.smooth('suspensionForce', wheel))], ['Vitesse de la suspension', `${number(clip.smooth('travelSpeed', wheel, 0.03) * 100, 1)} cm/s`]],
      chart: chart('Enfoncement', 'travel', wheel, COLOR.load, (x) => `${number(x, 1)} mm`, 1000),
    };
    case 'arm': return {
      title: `Bras de suspension, ${side(wheel)}`, role: 'Des barres articulées guident la roue. Elle peut monter et descendre, mais reste bien orientée par rapport à la route.',
      now: (clip) => [`La roue penche de ${degrees(Math.abs(clip.get('camber', wheel)))} vers ${clip.get('camber', wheel) < 0 ? 'l\'intérieur' : 'l\'extérieur'}. En virage, cette inclinaison (le carrossage) aide le pneu à rester à plat.`],
      rows: (clip) => [['Carrossage', degrees(clip.get('camber', wheel), 2)], ['Angle de braquage', degrees(clip.get('wheelAngle', wheel), 2)]], chart: chart('Carrossage', 'camber', wheel, COLOR.lat, (x) => `${number(x, 2)}°`),
    };
    case 'bar': {
      const axle = wheel;
      return {
        title: `Barre antiroulis ${axle ? 'arrière' : 'avant'}`, role: 'Une barre relie les roues gauche et droite. Quand la caisse penche, elle se tord et la redresse. Si les deux roues montent ensemble, elle ne fait rien.',
        now: (clip) => { const f = clip.smooth('antiRollForce', axle * 2); return [Math.abs(f) < 40 ? 'La caisse est presque à plat : la barre ne force pas.' : `Elle se tord : elle ajoute ${force(Math.abs(f))} sur la roue ${f > 0 ? 'gauche' : 'droite'} et enlève autant de l'autre côté.`]; },
        rows: (clip) => [['Effort côté gauche', force(clip.smooth('antiRollForce', axle * 2)), COLOR.bar], ['Effort côté droit', force(clip.smooth('antiRollForce', axle * 2 + 1)), COLOR.bar]], chart: chart('Effort côté gauche', 'antiRollForce', axle * 2, COLOR.bar, force),
      };
    }
    case 'brake': return {
      title: `Frein ${side(wheel)}`, role: 'Des plaquettes serrent le disque. Le frottement ralentit la roue et chauffe le disque.',
      now: (clip) => { const work = clip.smooth('brakeTorque', wheel); return [work < 5 ? 'Le frein est relâché.' : clip.get('speed') < 0.5 ? 'Il tient la roue arrêtée.' : `Il retient la roue avec jusqu'à ${torque(work)}.`, sheet.hasAbs && work >= 5 && clip.near('abs', wheel) < 0.97 ? `L'ABS ne laisse passer que ${percent(clip.near('abs', wheel))} de la pression.` : null].filter(Boolean); },
      rows: (clip) => [['Couple de freinage', torque(clip.smooth('brakeTorque', wheel))], ['Température du disque', heat(clip.get('discTemperature', wheel)), discColor(clip.get('discTemperature', wheel))]], chart: chart('Température du disque', 'discTemperature', wheel, COLOR.critical, (x) => `${number(x)} °C`),
    };
    case 'engine': return {
      title: 'Moteur', role: 'Il brûle le carburant pour produire un couple, c\'est-à-dire une force qui fait tourner. Sa position dessinée est indicative.', now: (clip) => engineLines(clip, ctx),
      rows: (clip) => [['Régime', `${number(clip.smooth('rpm', 0, 0.05))} tr/min`], ['Zone rouge', `${number(sheet.redlineRpm)} tr/min`], ['Couple de combustion', torque(clip.smooth('engineTorque', 0)), COLOR.torque], ['Couple utile', torque(clip.smooth('engineTorque', 1)), COLOR.torque, 'Après les frottements du moteur.'], ...(sheet.turbo ? [['Pression du turbo', `${number(clip.get('boost'), 2)} bar`]] : []), ['Eau', heat(clip.get('engineTemperature', 0))], ['Huile', heat(clip.get('engineTemperature', 1))]],
      chart: chart('Couple utile', 'engineTorque', 1, COLOR.torque, (x) => `${number(x)} N·m`),
    };
    case 'clutch': return {
      title: 'Embrayage', role: 'Il relie ou sépare le moteur et la boîte. Il glisse au démarrage pour que la voiture parte sans à-coup.', now: (clip) => [`Embrayage ${CLUTCH[clip.near('clutch', 0)]}.`],
      rows: (clip) => [['Couple transmis', torque(clip.smooth('clutch', 1)), COLOR.torque], ['Écart de vitesse', `${number(clip.smooth('clutch', 2))} tr/min`]], chart: chart('Écart entre moteur et boîte', 'clutch', 2, COLOR.torque, (x) => `${number(x)} tr/min`),
    };
    case 'gearbox': return {
      title: 'Boîte de vitesses', role: 'Un petit rapport donne beaucoup de force et peu de vitesse. Un grand rapport fait l\'inverse. Sa position dessinée est indicative.', now: (clip) => [`Rapport engagé : ${GEAR(clip.near('gear'))}${clip.near('gear') > 0 ? ` sur ${sheet.gears}` : ''}.`, clip.near('shiftPhase') > 0 ? 'Changement de rapport en cours.' : 'Pas de changement en cours.'],
      rows: (clip) => [['Rapport', GEAR(clip.near('gear'))], ['Couple reçu du moteur', torque(clip.smooth('clutch', 1)), COLOR.torque], ['Couple aux deux roues', torque(clip.smooth('driveTorque', 2) + clip.smooth('driveTorque', 3)), COLOR.torque]], chart: chart('Rapport engagé', 'gear', 0, COLOR.torque, (x) => number(x)),
    };
    case 'differential': case 'shafts': return {
      title: kind === 'shafts' ? 'Arbres de roue' : 'Différentiel', role: 'Il partage le couple entre les deux roues arrière et les laisse tourner à des vitesses différentes. En virage, la roue extérieure parcourt plus de chemin.',
      now: (clip) => { const a = clip.smooth('driveTorque', 2), b = clip.smooth('driveTorque', 3), va = clip.smooth('wheelSpeed', 2), vb = clip.smooth('wheelSpeed', 3), gap = Math.abs(va - vb) / Math.max(Math.abs(va), Math.abs(vb), 1);
        return [Math.abs(a + b) < 60 ? 'Presque aucun couple ne passe.' : `Roue gauche : ${torque(a)}. Roue droite : ${torque(b)}.`, gap < 0.005 ? 'Les deux roues tournent à la même vitesse.' : `La roue ${va > vb ? 'gauche' : 'droite'} tourne ${number(gap * 100, 1)} % plus vite.`]; },
      rows: (clip) => [['Couple à gauche', torque(clip.smooth('driveTorque', 2)), COLOR.torque], ['Couple à droite', torque(clip.smooth('driveTorque', 3)), COLOR.torque]], chart: chart('Couple, roue arrière gauche', 'driveTorque', 2, COLOR.torque, (x) => `${number(x)} N·m`),
    };
    case 'fuel': return { title: 'Réservoir', role: 'Le carburant pèse sur la voiture. Elle s\'allège en roulant.', now: (clip) => [`Il reste ${number(clip.get('fuel'), 1)} kg de carburant sur ${number(sheet.fuelCapacityKg)}.`], rows: (clip) => [['Carburant', `${number(clip.get('fuel'), 2)} kg`]], chart: chart('Carburant restant', 'fuel', 0, COLOR.torque, (x) => `${number(x, 2)} kg`) };
    case 'air': return { ...VIEWS.find((view) => view.id === 'air'), title: 'Efforts de l\'air', role: VIEWS.find((view) => view.id === 'air').intro, chart: chart('Appui de l\'air à l\'arrière', 'aero', 2, COLOR.air, force) };
    case 'mass': return { title: 'Centre de gravité', role: 'Le point où le poids de toute la voiture s\'applique. Plus il est bas, moins la charge se déplace. Les flèches du poids et de l\'élan ont leur propre échelle, plus petite que celle des pneus.', now: (clip) => motion(clip, ctx), rows: (clip) => [['Masse totale', `${number(clip.get('mass'))} kg`], ['Hauteur au-dessus du sol', `${number((clip.get('position', 2) + clip.get('centerOfMass', 2) - sheet.centerOfMassHeight) * 100)} cm`], ['Avant (+) ou freinage (−)', `${number(clip.smooth('acceleration', 0), 2)} g`], ['Vers la gauche (+)', `${number(clip.smooth('acceleration', 1), 2)} g`]], chart: chart('Accélération latérale', 'acceleration', 1, COLOR.warning, (x) => `${number(x, 2)} g`) };
    case 'steering': { const view = VIEWS.find((item) => item.id === 'steering'); return { ...view, title: 'Direction', role: view.intro, chart: view.chart() }; }
    default: return null;
  }
}
export { GEAR, number };
