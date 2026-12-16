#!/usr/bin/env python3
"""Inventaire des restes (plan 127, prompt 01).

Relancable : python -I docs/plans/127-refonte-tests-references/inventaire-restes.py
Lit controles-avant.txt, Registres/*Checks.cs (c.Run, c.Bench et enregistrements delegues) et les lignes `reste`
de docs/plans/archives/126-refonte-tests-unitaires/inventaire.tsv (classe, genre, note) ; ecrit inventaire-restes.tsv.
Les cibles suivent contrat-inventaire.md ; les cas tranches a la lecture sont dans REGLES (premier motif qui correspond).
"""
import re
import sys
import pathlib
from collections import Counter, defaultdict

PLAN = pathlib.Path(__file__).resolve().parent
ROOT = PLAN.parents[2]
HEAD = ROOT / 'src' / 'RacingGame.Physics.Headless'
REG = HEAD / 'Registres'
SUITE_N = 225  # les 225 premiers libelles de controles-avant.txt viennent de la suite, les 40 suivants de --bench
ARCHIVE = ROOT / 'docs' / 'plans' / 'archives' / '126-refonte-tests-unitaires' / 'inventaire.tsv'

# ---------------------------------------------------------------- lecture C# (reprise de l'inventaire du plan 126)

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




DELEGUES = [
    ('ImpactAudioChecks.cs', ROOT / 'src' / 'RacingGame.Harness' / 'PhysiqueModeleScenarios.cs', 'PhysiqueModeleScenarios'),
    ('ImpactAudioChecks.cs', ROOT / 'src' / 'RacingGame.Harness' / 'ParcCouvertureScenarios.cs', 'ParcCouverture'),
    ('ImpactAudioChecks.cs', HEAD / 'ParcIndyCar.cs', 'ParcIndyCar'),
]


def parse_sites():
    """Sites c.Run, c.Bench et enregistrements delegues, dans l'ordre des fichiers."""
    sites = []
    for f in sorted(REG.glob('*Checks.cs')):
        clean = strip_comments(f.read_text(encoding='utf-8-sig'))
        for m in re.finditer(r'\bc\.(Run|Bench)\(', clean):
            model, rest = first_arg(clean, m.end())
            sites.append(dict(registre=f.name, modele=re.sub(r'\s+', ' ', model), corps=rest, bench=m.group(1) == 'Bench', delegue=''))
    for registre, fichier, classe in DELEGUES:
        clean = strip_comments(fichier.read_text(encoding='utf-8-sig'))
        reg = re.search(r'\bstatic void Register\(', clean)
        ob = clean.index('{', match_close(clean, reg.end() - 1, '(', ')'))
        cb = match_close(clean, ob, '{', '}')
        for m in re.finditer(r'\brun\(', clean[ob:cb]):
            model, rest = first_arg(clean, ob + m.end())
            sites.append(dict(registre=registre, modele=re.sub(r'\s+', ' ', model), corps=rest, bench=False,
                              delegue='%s.Register (%s)' % (classe, fichier.name)))
    return sites


def archive_rows():
    rows = {}
    lines = ARCHIVE.read_text(encoding='utf-8').splitlines()
    cols = lines[0].split('\t')
    for line in lines[1:]:
        v = dict(zip(cols, line.split('\t')))
        if v.get('categorie') == 'reste':
            rows[(v['registre'], v['modele'])] = v
    return rows


# ---------------------------------------------------------------- regles de cible
# (fragment du modele, cible, domaine, lot, note). Premier fragment present gagne. Lot : A (solveur seul) ou B (circuit, session),
# seulement pour course: et porte:Reference. Ids de course : voir courses.md.

REGLES = [
    # aero, circuit, IA, rejeu
    ('aérodynamique GT3 : rake', 'course:a-aero-haute-vitesse-mercedes', 'aero', '', ''),
    ('aérodynamique active : DRS', 'porte:Reference', 'aero', 'A', 'allocations'),
    ('aérodynamique : vol, écoulement transversal', 'invariant:aero-ecoulement-transversal', 'aero', '', 'valeurs analytiques (563,5 N, 47,573 m/s)'),
    ('optimal : export piste', 'invariant:export-piste-courbure', 'ia', '', 'géométrie du couloir, sans solveur'),
    ('Replay : le décorateur', 'porte:Reference', 'rejeu', 'B', 'égalité exacte décorateur et source'),
    ('Replay : un tour de l', 'porte:Reference', 'rejeu', 'B', 'égalité exacte écriture, relecture et re-simulation'),
    ('franchissements chronométrés et rejeu de la spéciale', 'course:b-sebring-passages-cup', 'passages', '', 'une ligne par spéciale ; la course porte Sebring'),
    ('vent : IA par orage', 'course:b-sebring-vent-orage-gt3r', 'vent', '', ''),
    ('gomme Sebring', 'course:b-sebring-echauffement-gt3r', 'gomme', '', ''),
    ('Sebring : chemins, vibreurs', 'course:b-sebring-ia-gt3r', 'circuit', '', ''),
    ('IA : tour de Sebring', 'course:b-sebring-ia-gt3r', 'ia', '', ''),
    ('IA : continuité du braquage', 'course:b-sebring-ia-gt3r', 'ia', '', ''),
    ('fiche cible comportementale', 'course:b-sebring-echauffement-gt3r', 'pneus', '', ''),
    ('Sebring : vibrations de l', 'course:b-sebring-ia-gt3r', 'vibreurs', '', ''),
    ('support de caméra capot : vibreur', 'course:b-sebring-ia-gt3r', 'vibreurs', '', ''),
    # cockpit
    ('FFB : processeur injecté', 'porte:Bench', 'ffb', '', 'runtime FFB simulé sur fil, tranché à la lecture'),
    ('runtime DirectInput', 'porte:Bench', 'ffb', '', 'cadence du travailleur'),
    ('zéro allocation sur le thread de simulation', 'porte:Reference', 'allocation', 'B', 'mesure d\'allocation, session complète'),
    ('zéro allocation du worker FFB', 'porte:Bench', 'allocation', '', 'minuterie réelle'),
    ('zéro allocation de la boucle sur la minuterie', 'porte:Bench', 'allocation', '', 'minuterie réelle'),
    ('tableau de bord : signaux solveur', 'course:a-freinage-abs-gt3r', 'dashboard', '', ''),
    ('limiteur de vitesse de stand', 'course:a-limiteur-stand-indycar', 'dashboard', '', ''),
    ('cockpit : modulateur ABS', 'course:a-freinage-abs-gt3r', 'abs', '', ''),
    ('tableau de bord : signaux, point de passage optimal', 'course:a-carburant-temperatures-mercedes', 'dashboard', '', ''),
    ('consommation de carburant et voyant', 'course:a-carburant-temperatures-mercedes', 'carburant', '', ''),
    ('températures moteur et alarme', 'course:a-carburant-temperatures-mercedes', 'moteur', '', ''),
    ('delta chrono', 'course:b-sebring-ia-gt3r', 'dashboard', '', ''),
    # solveur, session, hote
    ('composition de session', 'porte:EndToEnd', 'hote', '', ''),
    ('assemblage partagé de la piste', 'porte:Reference', 'circuit', 'B', 'égalité exacte entre deux chemins'),
    ('terrain : requête par emprise', 'porte:Reference', 'terrain', 'B', 'identique au bit'),
    ('volant lâché', 'course:a-virage-limite-mercedes', 'ffb', '', ''),
    ('voie physique de l', 'course:a-freinage-abs-gt3r', 'ffb', '', ''),
    ('ABS ressenti au volant', 'course:a-freinage-abs-gt3r', 'ffb', '', ''),
    ('partition exacte du couple', 'porte:Reference', 'ffb', 'A', 'partition exacte'),
    ('garde de pureté du FFB, consigne', 'invariant:ffb-purete-consigne', 'ffb', '', 'consigne = NominalGain x T + mécanique de direction'),
    ('garde de pureté du FFB, linéarité', 'invariant:ffb-purete-linearite', 'ffb', '', ''),
    ('référence « physique seule »', 'course:a-virage-limite-mercedes', 'ffb', '', ''),
    ('contrat d\'hôte : composition', 'porte:EndToEnd', 'hote', '', ''),
    ('l\'hôte calcule : équivalence', 'porte:Reference', 'hote', 'B', 'égalité exacte aux références du plan 79'),
    ('défaut de simulation', 'porte:Reference', 'defaut', 'A', 'injection de défaut'),
    ('frontière : client factice', 'porte:EndToEnd', 'hote', '', ''),
    ('frontière : adversaires', 'porte:EndToEnd', 'adversaires', '', ''),
    ('hôte : adversaires IA roulent', 'porte:EndToEnd', 'adversaires', '', ''),
    ('hôte : vue rejouée identique', 'porte:EndToEnd', 'rejeu', '', 'hôte rejoué'),
    ('écrivain unique', 'porte:EndToEnd', 'hote', '', ''),
    ('fonctionnalités : désactivées', 'porte:Reference', 'hote', 'B', 'égalité avec et sans fonctionnalités'),
    ('équivalence gomme et eau', 'porte:Reference', 'gomme', 'B', 'égalité des textures publiées'),
    ('équivalence entrées', 'porte:Reference', 'hote', 'B', 'égalité exacte entre deux chemins'),
    ('rejeu refusé au lancement', 'porte:EndToEnd', 'rejeu', '', 'aucun processus démarré'),
    ('équivalence rejeu et catalogues', 'porte:Reference', 'rejeu', 'B', 'égalité exacte entre deux chemins'),
    ('équivalence pilote et vue', 'porte:Reference', 'hote', 'B', 'égalité exacte entre deux chemins'),
    ('chocs de carrosserie', 'porte:Reference', 'chocs', 'A', 'allocations et égalité 400/1000 Hz'),
    ('chocs de roue', 'porte:Reference', 'chocs', 'A', 'allocations et égalité 400/1000 Hz'),
    ('rayon par essieu : hauteur de roue', 'invariant:rayon-essieu', 'pneus', '', 'valeurs analytiques'),
    ('rayon par essieu : frontière', 'invariant:rayon-essieu-vitesse-angulaire', 'pneus', '', 'v/(R-d/3) analytique'),
    ('contrat des véhicules', 'course:a-depart-passages-gt3r', 'parc', '', 'quatre packages : couverts aussi par A3, A5, A6'),
    ('carrossage : poussée active', 'course:a-cercle-35m-gt3r', 'pneus', '', ''),
    # natif, lien, options : processus et hote
    ('natif : ', 'porte:EndToEnd', 'hote', '', ''),
    ('client de référence', 'porte:EndToEnd', 'hote', '', ''),
    ('options : livrée dans l\'hôte', 'porte:EndToEnd', 'hote', '', ''),
    ('pause : couple', 'porte:EndToEnd', 'hote', '', ''),
    ('lien : ', 'porte:EndToEnd', 'hote', '', 'lien nommé'),
    ('frontière : ', 'porte:EndToEnd', 'hote', '', ''),
    ('contrôles : ', 'porte:EndToEnd', 'hote', '', ''),
    ('gel : gel.txt', 'retire:gel', 'gel', '', 'ne vérifie que l\'ancienne suite'),
    # temps reel, adversaires
    ('franchissements chronométrés et reset', 'course:b-sebring-passages-cup', 'passages', '', ''),
    ('corridor et ordre des points de passage', 'course:b-sebring-passages-cup', 'passages', '', ''),
    ('trafic : contenu', 'porte:Reference', 'adversaires', 'A', 'comptage exact'),
    ('adversaires : solo identique', 'porte:Reference', 'adversaires', 'B', 'égalité exacte avec zéro adversaire'),
    ('adversaires : charge sur circuit', 'porte:Bench', 'adversaires', '', 'charge sans seuil'),
    ('adversaires parallèles', 'porte:Reference', 'adversaires', 'B', 'identique au bit à la série'),
    ('adversaires : grille IA', 'course:b-sebring-adversaires-gt3r', 'adversaires', '', ''),
    ('enregistrement : tour du joueur', 'porte:Reference', 'rejeu', 'B', 'rejoué à l\'identique'),
    ('enregistrement : hôte', 'porte:EndToEnd', 'rejeu', '', 'fichier sous replays/'),
    ('Dégâts : mode dans le rejeu', 'porte:Reference', 'degats', 'B', 'format du rejeu, version refusée'),
    ('Dégâts : calibration', 'course:b-sebring-degats-mercedes', 'degats', '', 'tour propre et choc frontal à 60 km/h'),
    ('habitacle : filtre', 'invariant:vibration-habitacle-filtre', 'vibreurs', '', 'filtre, file et fondu analytiques'),
    ('habitacle : configuration', 'course:a-vibreurs-bosses-dalles-gt3r', 'vibreurs', '', ''),
    # retournement, bosses, gomme
    ('glisse avant de se retourner : cercle', 'course:a-cercle-35m-gt3r', 'retournement', '', ''),
    ('glisse avant de se retourner : replay', 'course:b-long-beach-virage6-indycar', 'retournement', '', ''),
    ('virage à grand rayon avec appui aéro (Porsche', 'course:a-cercle-35m-gt3r', 'aero', '', ''),
    ('virage à grand rayon avec appui aéro (Mercedes', 'course:a-virage-limite-mercedes', 'aero', '', ''),
    ('vibreurs : Porsche sur le premier', 'course:b-sebring-ia-gt3r', 'vibreurs', '', ''),
    ('bosses : balayage', 'course:a-vibreurs-bosses-dalles-gt3r', 'bosses', '', ''),
    ('traces de glisse', 'course:a-traction-virage-cup', 'pneus', '', ''),
    ('gomme : tour enregistré et rejoué', 'porte:Reference', 'gomme', 'B', 'rejoué à l\'identique'),
    ('débris : retour sur piste', 'course:a-vibreurs-bosses-dalles-gt3r', 'debris', '', ''),
    ('débris : adhérence en virage', 'course:a-cercle-35m-gt3r', 'debris', '', ''),
    ('gomme : adhérence en virage établi', 'course:a-cercle-35m-gt3r', 'gomme', '', ''),
    ('autobloquant à rampes : manifeste', 'porte:EndToEnd', 'differentiel', '', 'processus lancé'),
    ('autobloquant à rampes : virage lent', 'course:a-traction-virage-cup', 'differentiel', '', ''),
    ('pont bloque', 'course:a-cercle-35m-gt3r', 'differentiel', '', ''),
    ('banc réel', 'course:b-sebring-ia-gt3r', 'dynamique', '', 'trois véhicules, couverts aussi par b-sebring-degats-mercedes et b-sebring-passages-cup'),
    ('mode photo', 'porte:EndToEnd', 'hote', '', ''),
    ('host : gamehost (Create', 'porte:Reference', 'hote', 'B', 'allocation et empreinte au bit'),
    ('host : gamehost, peluche', 'porte:Reference', 'hote', 'B', 'égalité exacte entre deux chemins'),
    ('garde-fous : builds négatifs', 'sonde', 'garde-fous', '', ''),
    ('filtre RG_ONLY', 'retire:gel', 'gel', '', 'ne vérifie que l\'ancienne suite'),
    ('preuve : mesure d\'allocation', 'retire:gel', 'gel', '', 'ne vérifie que l\'ancienne suite'),
    ('preuve : empreinte', 'retire:gel', 'gel', '', 'ne vérifie que l\'ancienne suite'),
    # dents, dalles, eau, pluie
    ('dents : sans fichier', 'porte:Reference', 'vibreurs', 'A', 'état identique au bit'),
    ('dents : allocation', 'porte:Reference', 'allocation', 'A', ''),
    ('dents : ', 'course:a-vibreurs-bosses-dalles-gt3r', 'vibreurs', '', ''),
    ('dalles : sans fichier', 'porte:Reference', 'vibreurs', 'A', 'état identique au bit'),
    ('dalles : allocation', 'porte:Reference', 'allocation', 'A', ''),
    ('dalles : ', 'course:a-vibreurs-bosses-dalles-gt3r', 'vibreurs', '', ''),
    ('drainage : carte', 'course:b-sebring-pluie-gt3r', 'eau', '', ''),
    ('eau sur la piste : bilan de masse', 'porte:Reference', 'eau', 'A', 'bilan de masse'),
    ('eau sur la piste : zéro allocation', 'porte:Reference', 'allocation', 'A', ''),
    ('oiseaux : allocation', 'porte:Reference', 'allocation', 'A', ''),
    ('pneus pluie', 'course:a-pluie-essuie-glace-gt3r', 'pneus', '', ''),
    ('IA mouillée', 'course:b-sebring-pluie-gt3r', 'ia', '', ''),
    ('météo et rejeu', 'porte:Reference', 'rejeu', 'B', 'rejoué à l\'identique'),
    # pneus
    ('thermique pneu : chauffe', 'course:b-sebring-echauffement-gt3r', 'pneus', '', ''),
    ('température, pression, usure spatiale et allocations', 'porte:Reference', 'pneus', 'A', 'allocations'),
    ('brosse parasite', 'course:a-traction-virage-cup', 'pneus', '', ''),
    ('émissions : roulage sec', 'course:a-freinage-abs-gt3r', 'emissions', '', ''),
    ('émissions : burnout', 'course:a-traction-virage-cup', 'emissions', '', ''),
    ('émissions : mouillé', 'course:a-pluie-essuie-glace-gt3r', 'emissions', '', ''),
    ('émissions : patinage mouillé', 'course:a-pluie-essuie-glace-gt3r', 'emissions', '', ''),
    ('émissions : gravier', 'course:a-vibreurs-bosses-dalles-gt3r', 'emissions', '', ''),
    ('émissions : roue en l', 'porte:Reference', 'emissions', 'A', 'déterminisme et allocation'),
    ('émissions : publication des compteurs', 'course:a-freinage-abs-gt3r', 'emissions', '', ''),
    ('plats de pneu : zéro allocation', 'porte:Reference', 'pneus', 'A', 'allocation'),
    ('plats de pneu : charge au roulement', 'course:a-cercle-35m-gt3r', 'pneus', '', ''),
    ('plats de pneu : ', 'course:a-freinage-abs-gt3r', 'pneus', '', ''),
    ('mouvement caméra', 'porte:Reference', 'camera', 'B', 'intensité 0 identique au bit'),
    ('peluche capybara', 'course:a-cercle-35m-gt3r', 'peluche', '', ''),
    # bord de piste, essuie-glace
    ('barrières pneus : empreinte', 'porte:Reference', 'barrieres', 'B', 'empreinte identique'),
    ('barrières pneus : ', 'course:b-sebring-ia-gt3r', 'barrieres', '', ''),
    ('mobiles bord de piste : empreinte', 'porte:Reference', 'bord de piste', 'B', 'empreinte identique'),
    ('mobiles bord de piste : ', 'porte:Reference', 'bord de piste', 'A', 'égalité exacte entre deux chemins'),
    ('bord de piste : OptionCoupee', 'porte:Reference', 'bord de piste', 'A', ''),
    ('bord de piste : DebrisAbsentSansObjet', 'porte:Reference', 'bord de piste', 'A', ''),
    ('bord de piste : ', 'course:a-depart-passages-gt3r', 'bord de piste', '', ''),
    ('bordpiste : table de liaison', 'porte:EndToEnd', 'bord de piste', '', ''),
    ('pilote Sebring : rejeu à 60', 'porte:Reference', 'rejeu', 'B', 'égalité entre cadences'),
    ('support de caméra capot : réponse', 'course:a-vibreurs-bosses-dalles-gt3r', 'bosses', '', ''),
    ('essuie-glaces : ', 'course:a-pluie-essuie-glace-gt3r', 'essuie-glace', '', ''),
    ('pare-brise ', 'course:a-pluie-essuie-glace-gt3r', 'essuie-glace', '', ''),
    ('pluie : son', 'course:a-pluie-essuie-glace-gt3r', 'eau', '', ''),
    # physique analytique
    ('physique : V2', 'invariant:V2-coin-sans-amortissement', 'suspension', '', ''),
    ('physique : T12', 'invariant:T12-post-pic', 'pneus', '', ''),
    ('parc : compliance', 'invariant:parc-compliance-silentblocs', 'suspension', '', ''),
    ('parc : états thermique conservatif', 'invariant:parc-conservation-thermique', 'pneus', '', 'conservation'),
    ('parc : états jante', 'invariant:parc-etats-jante', 'pneus', '', 'conservation'),
    ('parc : monte diagonaux', 'invariant:parc-monte-diagonale', 'pneus', '', ''),
    ('parc : IndyCar embrayage', 'course:a-limiteur-stand-indycar', 'embrayage', '', ''),
]


BENCH_DOMAINES = [('bord de piste', 'bord de piste'), ('barrières', 'barrieres'), ('pilote Sebring', 'ia'), ('eau', 'eau'), ('aérodynamique', 'aero'),
                  ('hôte', 'hote'), ('oiseaux', 'oiseaux'), ('coût du pas', 'pas'), ('émissions', 'emissions'), ('plats', 'pneus'),
                  ('pare-brise', 'essuie-glace'), ('retard', 'pilote'), ('FFB', 'ffb'), ('peloton', 'adversaires'), ('temps réel', 'cadence')]


def decide(site, row):
    """(cible, domaine, lot, note) du site."""
    modele = site['modele']
    if site['bench']:
        dom = next((d for k, d in BENCH_DOMAINES if k in modele), 'banc')
        return 'porte:Bench', dom, '', 'c.Bench : hors RG_LIST de la suite, listé avec --bench'
    for needle, cible, dom, lot, note in REGLES:
        if needle in modele:
            return cible, dom, lot, note
    genre = row['cible'] if row else ''
    if genre in ('natif', 'bout-en-bout'):
        return 'porte:EndToEnd', 'hote', '', 'genre ' + genre
    if genre == 'banc':
        return 'porte:Bench', 'cadence', '', 'genre banc'
    raise SystemExit('site sans règle : %s %s' % (site['registre'], modele))


def genre_of(site, row):
    if site['bench']:
        return 'banc'
    return row['cible'] if row else 'simulation'


def classe_of(site, row):
    if row:
        return row['classe']
    m = re.search(r'\b([A-Z]\w*(?:Bench|Scenarios))\.', site['corps'])
    return m.group(1) if m else '(corps en ligne)'


def main():
    lignes = (PLAN / 'controles-avant.txt').read_text(encoding='utf-8').splitlines()
    labels = [l[len('LIST  '):] for l in lignes if l.startswith('LIST  ')]
    sites = parse_sites()
    arch = archive_rows()
    for s in sites:
        s['rx'], s['lit'], s['dyn'] = model_regex(s['modele'])
        s['labels'] = 0
        s['row'] = arch.get((s['registre'], s['modele'])) if not s['bench'] else None
    # Un libelle va au site le plus specifique (litteral exact, puis prefixe litteral le plus long), bench ou suite selon sa liste.
    suite = [s for s in sites if not s['bench']]
    banc = [s for s in sites if s['bench']]
    sans = 0
    for part, liste in ((labels[:SUITE_N], suite), (labels[SUITE_N:], banc)):
        for lab in part:
            cands = sorted([s for s in liste if s['rx'].match(lab)], key=lambda s: (s['dyn'], -s['lit']))
            if not cands:
                sans += 1
                print('libellé sans site :', lab, file=sys.stderr)
                continue
            cands[0]['labels'] += 1
    if sans:
        sys.exit('libellés sans site : %d' % sans)
    cols = ['registre', 'modele', 'labels', 'classe', 'genre', 'cible', 'domaine', 'lot', 'statut', 'test', 'note']
    out = ['\t'.join(cols)]
    comptes = Counter()
    for s in sites:
        if s['labels'] == 0 and not s['bench']:
            # un site de la suite sans libelle liste : doit etre hors reste (deja migre) ; on l'ignore s'il n'est pas dans l'archive
            if s['row'] is None:
                continue
        genre = genre_of(s, s['row'])
        cible, dom, lot, note = decide(s, s['row'])
        base = s['row']['note'] if s['row'] else ''
        if s['delegue']:
            note = (note + ' ; ' if note else '') + 'enregistré par ' + s['delegue']
        if genre == 'banc' and cible != 'porte:Bench' and not s['bench']:
            note = (note + ' ; ' if note else '') + 'genre banc tranché à la lecture : %s' % cible.split(':')[0]
        if lot == '' and (cible.startswith('course:')):
            lot = 'A' if cible.startswith('course:a-') else 'B'
        if cible == 'porte:Reference' and lot == '':
            raise SystemExit('lot manquant : ' + s['modele'])
        if base and base not in note and genre != 'banc':
            note = (note + ' ; ' if note else '') + 'marqueur : ' + base
        v = [s['registre'], s['modele'], str(s['labels']), classe_of(s, s['row']), genre, cible, dom, lot, 'reste', '', note]
        out.append('\t'.join(x.replace('\t', ' ').replace('\n', ' ') for x in v))
        comptes[cible.split(':')[0] + (':' + cible.split(':')[1] if cible.startswith('retire') else '')] += 1
    total = sum(int(l.split('\t')[2]) for l in out[1:])
    if total != len(labels):
        sys.exit('somme des labels %d différente de controles-avant.txt (%d)' % (total, len(labels)))
    (PLAN / 'inventaire-restes.tsv').write_text('\n'.join(out) + '\n', encoding='utf-8', newline='\n')
    print('sites', len(out) - 1, 'labels', total)
    for k, v in sorted(comptes.items()):
        print('  %-16s %d' % (k, v))


if __name__ == '__main__':
    main()
