// Tableau de bord : ce qui est fait, en cours et à faire, et les commandes du calcul.
const $ = (id) => document.getElementById(id);
const make = (name, text, attributes = {}) => { const made = document.createElement(name); if (text !== undefined) made.textContent = text; for (const [key, value] of Object.entries(attributes)) made.setAttribute(key, value); return made; };
const NAMES = { current: ['✓', 'à jour'], skipped: ['✓', 'à jour'], done: ['✓', 'fait'], fallback: ['–', 'ancien pilote'], stale: ['○', 'à refaire'], paused: ['○', 'interrompu'], waiting: ['○', 'en attente'], running: ['▶', 'en cours'], failed: ['✕', 'échec'], missing: ['○', 'jamais fait'], impossible: ['–', 'impossible'] };
const PHASES = { status: 'Lecture des lignes du jeu', lines: 'Étape 1 sur 3 : première ligne de chaque couple', envelopes: 'Étape 2 sur 3 : limites de chaque voiture', limit: 'Étape 3 sur 3 : apprentissage à la limite', observe: 'Essai, sans toucher au jeu', done: 'Terminé', stopped: 'Arrêté' };

export const duration = (seconds) => { const m = Math.round(seconds / 60); return m < 1 ? "moins d'une minute" : m < 60 ? `${m} min` : `${Math.floor(m / 60)} h ${String(m % 60).padStart(2, '0')}`; };

export class Board {
  /** `open(id, live)` montre un apprentissage ; `changed()` après une commande. */
  constructor({ open, changed }) {
    Object.assign(this, { open, changed, chosen: null, tree: null, known: '' });
    $('tree').addEventListener('change', (event) => { this.tree = event.target.value; this.known = ''; this.show(this.data); });
    $('start').addEventListener('click', () => this.start());
    $('scan').addEventListener('click', () => this.send('start', { mode: 'status', couples: [], threads: 4 }));
    $('stop').addEventListener('click', () => this.stop());
    $('mode').addEventListener('change', () => this.controls());
    $('threads').addEventListener('input', () => this.controls());
    $('force').addEventListener('change', () => this.controls());
    $('all').addEventListener('click', () => { const rows = this.rows(); this.chosen = this.chosen.size === rows.length ? new Set() : new Set(rows.map((r) => r.key)); this.known = ''; this.show(this.data); });
  }

  async send(command, body) {
    $('refusal').textContent = '';
    try {
      const answer = await fetch(`api/${command}`, { method: 'POST', body: JSON.stringify(body) });
      const { error } = answer.ok ? await answer.json() : { error: await answer.text() };
      $('refusal').textContent = error ?? '';
    } catch (error) { $('refusal').textContent = error.message; }
    this.changed();
  }

  start() {
    const observe = $('mode').value === 'observe';
    this.send('start', { mode: observe ? 'observe' : 'recompute', couples: [...this.chosen], force: $('force').checked, threads: +$('threads').value, generations: 16 });
  }

  stop() {
    const again = this.campaign?.stopping;
    this.send('stop', { now: Boolean(again) });
  }

  /** L'avancement montré : celui qui tourne dans la copie choisie, sinon l'état des lignes du jeu. Un essai fini n'en dit rien. */
  pick(data) {
    const here = data.campaigns.filter((c) => c.tree === this.tree);
    return here.find((c) => c.alive) ?? here.find((c) => !c.observed) ?? null;
  }

  rows() {
    const { stages, vehicles, sessions } = this.data, campaign = this.campaign, observed = campaign?.alive && campaign.observed;
    const base = this.data.campaigns.find((c) => c.tree === this.tree && !c.observed);
    return stages.flatMap((stage) => vehicles.map((vehicle) => {
      const match = (c) => c.stage === stage.id && c.vehicle === vehicle.id, known = campaign?.couples.find(match) ?? null, own = known?.asked ? known : null, before = base?.couples.find(match) ?? null;
      const found = sessions.filter((s) => s.tree === this.tree && match(s)), session = found.find((s) => s.live) ?? found.find((s) => s.observed === Boolean(observed)) ?? found[0] ?? null;
      return { key: `${stage.id}/${vehicle.id}`, stage, vehicle, own, couple: own ?? before, session, live: Boolean(session?.live) };
    }));
  }

  /** Part faite d'un couple, de 0 à 1. */
  share(row) {
    if (row.session?.now) return row.session.now.fraction;
    return ['done', 'current', 'fallback', 'skipped', 'failed'].includes(row.own?.limit) ? 1 : 0;
  }

  /** Temps restant : vitesse mesurée depuis le début de l'étape longue, ramenée à la longueur des circuits. Nul avant d'avoir de quoi mesurer. */
  remaining(rows, now) {
    const campaign = this.campaign, km = (row) => row.own.km || 5, asked = rows.filter((r) => r.own && r.own.limit !== 'impossible');
    if (!campaign?.alive || !['limit', 'observe'].includes(campaign.phase) || !campaign.phaseStarted) return null;
    let done = 0, left = 0;
    for (const row of asked) {
      if (row.own.limit === 'skipped') continue;
      const share = this.share(row), from = row.session?.now?.startFraction ?? 0;
      done += km(row) * Math.max(0, share - (row.own.limit === 'running' ? from : 0));
      left += km(row) * (1 - share);
    }
    const elapsed = now - campaign.phaseStarted;
    return elapsed > 60 && done > 0.15 ? (elapsed * left) / done : null;
  }

  show(data) {
    if (!data) return;
    this.data = data;
    const trees = [...new Set([data.root, ...data.campaigns.map((c) => c.tree), ...data.sessions.map((s) => s.tree)])];
    this.tree ??= data.campaigns.find((c) => c.alive)?.tree ?? data.sessions.find((s) => s.live)?.tree ?? data.root;
    this.campaign = this.pick(data);
    const rows = this.rows();
    this.chosen ??= new Set(rows.filter((r) => ['stale', 'paused', 'missing', 'failed'].includes(r.couple?.limit) || ['stale', 'missing'].includes(r.couple?.lines)).map((r) => r.key));
    const known = JSON.stringify([this.tree, this.campaign, data.preparing, rows.map((r) => [r.session, r.couple]), [...this.chosen]]);
    if (known !== this.known) {
      this.known = known;
      $('tree').replaceChildren(...trees.map((tree) => make('option', tree === data.root ? `${tree} (ici)` : tree, { value: tree })));
      $('tree').value = this.tree;
      this.table(rows);
    }
    this.head(rows, data.time);
    this.controls();
  }

  head(rows, now) {
    const { campaign, data } = this, running = rows.filter((r) => r.live || r.own?.limit === 'running' || r.own?.lines === 'running'), asked = rows.filter((r) => r.own && r.own.limit !== 'impossible');
    const old = !campaign?.alive && running.length > 0;
    $('state').textContent = data.preparing ?? (campaign?.alive ? (campaign.stopping ? 'Arrêt demandé, fin de la génération en cours…' : PHASES[campaign.phase]) : old ? 'Calcul en route, lancé avec un outil plus ancien' : campaign ? `${campaign.phase === 'done' ? 'Dernier calcul terminé' : campaign.phase === 'status' ? 'Aucun calcul en route' : 'Dernier calcul arrêté avant la fin'}` : 'Aucun calcul en route');
    $('state').className = data.preparing?.startsWith('Échec') ? 'bad' : campaign?.alive || old ? 'on' : '';
    const active = Boolean(campaign?.alive) && campaign.phase !== 'status', total = asked.length, share = total ? asked.reduce((sum, r) => sum + this.share(r), 0) / total : 0;
    $('overall').hidden = !active;
    if (active) {
      const left = this.remaining(rows, now), finished = asked.filter((r) => this.share(r) === 1).length;
      $('overall-bar').style.setProperty('--w', `${(100 * share).toFixed(1)}%`);
      $('overall-text').textContent = `${finished} couple${finished > 1 ? 's' : ''} sur ${total} · ${Math.floor(100 * share)} %`;
      $('overall-time').textContent = `depuis ${duration(now - campaign.started)}${left === null ? ' · temps restant : mesure en cours' : ` · reste environ ${duration(left)}`}`;
    }
  }

  table(rows) {
    const body = [];
    for (const row of rows) {
      if (row.vehicle === this.data.vehicles[0]) body.push(Object.assign(make('tr'), { className: 'stage' }));
      if (row.vehicle === this.data.vehicles[0]) body.at(-1).append(make('th', row.stage.name, { colspan: 3 }));
      const line = make('tr', undefined, row.session ? {} : { class: 'empty' }), pick = make('td'), box = make('input', undefined, { type: 'checkbox', 'aria-label': `${row.stage.name}, ${row.vehicle.name}` });
      box.checked = this.chosen.has(row.key);
      box.addEventListener('change', () => { if (box.checked) this.chosen.add(row.key); else this.chosen.delete(row.key); this.controls(); });
      pick.append(box);
      const active = row.own?.lines === 'running' ? 'lines' : 'limit', old = row.live && !row.own, value = old ? 'running' : row.couple?.[active], [icon, text] = NAMES[value] ?? ['', row.session ? 'déjà calculé' : 'non lu'];
      const status = make('td', undefined, { class: `status ${value ?? ''}` }), now = row.session?.now;
      status.append(make('span', icon, { class: 'icon' }), now ? (now.generations ? `${now.activity.split(',')[0]} ${Math.min(now.generation + 1, now.generations)}/${now.generations}` : now.activity) : active === 'lines' ? 'première ligne' : text);
      if (row.couple?.lap && !now) status.append(make('small', ` ${row.couple.lap.toFixed(2).replace('.', ',')} s`));
      if (row.couple?.detail) status.title = value === 'fallback' ? `Aucune ligne à la limite valide, l'ancien pilote conduit : ${row.couple.detail}` : row.couple.detail;
      if (now) status.append(make('i', undefined, { class: 'bar', style: `--w:${(100 * now.fraction).toFixed(1)}%` }));
      const name = make('td'), open = make('button', row.vehicle.name, { title: row.session ? 'Voir cet apprentissage' : 'Aucun apprentissage gardé' });
      open.disabled = !row.session;
      name.append(open);
      line.append(pick, name, status);
      if (row.session) { line.dataset.session = row.session.id; name.addEventListener('click', () => this.open(row.session.id, row.live)); status.addEventListener('click', () => this.open(row.session.id, row.live)); }
      body.push(line);
    }
    $('couples').replaceChildren(...body);
    const running = rows.find((r) => r.live)?.session.id;
    if (running && running !== this.seen) $('couples').querySelector(`[data-session="${CSS.escape(running)}"]`)?.scrollIntoView({ block: 'nearest' });
    this.seen = running;
    this.mark(this.shown);
  }

  mark(id) { this.shown = id; for (const line of $('couples').children) line.classList.toggle('on', Boolean(id) && line.dataset.session === id); }

  controls() {
    const { data, campaign } = this, here = this.tree === data?.root, busy = Boolean(data?.preparing && !data.preparing.startsWith('Échec')) || data?.campaigns.some((c) => c.alive && c.tree === data.root), observe = $('mode').value === 'observe';
    $('threads').max = data?.processors ?? 8;
    if (!$('threads').dataset.set && data) { $('threads').value = Math.max(1, Math.round(data.processors * 0.75)); $('threads').dataset.set = '1'; }
    $('threads-text').textContent = `${$('threads').value} sur ${$('threads').max}`;
    $('force-line').hidden = observe;
    $('commands').hidden = !here;
    $('elsewhere').hidden = here;
    $('start').disabled = busy || !this.chosen?.size;
    $('scan').disabled = busy;
    $('start').textContent = `Lancer (${this.chosen?.size ?? 0})`;
    $('stop').hidden = !(here && campaign?.alive);
    $('stop').textContent = campaign?.stopping ? 'Arrêter tout de suite' : 'Arrêter';
    $('note').textContent = observe ? "L'IA apprend de zéro dans un dossier à part, en version courte. Le jeu ne change pas." : $('force').checked ? 'Tout est recalculé, même ce qui est à jour. Compter plusieurs heures.' : 'Les lignes du jeu sont remplacées ; ce qui est à jour est sauté. Un calcul arrêté reprend où il en était.';
  }
}
