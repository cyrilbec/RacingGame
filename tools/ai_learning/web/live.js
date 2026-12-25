// Les voitures du calcul en cours. Il avance par à-coups, bien plus vite que le temps réel : on glisse d'une position lue à la suivante le long du circuit.
export class Live {
  constructor() { this.cars = []; this.now = null; }

  reset() { this.cars = []; this.now = null; }

  /** Place de la voiture sur le circuit : nœud (à fraction) et écart à l'axe. */
  locate(course, x, y) {
    let best = 0, distance = Infinity;
    for (let i = 0; i < course.nodes; i++) { const d = (course.x[i] - x) ** 2 + (course.y[i] - y) ** 2; if (d < distance) { distance = d; best = i; } }
    const dx = x - course.x[best], dy = y - course.y[best], rx = course.rightX[best], ry = course.rightY[best];
    return { node: best + (dx * -ry + dy * rx) / course.spacingMeters, side: dx * rx + dy * ry };
  }

  read(course, live, time) {
    const fresh = !this.now || this.now.activity !== live.activity || this.now.cars.length !== live.cars.length;
    this.now = live;
    this.cars = live.cars.map((car, i) => {
      if (car.x === undefined) return null;
      const place = this.locate(course, car.x / 100, car.y / 100), last = fresh ? null : this.cars[i];
      let total = car.lap * course.nodes + place.node;
      const from = last ? this.between(last, time) : { total, side: place.side };
      if (total < from.total - course.nodes / 2) total += course.nodes;
      return { from, to: { total, side: place.side }, start: time, state: car.state };
    });
  }

  between(car, time) {
    const t = Math.min((time - car.start) / 600, 1);
    return { total: car.from.total + (car.to.total - car.from.total) * t, side: car.from.side + (car.to.side - car.from.side) * t };
  }

  place(course, i, time) {
    const car = this.cars[i];
    if (!car) return null;
    const { total, side } = this.between(car, time), node = ((total % course.nodes) + course.nodes) % course.nodes, a = Math.floor(node), b = (a + 1) % course.nodes, t = node - a;
    const mix = (values) => values[a] + (values[b] - values[a]) * t;
    return { x: mix(course.x) + mix(course.rightX) * side, y: mix(course.y) + mix(course.rightY) * side, heading: Math.atan2(course.y[b] - course.y[a], course.x[b] - course.x[a]) };
  }
}
