#!/usr/bin/env python3
"""Inventaire des contrôles de l'ancienne suite (plan 126, prompt 01).

Relançable : python -I docs/plans/126-refonte-tests-unitaires/inventaire.py
Lit src/RacingGame.Physics.Headless/Registres/*Checks.cs et controles-avant.txt, écrit inventaire.tsv.
Le classement suit contrat-classement.md ; les cas tranchés à la lecture sont dans TRANCHES.
"""
import re
import sys
import pathlib
from collections import defaultdict

PLAN = pathlib.Path(__file__).resolve().parent
ROOT = PLAN.parents[2]
SRC = ROOT / 'src'
HEAD = SRC / 'RacingGame.Physics.Headless'
REG = HEAD / 'Registres'

# ---------------------------------------------------------------- lecture C#


def skip_string(t, i):
    """t[i] ouvre un littéral ; retourne l'indice après le littéral."""
    interp = False
    verbatim = False
    j = i
    while t[j] in '$@':
        interp |= t[j] == '$'
        verbatim |= t[j] == '@'
        j += 1
    assert t[j] == '"'
    j += 1
    while j < len(t):
        ch = t[j]
        if ch == '\\' and not verbatim:
            j += 2
            continue
        if ch == '"':
            if verbatim and t[j + 1:j + 2] == '"':
                j += 2
                continue
            return j + 1
        if interp and ch == '{':
            if t[j + 1:j + 2] == '{':
                j += 2
                continue
            j = skip_hole(t, j)
            continue
        j += 1
    raise ValueError('littéral non fermé')


def skip_hole(t, i):
    """t[i] == '{' d'un trou d'interpolation ; retourne l'indice après '}'."""
    depth = 0
    j = i
    while j < len(t):
        ch = t[j]
        k = skip_code_atom(t, j)
        if k != j:
            j = k
            continue
        if ch == '{':
            depth += 1
        elif ch == '}':
            depth -= 1
            if depth == 0:
                return j + 1
        j += 1
    raise ValueError('trou non fermé')


def skip_code_atom(t, j):
    """Saute commentaire, chaîne ou caractère à l'indice j ; retourne le nouvel indice ou j."""
    ch = t[j]
    if ch == '/' and t[j + 1:j + 2] == '/':
        k = t.find('\n', j)
        return len(t) if k < 0 else k
    if ch == '/' and t[j + 1:j + 2] == '*':
        k = t.find('*/', j + 2)
        return len(t) if k < 0 else k + 2
    if ch == '"':
        return skip_string(t, j)
    if ch in '$@' and (t[j + 1:j + 2] == '"' or (t[j + 1:j + 2] in '$@' and t[j + 2:j + 3] == '"')):
        return skip_string(t, j)
    if ch == "'":
        if t[j + 1:j + 2] == '\\':
            k = t.find("'", j + 3)
            return k + 1
        if t[j + 2:j + 3] == "'":
            return j + 3
    return j


def match_close(t, i, open_ch, close_ch):
    """t[i] == open_ch ; retourne l'indice du fermant correspondant."""
    depth = 0
    j = i
    while j < len(t):
        k = skip_code_atom(t, j)
        if k != j:
            j = k
            continue
        ch = t[j]
        if ch == open_ch:
            depth += 1
        elif ch == close_ch:
            depth -= 1
            if depth == 0:
                return j
        j += 1
    raise ValueError('fermant introuvable')


def first_arg(t, i):
    """i : indice après '(' ; retourne (premier argument, reste jusqu'au ')' final)."""
    end = match_close(t, i - 1, '(', ')')
    depth = 0
    j = i
    while j < end:
        k = skip_code_atom(t, j)
        if k != j:
            j = k
            continue
        ch = t[j]
        if ch in '([{':
            depth += 1
        elif ch in ')]}':
            depth -= 1
        elif ch == ',' and depth == 0:
            return t[i:j].strip(), t[j + 1:end]
        j += 1
    return t[i:end].strip(), ''


def strip_comments(t):
    out = []
    j = 0
    while j < len(t):
        k = skip_code_atom(t, j)
        if k != j:
            seg = t[j:k]
            out.append(' ' if seg.startswith('/') else seg)
            j = k
        else:
            out.append(t[j])
            j += 1
    return ''.join(out)


def model_regex(raw):
    """Regex complète d'un modèle de libellé (littéral ou interpolé) et son préfixe/longueur littérale."""
    s = raw.strip()
    interp = s.startswith('$')
    verbatim = '@' in s[:3]
    q = s.index('"')
    body = s[q + 1:s.rindex('"')]
    out = []
    lit = 0
    dynamic = False
    j = 0
    while j < len(body):
        ch = body[j]
        if ch == '\\' and not verbatim:
            nxt = body[j + 1]
            ch2 = {'n': '\n', 't': '\t'}.get(nxt, nxt)
            out.append(re.escape(ch2))
            lit += 1
            j += 2
        elif interp and ch == '{':
            if body[j + 1:j + 2] == '{':
                out.append(re.escape('{'))
                lit += 1
                j += 2
            else:
                k = skip_hole(body, j)
                out.append('.*')
                dynamic = True
                j = k
        elif interp and ch == '}' and body[j + 1:j + 2] == '}':
            out.append(re.escape('}'))
            lit += 1
            j += 2
        else:
            out.append(re.escape(ch))
            lit += 1
            j += 1
    return re.compile('^' + ''.join(out) + '$', re.S), lit, dynamic


# ---------------------------------------------------------------- index du projet Headless

DECL_CLASS = re.compile(r'(?m)^\s*(?:(?:public|internal|private|static|sealed|partial|abstract|unsafe)\s+)*(?:class|record|struct)\s+(\w+)')
DECL_METHOD = re.compile(
    r'(?m)^[ \t]*(?:\[[^\]\n]*\][ \t]*\n[ \t]*)*(?:(?:public|internal|private|protected|static|async|unsafe|override|virtual|sealed|extern|partial|new)\s+)+'
    r'[^\n=;(){}]*?\b(\w+)\s*(?:<[^>\n]*>)?\s*\(')


class Index:
    def __init__(self):
        self.files = {}
        self.class_files = defaultdict(list)
        self.methods = defaultdict(lambda: defaultdict(list))  # classe -> nom -> corps
        self.class_text = defaultdict(str)
        for f in sorted(HEAD.rglob('*.cs')):
            if 'obj' in f.parts or 'bin' in f.parts:
                continue
            t = strip_comments(f.read_text(encoding='utf-8-sig'))
            self.files[f] = t
            for m in DECL_CLASS.finditer(t):
                self.class_files[m.group(1)].append(f)
        for name, files in self.class_files.items():
            for f in set(files):
                t = self.files[f]
                for m in re.finditer(r'(?m)^\s*(?:(?:public|internal|private|static|sealed|partial|abstract|unsafe)\s+)*(?:class|record|struct)\s+%s\b' % re.escape(name), t):
                    ob = t.find('{', m.end())
                    sc = t.find(';', m.end())
                    if ob < 0 or (0 <= sc < ob):
                        continue
                    cb = match_close(t, ob, '{', '}')
                    ctext = t[ob:cb]
                    self.class_text[name] += ctext
                    self._methods(name, ctext)

    def _methods(self, cls, ctext):
        for m in DECL_METHOD.finditer(ctext):
            name = m.group(1)
            if name in ('if', 'while', 'for', 'foreach', 'switch', 'using', 'lock', 'return', 'new'):
                continue
            try:
                pe = match_close(ctext, m.end() - 1, '(', ')')
            except ValueError:
                continue
            k = pe + 1
            while k < len(ctext) and ctext[k] in ' \t\r\n':
                k += 1
            while ctext.startswith('where', k):
                k = ctext.find('\n', k)
                while ctext[k] in ' \t\r\n':
                    k += 1
            if ctext.startswith('=>', k):
                e = k
                depth = 0
                while e < len(ctext):
                    a = skip_code_atom(ctext, e)
                    if a != e:
                        e = a
                        continue
                    if ctext[e] in '([{':
                        depth += 1
                    elif ctext[e] in ')]}':
                        depth -= 1
                    elif ctext[e] == ';' and depth <= 0:
                        break
                    e += 1
                self.methods[cls][name].append(ctext[m.start():e])
            elif ctext.startswith('{', k):
                self.methods[cls][name].append(ctext[m.start():match_close(ctext, k, '{', '}') + 1])


INDEX = Index()

# ---------------------------------------------------------------- types par assemblage

ASSEMBLAGES = ['Physics', 'Session', 'AI', 'ForceFeedback', 'Controls', 'Audio', 'Frontend', 'Host']
# Niveau de dépendance (le plus haut = le plus dépendant) ; Controls, Audio et Frontend : même palier.
NIVEAU = {'Physics': 0, 'Session': 1, 'AI': 2, 'ForceFeedback': 2, 'Controls': 3, 'Audio': 3, 'Frontend': 3, 'Host': 4}
PROJET_VERS_ASSEMBLAGE = {
    'RacingGame.Physics': 'Physics', 'RacingGame.Session': 'Session', 'RacingGame.AI': 'AI',
    'RacingGame.ForceFeedback': 'ForceFeedback', 'RacingGame.Controls': 'Controls',
    'RacingGame.Controls.DirectInput': 'Controls', 'RacingGame.Audio': 'Audio', 'RacingGame.Audio.Fmod': 'Audio',
    'RacingGame.Frontend': 'Frontend', 'RacingGame.Host': 'Host', 'RacingGame.Host.Contract': 'Host',
    'RacingGame.Host.Contract.Launcher': 'Host', 'RacingGame.Composition': 'Host',
}
TYPE_DECL = re.compile(r'(?m)^\s*(?:(?:public|internal|static|sealed|partial|abstract|readonly|unsafe|file)\s+)*(?:class|record|struct|enum|interface|delegate)\s+(?:struct\s+)?(\w+)')
TYPES = defaultdict(set)  # nom de type -> assemblages
HARNESS_TYPES = set()
for proj in sorted(SRC.glob('RacingGame.*')):
    if not proj.is_dir():
        continue
    for f in proj.rglob('*.cs'):
        if 'obj' in f.parts or 'bin' in f.parts:
            continue
        txt = f.read_text(encoding='utf-8-sig')
        names = TYPE_DECL.findall(txt)
        if proj.name == 'RacingGame.Harness':
            HARNESS_TYPES.update(names)
        elif proj.name in PROJET_VERS_ASSEMBLAGE:
            for n in names:
                TYPES[n].add(PROJET_VERS_ASSEMBLAGE[proj.name])
HARNESS_TYPES.discard('HarnessLoader')
# un nom déclaré aussi dans Headless n'est pas un type d'assemblage
for n in list(INDEX.class_files):
    TYPES.pop(n, None)

# ---------------------------------------------------------------- marqueurs « reste »

MARQUEURS = [
    ('simulation', r'\bLoadStage\b|\bc\.Sebring\b|\bSebringStage\b|\bSebring\(\)|\bStageSetup\.Load|\bStageLoader\b'),
    ('simulation', r'\bLapDriver\b|\bScriptedDriver\b|\bRollingStart\b|\bReplayLapRecorder\b|\.rgreplay|replays/|"replays"'),
    ('bout-en-bout', r'\bProcess\.Start\b|\bProcessStartInfo\b|\bNamedPipe\w*'),
    ('build', r'dotnet build'),
    ('banc', r'\bStopwatch\b(?!\.Frequency)|Thread\.Sleep|Task\.Delay|\bSpinWait\b|HeadlessEnvironment\.Until|\bRealtimePhysicsLoop\b'),
    ('natif', r'RacingGame\.Host\.Native|\bExports\b|\bNativeHost\b|\brg_host_'),
    ('bout-en-bout', r'\bHoteReferenceScenarios\b|\bReferenceClientScenarios\b'),
]
MARQ = [(c, re.compile(p)) for c, p in MARQUEURS]
CALL_Q = re.compile(r'\b([A-Z]\w*)\.([A-Z]\w*)\b')
CALL_U = re.compile(r'\b([A-Z]\w*)\s*[<(]')


def closure(cls, name, text_extra='', same_class=False):
    """Texte de la méthode appelée et de ses aides transitives du projet Headless."""
    seen = set()
    out = [text_extra]
    stack = [(cls, name, 0)]
    while stack:
        c, n, d = stack.pop()
        if (c, n) in seen or d > 6:
            continue
        seen.add((c, n))
        for body in INDEX.methods.get(c, {}).get(n, []):
            out.append(body)
            for mq in CALL_Q.finditer(body):
                if mq.group(1) in INDEX.class_files and (not same_class or mq.group(1) == c):
                    stack.append((mq.group(1), mq.group(2), d + 1))
            for mu in CALL_U.finditer(body):
                if mu.group(1) in INDEX.methods.get(c, {}):
                    stack.append((c, mu.group(1), d + 1))
    return '\n'.join(out), seen


LOOP_FOR = re.compile(r'\bfor\s*\(([^;]*);([^;]*);')
LOOP_WHILE = re.compile(r'\bwhile\s*\(')
HZ_NAMES = {'hz', 'Hz', '_hz', 'Frequency', 'FrequencyHz', 'frequency', 'rate', 'Rate', 'HzDefault'}
STEP_CALL = re.compile(r'\b(Step|Tick|StepLight|Advance\w*)\s*\(')
REF_HZ = 400  # fréquence temps réel par défaut (AGENTS.md)


def evaluate(expr, defs, depth=0):
    """Évalue une borne de boucle ; hz = 400 ; retourne None si une inconnue subsiste."""
    e = expr.strip().rstrip(')')
    e = re.sub(r'\b(int|float|double|long)\b\s*\)', ')', e)
    e = re.sub(r'\((int|float|double|long)\)', '', e)
    e = re.sub(r'Math[F]?\.(Ceiling|Round|Floor|Max|Min|Truncate)', lambda m: {'Ceiling': 'ceil', 'Round': 'round', 'Floor': 'floor', 'Max': 'max', 'Min': 'min', 'Truncate': 'int'}[m.group(1)], e)
    e = re.sub(r'(?<=[\d\.])[fFdDlLuU]\b', '', e)
    e = e.replace('_', '')
    def sym(m):
        name = m.group(0)
        if name in ('ceil', 'round', 'floor', 'max', 'min', 'int', 'abs'):
            return name
        last = name.split('.')[-1]
        if last in HZ_NAMES:
            return str(REF_HZ)
        if last == 'Dt':
            return str(1.0 / REF_HZ)
        if depth < 3 and last in defs:
            vals = [evaluate(d, defs, depth + 1) for d in defs[last]]
            vals = [v for v in vals if v is not None]
            if vals:
                return repr(max(vals))
        return '@'
    e = re.sub(r'[A-Za-z_][\w\.]*', sym, e)
    if '@' in e or not re.fullmatch(r'[\d\.\s\*\+\-/\(\),a-z]*', e):
        return None
    try:
        import math
        return float(eval(e, {'__builtins__': {}}, {'ceil': math.ceil, 'round': round, 'floor': math.floor, 'max': max, 'min': min, 'int': int, 'abs': abs}))
    except Exception:
        return None


DEF = re.compile(r'\b(?:const\s+|static\s+readonly\s+|readonly\s+|static\s+|private\s+|internal\s+|public\s+)*(?:int|long|float|double|var)\s+(\w+)\s*=\s*([^;,]+?)\s*[;,]')
DEF2 = re.compile(r'\bconst\s+\w+\s+(\w+)\s*=\s*([^;]+);')


def definitions(text):
    defs = defaultdict(list)
    for m in list(DEF.finditer(text)) + list(DEF2.finditer(text)):
        defs[m.group(1)].append(m.group(2))
    return defs


SIG = re.compile(r'\b(\w+)\s*\(([^()]*\b(?:int|float|double|long)\s+\w+[^()]*)\)\s*(?:=>|\{|where)')


def split_args(s):
    out, depth, cur, j = [], 0, '', 0
    while j < len(s):
        k = skip_code_atom(s, j)
        if k != j:
            cur += s[j:k]
            j = k
            continue
        ch = s[j]
        if ch in '([{<' and ch != '<':
            depth += 1
        elif ch in ')]}':
            depth -= 1
        if ch == ',' and depth == 0:
            out.append(cur.strip())
            cur = ''
        else:
            cur += ch
        j += 1
    if cur.strip():
        out.append(cur.strip())
    return out


def param_defs(text, defs):
    """Ajoute aux définitions les arguments littéraux passés aux paramètres numériques des méthodes du texte."""
    for m in SIG.finditer(text):
        name = m.group(1)
        if name in ('if', 'for', 'while', 'foreach', 'switch'):
            continue
        params = split_args(m.group(2))
        for idx, prm in enumerate(params):
            pm = re.match(r'(?:in\s+|ref\s+)?(?:int|float|double|long)\s+(\w+)\s*(?:=\s*(.+))?$', prm)
            if not pm:
                continue
            if pm.group(2):
                defs[pm.group(1)].append(pm.group(2))
            for cm in re.finditer(r'(?<![\w])%s\s*\(' % re.escape(name), text):
                try:
                    end = match_close(text, cm.end() - 1, '(', ')')
                except ValueError:
                    continue
                args = split_args(text[cm.end():end])
                if idx < len(args) and not re.match(r'\w+:', args[idx]):
                    defs[pm.group(1)].append(args[idx])


def boucles(text, extra=''):
    """(plus grande borne évaluée d'une boucle de pas, bornes non évaluées)."""
    defs = definitions(text + '\n' + extra)
    param_defs(text, defs)
    big = 0
    unknown = []
    for m in LOOP_FOR.finditer(text):
        window = text[m.end():m.end() + 1500]
        if not STEP_CALL.search(window):
            continue
        cond = m.group(2)
        cm = re.search(r'(<=|<|!=)\s*(.+)$', cond.split('&&')[0])
        if not cm:
            unknown.append(cond.strip())
            continue
        v = evaluate(cm.group(2), defs)
        if v is None:
            # borne combinée : prendre l'autre membre si évaluable
            unknown.append(cond.strip())
        else:
            big = max(big, v)
    for m in LOOP_WHILE.finditer(text):
        window = text[m.end():m.end() + 1500]
        if not STEP_CALL.search(window):
            continue
        end = match_close(text, m.end() - 1, '(', ')')
        cond = text[m.end():end]
        cm = re.search(r'(<=|<)\s*([^&|]+)', cond)
        v = evaluate(cm.group(2), defs) if cm else None
        if v is None:
            unknown.append('while ' + cond.strip())
        else:
            big = max(big, v)
    return big, unknown


# ---------------------------------------------------------------- sites

class Site:
    pass


DELEGUES = [
    ('ImpactAudioChecks.cs', 'PhysiqueModeleScenarios.cs', 'PhysiqueModeleScenarios'),
    ('ImpactAudioChecks.cs', 'ParcCouvertureScenarios.cs', 'ParcCouverture'),
    ('ImpactAudioChecks.cs', 'ParcIndyCar.cs', 'ParcIndyCar'),
    ('RubberSurfaceChecks.cs', 'PowertrainBench.cs', 'PowertrainBench'),
]


def parse_sites():
    sites = []
    for f in sorted(REG.glob('*Checks.cs')):
        t = f.read_text(encoding='utf-8-sig')
        clean = strip_comments(t)
        for m in re.finditer(r'\bc\.Run\(', clean):
            model, rest = first_arg(clean, m.end())
            s = Site()
            s.registre = f.name
            s.modele = re.sub(r'\s+', ' ', model)
            s.corps = rest
            s.ligne = clean.count('\n', 0, m.start()) + 1
            # contexte : lignes précédentes du registre (foreach, if) pour les boucles
            s.contexte = clean[max(0, m.start() - 400):m.start()]
            s.host = None
            s.delegue = ''
            s.texte_registre = clean
            sites.append(s)
    # Enregistrements délégués : X.Register(c.Run, ...) dans un registre, puis run(...) dans la classe X.
    for registre, fichier, classe in DELEGUES:
        t = (HEAD / fichier).read_text(encoding='utf-8-sig')
        clean = strip_comments(t)
        reg = re.search(r'\bstatic void Register\(', clean)
        ob = clean.index('{', match_close(clean, reg.end() - 1, '(', ')'))
        cb = match_close(clean, ob, '{', '}')
        for m in re.finditer(r'\brun\(', clean[ob:cb]):
            model, rest = first_arg(clean, ob + m.end())
            s = Site()
            s.registre = registre
            s.modele = re.sub(r'\s+', ' ', model)
            s.corps = rest
            s.ligne = 0
            s.contexte = ''
            s.host = classe
            s.texte_registre = clean
            s.delegue = '%s.Register (%s)' % (classe, fichier)
            sites.append(s)
    return sites


def resolve_class(s):
    """Appels (classe, méthode) du corps, dans l'ordre ; les appels non qualifiés visent la classe d'enregistrement."""
    body = s.corps
    cands = []
    for mq in CALL_Q.finditer(body):
        if mq.group(1) in INDEX.class_files:
            cands.append((mq.group(1), mq.group(2)))
    for mn in re.finditer(r'\bnew\s+(\w+)\b', body):
        if mn.group(1) in INDEX.class_files:
            cands.append((mn.group(1), None))
    for ma in re.finditer(r'(?<![\w\.])([a-z]\w*)\(\)\.([A-Z]\w*)', body):
        rt = re.search(r'\b([A-Z]\w*)\s+%s\(\)\s*=>' % re.escape(ma.group(1)), s.texte_registre)
        if rt and rt.group(1) in INDEX.class_files:
            cands.append((rt.group(1), ma.group(2)))
    host = s.host or pathlib.Path(s.registre).stem
    for mu in re.finditer(r'(?<![\w\.])([A-Z]\w*)\b', body):
        if mu.group(1) in INDEX.methods.get(host, {}) and mu.group(1) != 'Register':
            cands.append((host, mu.group(1)))
    return cands


def main():
    labels = [l.rstrip('\n') for l in (PLAN / 'controles-avant.txt').read_text(encoding='utf-8').splitlines() if l.strip()]
    labels_txt = [l[len('LIST  '):] if l.startswith('LIST  ') else l for l in labels]
    sites = parse_sites()
    regs = []
    for s in sites:
        s.rx, s.lit, s.dyn = model_regex(s.modele)
    # Rapprochement : chaque libellé va au site le plus spécifique (littéral exact, puis préfixe le plus long).
    for s in sites:
        s.labels = 0
    sans = []
    for lab in labels_txt:
        cands = [s for s in sites if s.rx.match(lab)]
        if not cands:
            sans.append(lab)
            continue
        cands.sort(key=lambda s: (s.dyn, -s.lit))
        cands[0].labels += 1
    if sans:
        print('libellés sans site :', len(sans), file=sys.stderr)
        for l in sans[:10]:
            print('   ', l, file=sys.stderr)
    for s in sites:
        classify(s)
    apply_tranches(sites)
    assign_lots(sites)
    write_tsv(sites, len(labels_txt))
    return sites


ARCH_CLASSES = re.compile(r'^(ArchitectureScenarios|Frontiere\w*Scenarios|ContratHote\w*Scenarios|HoteCalculeScenarios|WallGroundScenarios|FrontiereDoublonsScenarios)$')
SESSION = re.compile(r'\.Step\(|new VehicleSimulator|\bGameHost\b|\.Tick\(|FrameViewBuilder|PhysicsSession')
LECTURE_SOURCES = re.compile(r'ClientReader|IClientReader|System\.Reflection|GetFields\(|GetProperties\(|GetMethods\(|GetCustomAttributes|\.Assembly\b|File\.(ReadAll|Read|Open|Exists)|Directory\.(Enumerate|GetFiles|GetDirectories|Exists)|EnumerateFiles|\bAssembly\b|GetTypes\(|GetReferencedAssemblies|\.csproj|\.json"|\.cs"|\.h"|\.gd"|\.tscn|\.uproject|SourceTree|RepositoryRoot|RepoRoot|SourceFiles|ReadSource|ProjectGraph')

# Cas tranchés à la lecture : (registre, début du modèle) -> (categorie, cible, note)
TRANCHES = {}


def constants_of(cls):
    """Constantes de niveau classe (const, static readonly) d'une classe du projet."""
    txt = INDEX.class_text.get(cls, '')
    return '\n'.join(m.group(0) for m in re.finditer(r'\b(?:const|static readonly)\s+[^;\n]*;', txt))


def classify(s):
    cands = resolve_class(s)
    pref = [c for c, _ in cands if re.search(r'(Scenarios|Checks)$', c)]
    s.classe = pref[0] if pref else (cands[0][0] if cands else '(corps en ligne)')
    text = s.corps
    cl_text = text
    asm_text = text
    seen = set()
    for c, n in cands:
        if n is None:
            continue
        ctext, sn = closure(c, n)
        cl_text += '\n' + ctext
        seen |= sn
        asm_text += '\n' + closure(c, n, same_class=True)[0]
    s.closure = cl_text
    s.cl_methods = seen
    s.harness = 'oui' if any(re.search(r'\b%s\b' % re.escape(t), cl_text) for t in HARNESS_TYPES) else 'non'
    reste = None
    blank = blank_strings(cl_text)
    for cible, rx in MARQ:
        mm = rx.search(blank if cible == 'natif' and 'Native' in rx.pattern else cl_text)
        if mm:
            reste = (cible, 'marqueur ' + mm.group(0).strip())
            break
    big, unknown = boucles(cl_text, ''.join(INDEX.class_text.get(c, '')[:0] for c, _ in cands) + '\n'.join(constants_of(c) for c in {c for c, _ in cands}))
    s.big = big
    s.unknown_loops = unknown
    s.lot = ''
    s.test = ''
    s.note = ''
    is_arch_class = bool(ARCH_CLASSES.match(s.classe))
    reads = bool(LECTURE_SOURCES.search(cl_text))
    if reste:
        s.categorie, s.cible, s.note = 'reste', reste[0], reste[1]
        s.statut = 'reste'
        return
    if big > 2000:
        s.categorie, s.cible, s.note = 'reste', 'simulation', 'boucle de pas de %g' % big
        s.statut = 'reste'
        return
    s.reads = reads
    s.sim = bool(SESSION.search(cl_text))
    if is_arch_class and reads:
        s.categorie = 'architecture'
        s.cible = 'test:lit des fichiers autres que du C# compilé du projet'
        if s.sim:
            s.note = 'mixte : lit des fichiers et exécute une session (à trancher)'
        s.statut = 'a-porter'
        return
    # unitaire : assemblage le plus haut dans l'ordre de dépendance parmi ceux dont le corps utilise un type
    used = set()
    tokens = set(re.findall(r'\b[A-Z]\w*\b', asm_text))
    for tk in tokens:
        for a in TYPES.get(tk, ()):
            used.add(a)
    s.categorie = 'unitaire'
    s.statut = 'a-porter'
    if not used:
        s.cible = 'Physics'
        s.note = 'aucun type d’assemblage reconnu ; Physics par défaut'
    else:
        top = max(NIVEAU[a] for a in used)
        tier = [a for a in ASSEMBLAGES if a in used and NIVEAU[a] == top]
        s.cible = tier[-1]
        if len(tier) > 1:
            s.note = 'palier commun ' + '+'.join(tier) + ' : %s retenu (dernier de l’ordre du contrat)' % tier[-1]
    s.used = used


def blank_strings(t):
    out = []
    j = 0
    while j < len(t):
        k = skip_code_atom(t, j)
        if k != j and t[j] in '"$@':
            out.append('""')
            j = k
        elif k != j:
            out.append(t[j:k])
            j = k
        else:
            out.append(t[j])
            j += 1
    return ''.join(out)


# Cas tranchés à la lecture : (début du modèle, catégorie, cible, note)
TRANCHES = [
    ("contrat d'hôte : assemblage de données", 'architecture', None, 'tranché : réflexion sur l’assemblage du contrat ; « GameHost » n’y est qu’un nom de type'),
    ("contrat d'hôte : interfaces implémentées", 'architecture', None, 'tranché : réflexion sur les assemblages ; aucune session'),
    ("contrat d'hôte : composition (racine chargée par nom", 'architecture', None, 'tranché : charge la fabrique par nom et compare les identités de type'),
    ("contrat d'hôte : 0 octet par Tick", 'unitaire', 'Host', 'tranché : exécute une session de la fabrique et mesure une allocation ; à porter hors parallélisme'),
    ("frontière : champs consommés : écrits par l'hôte", 'unitaire', 'Host', 'tranché : sessions factices, aucune lecture de source ; la réflexion énumère les feuilles de FrameView'),
    ("frontière : surface de l'hôte", 'architecture', None, 'tranché : réflexion sur les types exportés ; aucune session'),
    ("frontière : équivalence chargement véhicule", 'unitaire', 'Host', 'tranché : charge un véhicule par l’hôte et compare à VehicleSpecs ; ne lit aucune source'),
    ("frontière : équivalence chargement piste", 'unitaire', 'Host', 'tranché : charge une piste par l’hôte et compare au cœur ; ne lit aucune source'),
    ("frontière : équivalence tableau de bord", 'unitaire', 'Host', 'tranché : pilote le simulateur et compare les signaux ; la réflexion ne sert qu’à énumérer des champs'),
    ("frontière : équivalence configuration et tableau de bord", 'unitaire', 'Host', 'tranché : pilote le simulateur ; la réflexion ne sert qu’à énumérer des champs'),
    ("frontière : équivalence réglages et menus", 'unitaire', 'Host', 'tranché : deux hôtes sur des dossiers temporaires ; la lecture de fichiers compare des importations'),
    ("contrat d'hôte : adaptateur natif", 'architecture', None, 'tranché : réflexion sur l’assemblage Host.Native et lecture du .csproj ; aucun appel natif, le marqueur n’est qu’un nom de type'),
    ("architecture : dépendances des projets", 'architecture', None, 'tranché : lit .csproj et sources de plusieurs projets ; « GameHost » n’y est qu’un nom de fichier ; RG0001 ne couvre que le graphe'),
]
STEPISH = re.compile(r'steps|seconds|Seconds|until|ticks|\bto\b|warmUp|measured|frames|limit|calls|batches|settle|Steps|window|images|cycles|\bn\b')


def apply_tranches(sites):
    for s in sites:
        s.tranche = False
        for debut, cat, cible, note in TRANCHES:
            if s.modele.lstrip('$').strip('"').startswith(debut):
                s.tranche = True
                s.categorie = cat
                if cat == 'unitaire':
                    s.cible = cible
                else:
                    s.cible = 'test:'
                s.statut = 'a-porter'
                s.note = note
        if s.categorie == 'architecture' and s.cible.startswith('test:'):
            s.cible = 'test:' + architecture_reason(s)
        if s.categorie == 'unitaire' and not s.tranche:
            doubt = [x for x in s.unknown_loops if STEPISH.search(x) and 'Length' not in x and 'Count' not in x]
            if doubt:
                extra = 'boucle de pas non évaluée : ' + doubt[0][:40]
                s.note = (s.note + ' ; ' if s.note else '') + extra
        if s.categorie == 'architecture' and s.note.startswith('mixte'):
            s.note = 'mixte (lit des fichiers et exécute une session) : à trancher'


def architecture_reason(s):
    cl = s.closure
    files = re.search(r'File\.(ReadAll|Read|Open|Exists)|Directory\.(Enumerate|GetFiles|GetDirectories|Exists)|EnumerateFiles|ClientReader|\.csproj|SourceRoot', cl)
    if files:
        return 'lit des fichiers (sources, projets, en-têtes, JSON de contenu) autres que du C# compilé du projet'
    return 'réfléchit sur les assemblages, sans session'


def assign_lots(sites):
    """Lots A et B : sites unitaires de Physics, répartis par registre entier selon le nombre de libellés."""
    par_registre = defaultdict(int)
    for s in sites:
        if s.categorie == 'unitaire' and s.cible == 'Physics':
            par_registre[s.registre] += s.labels
    bins = {'A': 0, 'B': 0}
    lot_de = {}
    for reg, n in sorted(par_registre.items(), key=lambda kv: (-kv[1], kv[0])):
        lot = min(bins, key=lambda k: (bins[k], k))
        lot_de[reg] = lot
        bins[lot] += n
    for s in sites:
        if s.categorie == 'unitaire' and s.cible == 'Physics':
            s.lot = lot_de[s.registre]


def write_md(sites, total_labels):
    from collections import Counter
    sites_c, labels_c = Counter(), Counter()
    for s in sites:
        k = (s.categorie, s.cible.split(':')[0])
        sites_c[k] += 1
        labels_c[k] += s.labels
    cats = ['unitaire', 'architecture', 'reste']
    hors_physics = sum(1 for s in sites if s.categorie == 'unitaire' and s.cible != 'Physics')
    out = []
    w = out.append
    w('# Inventaire des contrôles de l’ancienne suite (plan 126, prompt 01)')
    w('')
    if hors_physics > 70:
        w('**Attention (prompt 09) : %d sites unitaires hors Physics, au-dessus de 70.**' % hors_physics)
        w('')
    w('Produit par `inventaire.py` (relançable) à partir de `controles-avant.txt` (%d libellés, lignes `LIST  <libellé>` de `RG_LIST=1`, sans `--bench`) et des registres. %d sites, somme des `labels` = %d.' % (total_labels, len(sites), sum(s.labels for s in sites)))
    w('')
    w('## Décomptes par catégorie et par cible')
    w('')
    w('| Catégorie | Cible | Sites | Libellés |')
    w('|---|---|---|---|')
    for cat in cats:
        tot_s = tot_l = 0
        for (c, cible), n in sorted(sites_c.items()):
            if c != cat:
                continue
            w('| %s | %s | %d | %d |' % (cat, cible, n, labels_c[(c, cible)]))
            tot_s += n
            tot_l += labels_c[(c, cible)]
        w('| **%s** | total | **%d** | **%d** |' % (cat, tot_s, tot_l))
    w('')
    w('Sites unitaires hors Physics : %d (libellés : %d).' % (hors_physics, sum(s.labels for s in sites if s.categorie == 'unitaire' and s.cible != 'Physics')))
    w('')
    w('## Lots des sites unitaires de Physics')
    w('')
    for lot in 'AB':
        regs = sorted({s.registre for s in sites if s.lot == lot})
        w('- Lot %s : %d sites, %d libellés, registres : %s.' % (lot, sum(1 for s in sites if s.lot == lot), sum(s.labels for s in sites if s.lot == lot), ', '.join(r.replace('Checks.cs', '') for r in regs)))
    w('')
    w('## Règles d’architecture et cible')
    w('')
    w('Cible `test:<raison>` par défaut ; aucune ligne n’est `compilation:` ni `analyseur:` à ce stade (voir « Cas tranchés »).')
    w('')
    for s in sites:
        if s.categorie == 'architecture':
            w('- `%s` / %s : %s' % (s.cible, s.classe, re.sub(r'\s+', ' ', s.modele.lstrip('$').strip('"'))[:90] + (' [' + s.note + ']' if s.note else '')))
    w('')
    w('## Sites `reste` par raison')
    w('')
    for cible in ['simulation', 'natif', 'bout-en-bout', 'banc', 'build']:
        liste = [s for s in sites if s.categorie == 'reste' and s.cible == cible]
        if not liste:
            continue
        w('### %s (%d sites, %d libellés)' % (cible, len(liste), sum(s.labels for s in liste)))
        w('')
        marqueurs = Counter(s.note for s in liste)
        w('Raisons : ' + ' ; '.join('%s ×%d' % (k, v) for k, v in marqueurs.most_common()) + '.')
        w('')
        for s in liste:
            w('- %s : %s' % (s.registre.replace('Checks.cs', ''), re.sub(r'\s+', ' ', s.modele.lstrip('$').strip('"'))[:80]))
        w('')
    w('## Cas tranchés')
    w('')
    w('- Interprétation de « le plus haut » (cible unitaire) : le plus dépendant de l’ordre Physics < Session < AI, ForceFeedback < Controls, Audio, Frontend < Host ; un type de Host donne donc Host. Les types sont ceux du corps du site et des aides de la même classe, pas des classes appelées plus loin. À palier égal (Controls, Audio, Frontend), le dernier de l’ordre du contrat l’emporte et la `note` le dit.')
    w('- Un site de classe d’architecture qui ne lit aucun fichier et ne réfléchit sur aucun assemblage est `unitaire` (« lit des sources … sans exécuter de session »).')
    w('- Marqueur `Stopwatch` : `Stopwatch.Frequency` seul (conversion de ticks) n’en est pas un.')
    w('- Marqueur `RacingGame.Host.Native` : cherché hors des littéraux de chaîne.')
    w('- Marqueur « plus de 2 000 pas » : borne de boucle évaluée avec 400 Hz pour toute fréquence symbolique (`hz`, `Frequency`…), constantes et arguments littéraux des appels résolus ; une borne non évaluable est signalée dans `note` (« boucle de pas non évaluée »).')
    w('- Enregistrements délégués : `PhysiqueModeleScenarios`, `ParcCouverture`, `ParcIndyCar` (via `ImpactAudioChecks`) et `PowertrainBench` (via `RubberSurfaceChecks`) enregistrent par `run(...)` ; ils comptent comme sites de ce registre, avec la mention dans `note`.')
    w('- Les `c.Bench(...)` n’apparaissent pas dans `RG_LIST` et ne sont pas inventoriés.')
    w('- `classe` vaut `(corps en ligne)` quand le corps n’appelle aucune classe du projet Headless.')
    for s in sites:
        if s.tranche:
            w('- Tranché : `%s` → %s %s (%s)' % (s.modele.lstrip('$').strip('"')[:70], s.categorie, s.cible, s.note))
    w('')
    w('Sites unitaires à boucle non évaluée (à confirmer au portage) : %d.' % sum(1 for s in sites if s.categorie == 'unitaire' and 'non évaluée' in s.note))
    w('')
    (PLAN / 'inventaire.md').write_text('\n'.join(out), encoding='utf-8', newline='\n')


def write_tsv(sites, total_labels):
    cols = ['registre', 'modele', 'labels', 'classe', 'categorie', 'cible', 'harness', 'lot', 'statut', 'test', 'note']
    lines = ['\t'.join(cols)]
    for s in sites:
        note = s.note
        if s.delegue:
            note = (note + ' ; ' if note else '') + 'enregistré par ' + s.delegue
        vals = [s.registre, s.modele, str(s.labels), s.classe, s.categorie, s.cible, s.harness, s.lot, s.statut, s.test, note]
        lines.append('\t'.join(v.replace('\t', ' ').replace('\n', ' ') for v in vals))
    (PLAN / 'inventaire.tsv').write_text('\n'.join(lines) + '\n', encoding='utf-8', newline='\n')
    write_md(sites, total_labels)
    got = sum(s.labels for s in sites)
    print('sites', len(sites), 'labels', got, 'attendus', total_labels, file=sys.stderr)
    if got != total_labels:
        sys.exit('somme des labels différente de controles-avant.txt')


if __name__ == '__main__':
    main()
