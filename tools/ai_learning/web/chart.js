// Temps au tour par génération : le meilleur, le centre et chaque essai. Une cassure sépare deux recherches, dont les temps ne se comparent pas.
const NS = 'http://www.w3.org/2000/svg', WIDTH = 394, HEIGHT = 190, LEFT = 44, RIGHT = 8, TOP = 20, BOTTOM = 22;

function node(name, attributes, parent, text) {
  const element = document.createElementNS(NS, name);
  for (const [key, value] of Object.entries(attributes)) element.setAttribute(key, value);
  if (text !== undefined) element.textContent = text;
  parent?.append(element);
  return element;
}

export class Chart {
  constructor(host, { select, hover }) {
    host.innerHTML = '<div class="keys"><span><i style="--c:var(--centre)"></i>Ce que l\'IA sait faire</span><span><i style="--c:var(--best)"></i>Meilleur essai depuis le début de l\'étape</span><span><i class="round" style="--c:var(--other)"></i>Chaque essai</span></div>';
    this.svg = node('svg', { viewBox: `0 0 ${WIDTH} ${HEIGHT}`, role: 'img', 'aria-label': 'Temps au tour par génération' }, host);
    const index = (event) => {
      const box = this.svg.getBoundingClientRect(), x = ((event.clientX - box.left) / box.width) * WIDTH;
      return Math.min(Math.max(Math.round(((x - LEFT) / (WIDTH - LEFT - RIGHT)) * Math.max(1, this.series.length - 1)), 0), this.series.length - 1);
    };
    this.svg.addEventListener('pointerdown', (event) => this.series?.length && select(index(event)));
    this.svg.addEventListener('pointermove', (event) => this.series?.length && hover(this.series[index(event)], event));
    this.svg.addEventListener('pointerleave', () => hover(null));
  }

  x(i) { return LEFT + (i / Math.max(1, this.series.length - 1)) * (WIDTH - LEFT - RIGHT); }

  show(series, label) {
    this.series = series;
    this.svg.replaceChildren();
    if (!series.length) return;
    const lines = series.flatMap((g) => [g.centre, g.best]).filter((value) => value !== null), trials = series.flatMap((g) => g.scores ?? []).filter((value) => value !== null).sort((a, b) => a - b);
    if (!lines.length) return;
    // Quelques essais très pénalisés écraseraient les courbes : l'échelle couvre les courbes et neuf essais sur dix, les autres sont posés au bord.
    const low = Math.min(...lines, ...trials.slice(0, 1)), high = Math.max(...lines, trials.length ? trials[Math.floor(0.9 * (trials.length - 1))] : -Infinity), span = Math.max(high - low, 0.2);
    const y = (value) => TOP + (1 - Math.min((value - low) / span, 1)) * (HEIGHT - TOP - BOTTOM);
    const step = [0.05, 0.1, 0.2, 0.5, 1, 2, 5, 10, 20].find((s) => span / s <= 5) ?? 50;
    for (let value = Math.ceil(low / step) * step; value <= high + 1e-9; value += step) {
      node('line', { class: 'grid', x1: LEFT, x2: WIDTH - RIGHT, y1: y(value), y2: y(value) }, this.svg);
      node('text', { x: LEFT - 6, y: y(value) + 4, 'text-anchor': 'end' }, this.svg, value.toFixed(step < 0.1 ? 2 : 1).replace('.', ','));
    }
    const phases = [...new Set(series.map((g) => g.phase))].map((phase) => series.map((g, i) => ({ g, i })).filter(({ g }) => g.phase === phase));
    for (const points of phases) {
      const from = points[0].i, start = from ? (this.x(from) + this.x(from - 1)) / 2 : LEFT;
      if (from) node('line', { class: 'split', x1: start, x2: start, y1: 4, y2: HEIGHT - BOTTOM }, this.svg);
      node('text', { x: start + 5, y: 13 }, this.svg, label(points[0].g));
      for (const { g, i } of points) for (const score of g.scores ?? []) if (score !== null) node('circle', { class: 'dot', cx: this.x(i), cy: y(score), r: 1.8 }, this.svg);
      for (const key of ['centre', 'best']) {
        let pen = 'M';
        const path = points.map(({ g, i }) => { if (g[key] === null) { pen = 'M'; return ''; } const part = `${pen}${this.x(i).toFixed(1)} ${y(g[key]).toFixed(1)}`; pen = 'L'; return part; }).join('');
        node('path', { d: path, style: `stroke:var(--${key})` }, this.svg);
      }
    }
    node('text', { x: LEFT, y: HEIGHT - 6 }, this.svg, 'génération 1');
    node('text', { x: WIDTH - RIGHT, y: HEIGHT - 6, 'text-anchor': 'end' }, this.svg, `${series.length}`);
    this.now = node('line', { class: 'now', y1: TOP - 3, y2: HEIGHT - BOTTOM }, this.svg);
    this.mark(this.index ?? 0);
  }

  mark(index) {
    this.index = index;
    if (!this.now || !this.series.length) return;
    const x = this.x(Math.min(index, this.series.length - 1));
    this.now.setAttribute('x1', x);
    this.now.setAttribute('x2', x);
  }
}
