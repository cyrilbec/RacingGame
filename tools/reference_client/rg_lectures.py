"""Lectures du client de reference : collecte des valeurs d'une vue et verdict par besoin.

Le client lit, il ne combine pas : chaque lecture est un chemin dans une structure de l'en-tete ; le verdict d'un besoin
(`controle`) est qualitatif (fini, non nul, variable, borne, present, texte, appel).
"""
import ctypes
import math

from rg_besoins import jetons, normaliser_visuel


class Statistique:
    def __init__(self):
        self.lu = 0              # nombre de valeurs lues
        self.fini = True
        self.non_nul = False
        self.valeurs = set()
        self.min = math.inf
        self.max = -math.inf
        self.present = False
        self.texte = False

    def ajouter(self, v):
        self.lu += 1
        if v is None:
            v = 0
        if isinstance(v, (bytes, str)):
            if len(v) > 0:
                self.texte = True
                self.present = True
                self.non_nul = True
            return
        if isinstance(v, bool):
            v = int(v)
        if isinstance(v, float):
            if not math.isfinite(v):
                self.fini = False
                return
        if v:
            self.non_nul = True
            self.present = True
        if len(self.valeurs) < 3:
            self.valeurs.add(round(v, 6) if isinstance(v, float) else v)
        if v < self.min:
            self.min = v
        if v > self.max:
            self.max = v


def _scalaire(v):
    return isinstance(v, (int, float, bool, bytes, str)) or v is None


def aplatir(obj):
    """Valeurs scalaires d'un objet ctypes (structure, tableau, scalaire, pointeur) : lecture sans calcul."""
    if isinstance(obj, (int, float, bytes)) or obj is None:
        yield obj
        return
    if isinstance(obj, ctypes.Structure):
        nom = type(obj).__name__
        if nom.startswith("rg_utf8_text"):
            yield bytes(obj.items).split(b"\0", 1)[0]
            return
        for champ, _ in obj._fields_:
            yield from aplatir(getattr(obj, champ))
        return
    if isinstance(obj, ctypes.Array):
        if obj._type_ in (ctypes.c_float, ctypes.c_double, ctypes.c_uint8, ctypes.c_int32, ctypes.c_uint32,
                          ctypes.c_int64, ctypes.c_uint64, ctypes.c_uint16, ctypes.c_int8, ctypes.c_int16):
            yield from obj[:]
            return
        for e in obj:
            yield from aplatir(e)
        return
    if isinstance(obj, ctypes._Pointer):
        yield 1 if bool(obj) else 0
        return
    if isinstance(obj, (ctypes.c_void_p, ctypes.c_char_p)):
        yield 1 if obj.value else 0
        return
    yield 1


def lire_chemin(obj, jts):
    """Descend un chemin de jetons dans l'objet et rend l'objet atteint (indices '[*]' : tous les elements)."""
    if not jts:
        return [obj]
    j, reste = jts[0], jts[1:]
    if j == "[*]":
        res = []
        for e in obj:
            res.extend(lire_chemin(e, reste))
        return res
    return lire_chemin(getattr(obj, j), reste)


class Collecteur:
    """Statistiques par besoin, alimentees par observer(source, objet) et par appel_reussi(export)."""

    def __init__(self, donnees, partie):
        self.partie = partie
        self.besoins = [b for b in donnees["besoins"] if b["partie"] == partie]
        self.stats = {b["id"]: {} for b in self.besoins}     # id -> lecture -> Statistique
        self.par_source = {}
        for b in self.besoins:
            self.par_source.setdefault(b["source"], []).append(b)
        self.appels = {}
        self.json = {}                                       # 'describe_stage' -> dict

    def observer(self, source, obj, jusqua=None):
        """Lit chaque chemin des besoins de la source dans obj."""
        for b in self.par_source.get(source, []):
            for lec in b["lectures"]:
                if source == "vehicle_visual":
                    lec = normaliser_visuel(lec)
                st = self.stats[b["id"]].setdefault(lec, Statistique())
                try:
                    for cible in lire_chemin(obj, jetons(lec)):
                        for v in aplatir(cible):
                            st.ajouter(v)
                except AttributeError:
                    pass

    def observer_json(self, source, document):
        for b in self.par_source.get(source, []):
            for lec in b["lectures"]:
                st = self.stats[b["id"]].setdefault(lec, Statistique())
                st.lu += 1
                if isinstance(document, dict) and lec in document and document[lec] is not None:
                    st.present = True
                    v = document[lec]
                    if not isinstance(v, (list, dict)) or len(v) > 0:
                        st.non_nul = True

    def appel(self, nom, n=1):
        self.appels[nom] = self.appels.get(nom, 0) + n

    def verdict(self, b, exemptes):
        """('ok'|'absent'|'manque'|'plan', detail)."""
        if b["manque"]:
            return "manque", b["manque"]
        if b["plan"]:
            return "plan", "plan " + str(b["plan"])
        ctrl = b["controle"]
        mauvais = []
        for lec in b["lectures"]:
            if b["source"] == "export":
                if lec in exemptes:
                    continue
                if self.appels.get(lec, 0) == 0:
                    mauvais.append("%s jamais appele" % lec)
                continue
            if b["source"] == "road_texture":
                if self.appels.get("rg_host_copy_road_texture", 0) == 0:
                    mauvais.append("rg_host_copy_road_texture jamais appele")
                break
            if b["source"] == "event":
                if lec.startswith("RG_EVENT_") or ctrl == "appel":
                    if self.appels.get("rg_host_next_event", 0) == 0:
                        mauvais.append("file d'evenements jamais videe")
                    break
            st = self.stats[b["id"]].get(normaliser_visuel(lec) if b["source"] == "vehicle_visual" else lec)
            if st is None or st.lu == 0:
                mauvais.append("%s : jamais lu" % lec)
            elif ctrl == "nul" and st.non_nul:
                mauvais.append("%s : non nul" % lec)
            elif ctrl == "fini" and not st.fini:
                mauvais.append("%s : non fini" % lec)
            elif ctrl == "non_nul" and not st.non_nul:
                mauvais.append("%s : toujours nul" % lec)
            elif ctrl == "variable" and len(st.valeurs) < 2:
                mauvais.append("%s : constant" % lec)
            elif ctrl == "present" and not st.present:
                mauvais.append("%s : absent" % lec)
            elif ctrl == "texte" and not st.texte:
                mauvais.append("%s : texte vide" % lec)
            elif ctrl.startswith("borne:"):
                _, a, c = ctrl.split(":")
                if st.min < float(a) or st.max > float(c):
                    mauvais.append("%s : hors borne [%s, %s] : %s a %s" % (lec, a, c, st.min, st.max))
        if mauvais:
            return "absent", " ; ".join(mauvais[:4])
        return "ok", ""
