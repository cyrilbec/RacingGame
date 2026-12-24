// Courbe d'une grandeur sur toute la manœuvre, avec l'instant courant et une lecture au survol. Un clic déplace la lecture.
const NS = 'http://www.w3.org/2000/svg', WIDTH = 340, HEIGHT = 92, PAD = 4;

function node(name, attributes, parent) {
  const element = document.createElementNS(NS, name);
  for (const [key, value] of Object.entries(attributes)) element.setAttribute(key, value);
  parent?.append(element);
  return element;
}

export class Chart {
  constructor(host, onSeek) {
    this.host = host;
    host.innerHTML = '<div class="chart-head"><span class="chart-title"></span><span class="chart-value"></span></div>';
    this.title = host.querySelector('.chart-title');
    this.value = host.querySelector('.chart-value');
    this.svg = node('svg', { viewBox: `0 0 ${WIDTH} ${HEIGHT}`, preserveAspectRatio: 'none', role: 'img' }, host);
    this.zero = node('line', { class: 'zero', x1: 0, x2: WIDTH }, this.svg);
    this.marks = node('g', { class: 'marks' }, this.svg);
    this.line = node('path', { class: 'line', 'vector-effect': 'non-scaling-stroke' }, this.svg);
    this.cursor = node('line', { class: 'cursor', y1: 0, y2: HEIGHT }, this.svg);
    this.hover = node('line', { class: 'hover', y1: 0, y2: HEIGHT, visibility: 'hidden' }, this.svg);
    this.range = document.createElement('div');
    this.range.className = 'chart-range';
    host.append(this.range);
    const timeAt = (event) => {
      const box = this.svg.getBoundingClientRect();
      return Math.min(Math.max((event.clientX - box.left) / box.width, 0), 1) * this.clip.duration;
    };
    this.svg.addEventListener('pointermove', (event) => { this.hoverTime = timeAt(event); this.update(); });
    this.svg.addEventListener('pointerleave', () => { this.hoverTime = null; this.update(); });
    this.svg.addEventListener('pointerdown', (event) => onSeek(timeAt(event)));
  }

  /** Une valeur par image ; sur un tour entier, moyenne autour de l'image pour que la courbe reste lisible. */
  sample(clip, spec) {
    const raw = Array.from({ length: clip.frames }, (_, i) => clip.at(spec.channel, i, spec.k)), half = clip.lap ? 15 : 0;
    if (!half) return raw.map((value) => (value === null ? null : value * spec.scale));
    const sums = [0];
    for (const value of raw) sums.push(sums[sums.length - 1] + (value ?? 0));
    return raw.map((value, i) => {
      const from = Math.max(0, i - half), to = Math.min(raw.length, i + half + 1);
      return value === null ? null : ((sums[to] - sums[from]) / (to - from)) * spec.scale;
    });
  }

  show(clip, spec) {
    if (this.clip === clip && this.key === `${spec.channel}/${spec.k}`) { this.spec = spec; return; }
    Object.assign(this, { clip, spec, key: `${spec.channel}/${spec.k}`, hoverTime: null });
    const values = this.sample(clip, spec), known = values.filter((value) => value !== null);
    this.host.hidden = known.length === 0;
    if (!known.length) return;
    this.values = values;
    let low = Math.min(0, ...known), high = Math.max(0, ...known);
    if (high - low < 1e-6) high = low + 1;
    const y = (value) => HEIGHT - PAD - ((value - low) / (high - low)) * (HEIGHT - 2 * PAD);
    this.line.setAttribute('d', values.map((value, i) => (value === null ? '' : `${i ? 'L' : 'M'}${((i / (clip.frames - 1)) * WIDTH).toFixed(1)} ${y(value).toFixed(1)}`)).join(''));
    this.line.style.stroke = spec.color;
    this.zero.setAttribute('y1', y(0));
    this.zero.setAttribute('y2', y(0));
    this.marks.replaceChildren(...clip.steps.slice(1).filter((step) => !clip.lap || step.mark).map((step) => node('line', { x1: (step.t / clip.duration) * WIDTH, x2: (step.t / clip.duration) * WIDTH, y1: 0, y2: HEIGHT })));
    this.title.textContent = spec.title;
    this.svg.setAttribute('aria-label', spec.title);
    this.range.textContent = `De ${spec.format(Math.min(...known))} à ${spec.format(Math.max(...known))} pendant ${clip.lap ? 'le tour' : 'la manœuvre'}`;
    this.update();
  }

  update() {
    if (!this.clip || this.host.hidden) return;
    const time = this.hoverTime ?? this.clip.time, value = this.values[Math.round(time * this.clip.hz)];
    const x = (this.clip.time / this.clip.duration) * WIDTH;
    this.cursor.setAttribute('x1', x);
    this.cursor.setAttribute('x2', x);
    this.hover.setAttribute('visibility', this.hoverTime == null ? 'hidden' : 'visible');
    this.hover.setAttribute('x1', (time / this.clip.duration) * WIDTH);
    this.hover.setAttribute('x2', (time / this.clip.duration) * WIDTH);
    this.value.textContent = value == null ? '' : `${this.spec.format(value)}${this.hoverTime == null ? '' : ` à ${time.toFixed(1).replace('.', ',')} s`}`;
  }
}
