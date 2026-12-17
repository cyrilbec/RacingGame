"""Client de reference : joue le jeu par l'API C seule (en-tetes rg_*.h et DLL), sans fichier du jeu, sans regle.

Il ne lit que les en-tetes `rg_*.h` et la DLL, n'appelle que des exports `rg_*`, n'ouvre aucun fichier sous `content/` ni `src/`
(crochet d'audit), ne classe aucun materiau et ne combine aucun champ : le verdict d'un besoin est qualitatif (rg_lectures.py).
"""
import argparse
import ctypes
import json
import os
import re
import shutil
import sys
import tempfile
import time

RACINE = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
ICI = os.path.dirname(os.path.abspath(__file__))
INCLUDE = os.path.join(RACINE, "src", "RacingGame.Host.Native", "include")
sys.path.insert(0, ICI)
import rg_besoins  # noqa: E402
import rg_binding  # noqa: E402
import rg_lectures  # noqa: E402
import rg_tampons  # noqa: E402

VERSION_RAPPORT = 1
SECONDES_PARTIE = 10.0          # etat attendu : simulated_seconds
SECONDES_ENREGISTREMENT = 31.0  # un essai de 30 s simulees au moins est enregistre par l'hote (rejeu)
BORNE_SECURITE_S = 120.0        # borne de securite d'une partie (temps reel), pas un verdict
VEHICULE = "porsche_992_gt3_cup"
SPECIALE = "sebring"

# ---------------------------------------------------------------------------------------------------------------
# Crochet d'audit : aucune ouverture de fichier du jeu (contenu ou sources) hors en-tetes.
# ---------------------------------------------------------------------------------------------------------------
_ouverts = []
_RACINES_INTERDITES = [os.path.normcase(os.path.join(RACINE, "content")), os.path.normcase(os.path.join(RACINE, "src"))]
_AUTORISE = os.path.normcase(INCLUDE)


def _audit(evenement, args):
    if evenement != "open":
        return
    chemin = args[0]
    if isinstance(chemin, bytes):
        chemin = os.fsdecode(chemin)
    if not isinstance(chemin, str):
        return
    absolu = os.path.normcase(os.path.abspath(chemin))
    if absolu.startswith(_AUTORISE + os.sep):
        return
    if any(absolu.startswith(r + os.sep) or absolu == r for r in _RACINES_INTERDITES):
        _ouverts.append(chemin)


def installer_audit():
    sys.addaudithook(_audit)


# Jetons de materiaux interdits dans la source du client (ecrits a l'envers pour ne pas se declencher eux-memes).
_JETONS = ["tlahpsa", "cramrat", "levarg", "ssarg", "dnas", "wons", "trid", "dum", "etercnoc", "bresk", "bruc"]


def jetons_interdits():
    trouves = []
    for nom in sorted(os.listdir(ICI)):
        if not nom.endswith(".py"):
            continue
        with open(os.path.join(ICI, nom), encoding="utf-8") as f:
            texte = f.read().lower()
        for j in _JETONS:
            mot = j[::-1]
            if re.search(r"\b%s\b" % re.escape(mot), texte):
                trouves.append("%s : %s" % (nom, mot))
    return trouves


# ---------------------------------------------------------------------------------------------------------------
# Liaison seule
# ---------------------------------------------------------------------------------------------------------------
def liaison(dll):
    b = rg_binding.Binding.open(dll, INCLUDE)
    ecarts = b.verifier_tailles()
    for e in ecarts:
        print("ECART " + e)
    n = len(b.entetes.tailles) + len(b.entetes.offsets)
    print("liaison : %d tailles et offsets verifies, %d exports, %d ecart(s)" % (n, len(b.entetes.exports), len(ecarts)))
    return 1 if ecarts else 0


# ---------------------------------------------------------------------------------------------------------------
# Parties
# ---------------------------------------------------------------------------------------------------------------
class Partie:
    """Un hote ouvert par l'API C : requete de session ecrite dans un dossier temporaire, touches par rappel."""

    def __init__(self, b, nom, racine_temp, content_root, rejeu_path=None, adversaire=None):
        self.b, self.nom = b, nom
        self.dossier = os.path.join(racine_temp, nom)
        os.makedirs(self.dossier, exist_ok=True)
        self.user_data = os.path.join(racine_temp, "user")      # un seul dossier utilisateur : le rejeu y retrouve last.rgreplay
        os.makedirs(self.user_data, exist_ok=True)
        self.content_root = content_root
        self.rejeu_path = rejeu_path
        self.adversaire = adversaire
        self.h = ctypes.POINTER(b.struct["rg_host"])()
        self.view = b.struct["rg_frame_view"]()
        self.touches = set()        # relachees au depart : l'hote n'ecoute une touche qu'apres l'avoir vue relachee
        self.journal = []

    # Conduite scriptee au clavier, selon le temps simule (jamais l'horloge) : (debut s, touches tenues).
    PLAN_CONDUITE = ((0.4, ("RG_KEY_UP",)), (1.0, ("RG_KEY_UP", "RG_KEY_I")), (1.3, ("RG_KEY_UP",)), (4.0,("RG_KEY_UP", "RG_KEY_LEFT")), (5.5, ("RG_KEY_UP", "RG_KEY_RIGHT")),
                     (6.5, ("RG_KEY_DOWN", "RG_KEY_SPACE", "RG_KEY_RIGHT")), (8.0, ("RG_KEY_UP",)))

    def piloter(self):
        """Touches tenues a ce temps simule (rejeu : aucune, les commandes viennent du fichier)."""
        if self.rejeu_path:
            return
        t = self.view.simulated_seconds
        tenues = ()
        for debut, noms in self.PLAN_CONDUITE:
            if t >= debut:
                tenues = noms
        self.touches.clear()
        self.touches.update(self.b.const[n] for n in tenues)

    def requete(self, pluie):
        conditions = {"preset": 1 if pluie else 0, "intensity": 1.0, "seed": 1, "timeScale": 1.0,
                      "initialWater": 2 if pluie else 4, "tireCompound": "wet" if pluie else None,
                      "wind": {"mode": 2 if pluie else 1, "azimuthDegrees": 0.0, "seed": 1, "actsOnCar": True}}
        requete = {"version": 1, "vehicleId": VEHICULE, "stageId": SPECIALE, "rubberLevel": 0.0,
                   "opponents": [self.adversaire or VEHICULE] * 3 if pluie else [], "conditions": conditions}
        chemin = os.path.join(self.dossier, "session-request.json")
        with open(chemin, "w", encoding="utf-8") as f:
            json.dump(requete, f)
        return chemin

    def ouvrir(self, pluie=False):
        b, S = self.b, self.b.struct
        o = S["rg_host_options"]()
        o.struct_size = ctypes.sizeof(o)
        o.content_root = self.content_root.encode("utf-8")
        o.user_data_dir = self.user_data.encode("utf-8")
        o.engine = 1
        o.audio = 0
        o.focused = 1
        o.owns_user_data = 1
        touches = self.touches
        self._cb_touche = _type_champ(o, "is_key_down")(lambda code, _u: 1 if code in touches else 0)
        self._cb_log = _type_champ(o, "log")(lambda niveau, msg, _u: self.journal.append((niveau, (msg or b"").decode("utf-8", "replace"))))
        o.is_key_down = self._cb_touche
        o.log = self._cb_log
        if self.rejeu_path:
            o.replay_path = self.rejeu_path.encode("utf-8")
            o.offline_step = 1
            o.replay_cameras = 1
            o.session_path = None
        else:
            o.session_path = self.requete(pluie).encode("utf-8")
        self._options = o
        b.appel("rg_host_create", ctypes.byref(o), ctypes.byref(self.h))
        return self

    def demarrer(self):
        self.b.appel("rg_host_start", self.h)

    def resoudre(self):
        """rg_session_resolve : sans hote, depuis les options (requete de session)."""
        b = self.b
        vid, sid = ctypes.create_string_buffer(128), ctypes.create_string_buffer(128)
        b.appel("rg_session_resolve", ctypes.byref(self._options), vid, 128, sid, 128)
        return vid.value.decode("utf-8"), sid.value.decode("utf-8")

    def lectures_initiales(self, col):
        """Une fois apres rg_host_start : informations de session et visuels (joueur puis adversaires)."""
        b, S = self.b, self.b.struct
        info = ctypes.POINTER(S["rg_session_info"])()
        b.appel("rg_host_session_info", self.h, ctypes.byref(info))
        self.info = info.contents
        col.observer("session_info", self.info)
        self.visuels = []
        for i in range(self.info.opponent_count + 1):
            vis = ctypes.POINTER(S["rg_vehicle_visual_info"])()
            b.appel("rg_host_vehicle_visual", self.h, i, ctypes.byref(vis))
            self.visuels.append(vis.contents)
            col.observer("vehicle_visual", vis.contents)

    def verifier_versions(self):
        """Versions de l'API et de la vue contre l'en-tete compile ; rg_last_error doit etre vide hors erreur."""
        b = self.b
        if b.appel("rg_api_version") != b.const["RG_API_VERSION"]:
            raise RuntimeError("version d'API de la DLL differente de l'en-tete")
        if self.view.version != b.const["RG_FRAME_VIEW_VERSION"]:
            raise RuntimeError("version de la vue differente de l'en-tete")
        if b.appel("rg_frame_view_size") != ctypes.sizeof(self.view):
            raise RuntimeError("taille de la vue differente de l'en-tete")
        b.derniere_erreur()

    def chemin_rejeu(self):
        """Chemin du rejeu enregistre, tel que l'hote le publie dans rg_session_info ; None si l'API ne le publie pas."""
        champ = getattr(self.info, "last_replay_path", None)
        return champ.decode("utf-8") if champ else None

    def reglages(self):
        """Lectures des reglages courants de l'hote (qualite, effets actifs, mode d'affichage, reglages fins)."""
        b = self.b
        rangs = [rang for nom, rang in sorted(b.const.items()) if nom.startswith("RG_HOST_RENDER_SETTING_")]
        fins = tuple(b.appel("rg_host_render_setting", self.h, rang) for rang in rangs)
        fins += tuple(b.appel("rg_host_render_setting_effective", self.h, rang) for rang in rangs)
        return (b.appel("rg_host_render_quality", self.h), b.appel("rg_host_render_effects", self.h), b.appel("rg_host_display_mode", self.h)) + fins

    def tick(self, dt):
        self.b.appel("rg_host_tick", self.h, dt, ctypes.byref(self.view))

    def fermer(self):
        if self.h:
            self.b.appel("rg_host_destroy", self.h)
            self.h = None


def _type_champ(structure, nom):
    return dict((n, t) for n, t in type(structure)._fields_)[nom]


def attendre_fichier(chemin):
    """Attend l'ecriture du rejeu (tache de fond de l'hote apres rg_host_destroy) ; borne de securite seulement."""
    t0 = time.perf_counter()
    while not os.path.exists(chemin):
        if time.perf_counter() - t0 > BORNE_SECURITE_S:
            return False
        time.sleep(0.25)
    return True


def jouer(b, collecteur, partie, secondes, observer=None, hors_ligne=False):
    """Tick jusqu'a l'etat attendu (simulated_seconds >= secondes, ou fin du rejeu) ; la borne de securite n'est pas un verdict.
    Hors ligne (rejeu a pas fixe) : real_dt = 1/60 s, aucune attente."""
    t0 = time.perf_counter()
    dernier = t0
    images = 0
    while True:
        maintenant = time.perf_counter()
        dt = 1.0 / 60.0 if hors_ligne else max(1e-4, min(0.1, maintenant - dernier))
        dernier = maintenant
        partie.piloter()
        partie.tick(dt)
        images += 1
        if observer:
            observer(partie, images)
        collecteur.appels.update(b.appeles)
        if partie.view.simulated_seconds >= secondes or (hors_ligne and partie.view.replay.ended):
            break
        if maintenant - t0 > BORNE_SECURITE_S:
            raise TimeoutError("borne de securite : %.1f s simulees apres %.0f s" % (partie.view.simulated_seconds, BORNE_SECURITE_S))
        if not hors_ligne:
            time.sleep(0.004)
    return images, time.perf_counter() - t0


# ---------------------------------------------------------------------------------------------------------------
# Rapport
# ---------------------------------------------------------------------------------------------------------------
def observateur(col):
    """Rappel par image : lit la vue (une image sur cinq, et la derniere) ; la lecture ne calcule rien."""
    initial = {"fait": False}

    def appeler(partie, image):
        # Les premiers ticks peuvent preceder la premiere publication de la simulation : la vue n'est alors pas remplie (version 0).
        if not initial["fait"] and partie.view.version != 0:
            initial["fait"] = True
            partie.reglages()
            partie.verifier_versions()
            rg_tampons.lire_repere(partie)
            rg_tampons.lire_descriptions(partie, col)
        rg_tampons.apres_tick(partie, col, image, image % 120 == 0)
        if image % 5 == 0 or partie.view.simulated_seconds >= SECONDES_PARTIE:
            col.observer("frame", partie.view)
    return appeler


def exemptions(donnees):
    return {ig["chemin"][len("export."):]: ig["raison"] for ig in donnees["ignores"] if ig["chemin"].startswith("export.")}


def etats_besoins(donnees, collecteurs, b):
    exemptes = exemptions(donnees)
    res = []
    for partie, col in collecteurs.items():
        for besoin in col.besoins:
            etat, detail = col.verdict(besoin, exemptes)
            res.append({"id": besoin["id"], "etat": etat, "detail": detail, "partie": partie})
    for besoin in donnees["besoins"]:
        if besoin["partie"] not in collecteurs:
            etat = "manque" if besoin["manque"] else ("plan" if besoin["plan"] else "absent")
            res.append({"id": besoin["id"], "etat": etat, "detail": besoin["manque"] or "partie non jouée : " + besoin["partie"], "partie": besoin["partie"]})
    return res


def ecrire_rapport(sortie, b, donnees, collecteurs, parties_jouees, ouverts, extras):
    exemptes = exemptions(donnees)
    appeles = sorted(b.appeles)
    non_appeles = sorted(n for n in b.entetes.exports if n not in b.appeles and n not in exemptes)
    non_classes, invalides, doublons = rg_besoins.verifier(b.entetes, donnees)
    rapport = {
        "version": VERSION_RAPPORT,
        "api": b.appel("rg_api_version"),
        "frame_view": b.appel("rg_frame_view_size"),
        "parties": parties_jouees,
        "besoins": etats_besoins(donnees, collecteurs, b),
        "exports_appeles": appeles,
        "exports_non_appeles": non_appeles,
        "exports_exemptes": exemptes,
        "fichiers_ouverts": list(ouverts),
        "symboles_hors_api": sorted(n for n in b.entetes.exports if not n.startswith("rg_")),
        "jetons_interdits": jetons_interdits(),
        "couverture": non_classes + invalides + doublons,
    }
    rapport.update(extras)
    os.makedirs(sortie, exist_ok=True)
    with open(os.path.join(sortie, "rapport.json"), "w", encoding="utf-8") as f:
        json.dump(rapport, f, ensure_ascii=False, indent=1)
    return rapport


def verifier_besoins():
    """Couverture des vues sans DLL : toute feuille classee, toute lecture resolue."""
    entetes = rg_binding.lire_entetes(INCLUDE)
    donnees = rg_besoins.charger()
    non_classes, invalides, doublons = rg_besoins.verifier(entetes, donnees)
    for c in non_classes:
        print("NON CLASSE " + c)
    for c in invalides:
        print("LECTURE INVALIDE " + c)
    for c in doublons:
        print("DOUBLON " + c)
    print("couverture : %d besoins, %d non classe(s), %d lecture(s) invalide(s)" % (len(donnees["besoins"]), len(non_classes), len(invalides) + len(doublons)))
    return 1 if (non_classes or invalides or doublons) else 0


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--dll")
    ap.add_argument("--sortie", default=os.path.join(RACINE, "artifacts", "reference-client"))
    ap.add_argument("--parties", default="sec")
    ap.add_argument("--liaison", action="store_true")
    ap.add_argument("--verifier-besoins", action="store_true")
    a = ap.parse_args()
    installer_audit()
    if a.verifier_besoins:
        return verifier_besoins()
    if not a.dll:
        ap.error("--dll requis")
    if a.liaison:
        return liaison(a.dll)

    b = rg_binding.Binding.open(a.dll, INCLUDE)
    donnees = rg_besoins.charger()
    racine_temp = tempfile.mkdtemp(prefix="rg-refclient-")
    parties = [p for p in a.parties.split(",") if p]
    collecteurs, extras, jouees = {}, {"parties_detail": {}}, []
    content_root = os.path.join(RACINE, "content")      # simple chemin transmis a l'hote : le client n'y ouvre rien
    code = 0
    try:
        adversaire = None
        chemin_rejeu = None
        for nom in [p for p in parties if p != "rejeu"]:
            col = rg_lectures.Collecteur(donnees, nom)
            collecteurs[nom] = col
            partie = Partie(b, nom, racine_temp, content_root, adversaire=adversaire).ouvrir(pluie=(nom == "pluie"))
            try:
                vehicule_resolu, _ = partie.resoudre()
                adversaire = adversaire or vehicule_resolu
                partie.demarrer()
                partie.lectures_initiales(col)
                fin = SECONDES_ENREGISTREMENT if (nom == "sec" and "rejeu" in parties) else SECONDES_PARTIE
                images, duree = jouer(b, col, partie, fin, observateur(col))
                if nom == "sec":
                    chemin_rejeu = partie.chemin_rejeu()
            finally:
                partie.fermer()
                col.appels.update(b.appeles)      # rg_host_destroy est appele par fermer()
            jouees.append(nom)
            extras["parties_detail"][nom] = {"images": images, "duree_s": round(duree, 1)}
        if "rejeu" in parties:
            col = rg_lectures.Collecteur(donnees, "rejeu")
            collecteurs["rejeu"] = col
            if chemin_rejeu is None:
                extras["rejeu"] = "non joué : chemin du rejeu enregistré absent de l'API"
            elif not attendre_fichier(chemin_rejeu):
                extras["rejeu"] = "non joué : fichier de rejeu non écrit"
            else:
                partie = Partie(b, "rejeu", racine_temp, content_root, rejeu_path=chemin_rejeu).ouvrir()
                try:
                    partie.demarrer()
                    partie.lectures_initiales(col)
                    images, duree = jouer(b, col, partie, SECONDES_PARTIE, observateur(col), hors_ligne=True)
                finally:
                    partie.fermer()
                jouees.append("rejeu")
                extras["parties_detail"]["rejeu"] = {"images": images, "duree_s": round(duree, 1)}
    except Exception as e:      # le rapport est ecrit meme en cas d'echec de partie
        extras["erreur"] = "%s: %s" % (type(e).__name__, e)
        code = 1
    finally:
        rapport = ecrire_rapport(a.sortie, b, donnees, collecteurs, jouees, _ouverts, extras)
        shutil.rmtree(racine_temp, ignore_errors=True)
    print("rapport : %s ; %d besoins, parties %s" % (os.path.join(a.sortie, "rapport.json"), len(rapport["besoins"]), ",".join(jouees)))
    return code


if __name__ == "__main__":
    sys.exit(main())
