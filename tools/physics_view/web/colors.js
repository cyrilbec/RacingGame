// Couleurs : une grandeur garde la même partout (flèche, jauge, courbe, légende).
export const COLOR = {
  load: '#338ced', long: '#e76624', lat: '#00a888', torque: '#d28e05', air: '#9887ef', bar: '#e24d8b',
  mass: '#efefef', good: '#0aac23', warning: '#fbb315', critical: '#dc3c3d', idle: '#6b7280', steel: '#8b93a1', dark: '#2b2f36',
};

const channel = (hex, k) => parseInt(hex.slice(1 + 2 * k, 3 + 2 * k), 16);
export function mix(a, b, t) {
  const x = Math.min(Math.max(t, 0), 1);
  return '#' + [0, 1, 2].map((k) => Math.round(channel(a, k) + (channel(b, k) - channel(a, k)) * x).toString(16).padStart(2, '0')).join('');
}

/** Adhérence utilisée : gris au repos, vert, jaune, rouge à la limite. */
export function gripColor(share) {
  if (share < 0.05) return COLOR.idle;
  if (share < 0.6) return mix(COLOR.idle, COLOR.good, share / 0.45);
  if (share < 0.85) return mix(COLOR.good, COLOR.warning, (share - 0.6) / 0.25);
  return mix(COLOR.warning, COLOR.critical, (share - 0.85) / 0.13);
}
export const gripState = (share) => (share < 0.6 ? 'marge' : share < 0.9 ? 'proche de la limite' : 'à la limite');

/** Température de gomme : bleu trop froid, gris dans la bonne plage, rouge trop chaud. */
export function tireHeatColor(celsius, low, high) {
  if (celsius < low) return mix('#d9dde3', '#1b64be', (low - celsius) / Math.max(low - 20, 1));
  if (celsius > high) return mix('#d9dde3', COLOR.critical, (celsius - high) / 40);
  return '#d9dde3';
}
/** Disque de frein : gris à froid, puis rouge, orange et jaune pâle à l'incandescence. */
export function discColor(celsius) {
  if (celsius < 100) return mix('#7b828e', '#8a5a50', celsius / 100);
  if (celsius < 400) return mix('#8a5a50', '#c02418', (celsius - 100) / 300);
  return celsius < 650 ? mix('#c02418', '#ff7a1c', (celsius - 400) / 250) : mix('#ff7a1c', '#ffe9a8', (celsius - 650) / 250);
}
