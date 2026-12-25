// Le circuit vu du dessus : piste, couleur par zone, lignes et voitures. Repère du jeu en mètres, y vers le haut.
export class CourseMap {
  constructor(canvas, onFree) {
    this.canvas = canvas;
    this.context = canvas.getContext('2d');
    this.view = { x: 0, y: 0, scale: 1 };
    let last = null;
    canvas.addEventListener('pointerdown', (event) => { last = event; canvas.setPointerCapture(event.pointerId); });
    canvas.addEventListener('pointerup', () => { last = null; });
    canvas.addEventListener('pointermove', (event) => {
      if (!last) return;
      this.view.x -= (event.clientX - last.clientX) / this.view.scale;
      this.view.y += (event.clientY - last.clientY) / this.view.scale;
      last = event;
      onFree();
    });
    canvas.addEventListener('wheel', (event) => {
      event.preventDefault();
      const [x, y] = this.world(event), factor = Math.exp(-event.deltaY * 0.0015);
      this.view.scale = Math.min(Math.max(this.view.scale * factor, 0.02), 60);
      const [nx, ny] = this.world(event);
      this.view.x += x - nx;
      this.view.y += y - ny;
      onFree(true);
    }, { passive: false });
  }

  world(event) {
    const box = this.canvas.getBoundingClientRect();
    return [this.view.x + (event.clientX - box.left - box.width / 2) / this.view.scale, this.view.y - (event.clientY - box.top - box.height / 2) / this.view.scale];
  }

  /** Vue d'ensemble, en laissant la place des boutons en haut et de la légende en bas. */
  fit(course) {
    const span = (values) => values.reduce(([low, high], value) => [Math.min(low, value), Math.max(high, value)], [Infinity, -Infinity]);
    const [x0, x1] = span(course.x), [y0, y1] = span(course.y), width = this.canvas.clientWidth, height = this.canvas.clientHeight;
    const scale = Math.min((width - 60) / (x1 - x0), Math.max(80, height - 170) / (y1 - y0));
    this.view = { x: (x0 + x1) / 2, y: (y0 + y1) / 2 - 10 / scale, scale };
  }

  begin() {
    const ratio = devicePixelRatio || 1, width = this.canvas.clientWidth, height = this.canvas.clientHeight, c = this.context;
    if (this.canvas.width !== Math.round(width * ratio) || this.canvas.height !== Math.round(height * ratio)) { this.canvas.width = Math.round(width * ratio); this.canvas.height = Math.round(height * ratio); }
    c.setTransform(1, 0, 0, 1, 0, 0);
    c.clearRect(0, 0, this.canvas.width, this.canvas.height);
    const s = this.view.scale * ratio;
    c.setTransform(s, 0, 0, -s, (width * ratio) / 2 - this.view.x * s, (height * ratio) / 2 + this.view.y * s);
    c.lineJoin = c.lineCap = 'round';
  }

  get pixel() { return 1 / this.view.scale; }

  offset(course, i, meters) { const n = i % course.nodes; return [course.x[n] + course.rightX[n] * meters, course.y[n] + course.rightY[n] * meters]; }

  path(course, offsets, from = 0, to = course.nodes) {
    this.context.beginPath();
    for (let i = from; i <= to; i++) this.context.lineTo(...this.offset(course, i, offsets ? offsets[i % course.nodes] : 0));
  }

  track(course) {
    const c = this.context;
    c.fillStyle = '#383838';
    c.strokeStyle = '#6a6a6a';
    // De loin, la piste réelle ferait un pixel : un trait la garde visible.
    c.lineWidth = this.pixel;
    c.beginPath();
    for (let i = 0; i <= course.nodes; i++) c.lineTo(...this.offset(course, i, course.upper[i % course.nodes]));
    for (let i = course.nodes; i >= 0; i--) c.lineTo(...this.offset(course, i, course.lower[i % course.nodes]));
    c.fill('evenodd');
    for (const edge of [course.lower, course.upper]) { this.path(course, edge); c.stroke(); }
    this.path(course, null);
    c.strokeStyle = '#383838';
    c.lineWidth = Math.min(9 * this.pixel, 14);
    if (this.view.scale < 0.7) c.stroke();
    const a = this.offset(course, 0, course.lower[0] - 2), b = this.offset(course, 0, course.upper[0] + 2);
    c.beginPath(); c.moveTo(...a); c.lineTo(...b); c.strokeStyle = '#efefef'; c.lineWidth = 2 * this.pixel; c.stroke();
  }

  /** Une couleur par tronçon (`colors[k]`, nul : rien), réparties sur le tour. */
  bands(course, colors) {
    const c = this.context, width = Math.max(7 * this.pixel, 5);
    c.lineCap = 'butt';
    colors.forEach((color, k) => {
      if (!color) return;
      this.path(course, null, Math.floor((k * course.nodes) / colors.length), Math.ceil(((k + 1) * course.nodes) / colors.length));
      c.strokeStyle = color; c.lineWidth = width; c.stroke();
    });
    c.lineCap = 'round';
  }

  line(course, offsets, color, width) { this.path(course, offsets); this.context.strokeStyle = color; this.context.lineWidth = width * this.pixel; this.context.stroke(); }

  trail(trial, count, color, width) {
    const c = this.context;
    c.beginPath();
    for (let i = 0; i < Math.min(count, trial.x.length); i++) c.lineTo(trial.x[i], trial.y[i]);
    c.strokeStyle = color; c.lineWidth = width * this.pixel; c.stroke();
  }

  /** Point de loin, voiture à l'échelle (4,6 m sur 2 m) de près. */
  car(at, color, size) {
    const c = this.context, p = this.pixel;
    c.save();
    c.translate(at.x, at.y);
    c.globalAlpha = color === '#8b93a1' ? 0.7 : 1; c.fillStyle = color; c.strokeStyle = '#0b0b0b'; c.lineWidth = 1.5 * p;
    c.beginPath();
    if (4.6 / p > 2.4 * size) { c.rotate(at.heading); c.roundRect(-2.3, -1, 4.6, 2, 0.5); } else c.arc(0, 0, size * p, 0, 2 * Math.PI);
    c.fill(); c.stroke();
    c.restore();
  }

  cross(x, y, color, size = 6) {
    const c = this.context, s = size * this.pixel;
    for (const [style, width] of [['#0b0b0b', 5], [color, 2.5]]) {
      c.strokeStyle = style; c.lineWidth = width * this.pixel;
      c.beginPath(); c.moveTo(x - s, y - s); c.lineTo(x + s, y + s); c.moveTo(x - s, y + s); c.lineTo(x + s, y - s); c.stroke();
    }
  }

  /** Repère numéroté : un compte à côté d'une croix. */
  text(x, y, value) {
    const c = this.context, p = this.pixel;
    c.save(); c.translate(x, y); c.scale(p, -p); c.font = '600 13px "Segoe UI", system-ui, sans-serif'; c.lineWidth = 4; c.strokeStyle = '#0b0b0b'; c.fillStyle = '#efefef';
    c.strokeText(value, 11, 5); c.fillText(value, 11, 5); c.restore();
  }
}
