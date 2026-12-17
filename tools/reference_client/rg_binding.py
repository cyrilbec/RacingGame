"""Liaison ctypes construite des seuls en-tetes rg_host.h, rg_frame_view.h et rg_keys.h.

Aucun nom de champ, aucune taille, aucune signature n'est ecrit a la main : tout vient des en-tetes.
Le client de reference n'importe rien d'autre du depot.
"""
import ctypes
import os
import re

_SCALAIRES = {
    "int8_t": ctypes.c_int8, "uint8_t": ctypes.c_uint8,
    "int16_t": ctypes.c_int16, "uint16_t": ctypes.c_uint16,
    "int32_t": ctypes.c_int32, "uint32_t": ctypes.c_uint32,
    "int64_t": ctypes.c_int64, "uint64_t": ctypes.c_uint64,
    "float": ctypes.c_float, "double": ctypes.c_double,
    "char": ctypes.c_char, "int": ctypes.c_int,
}

_ORDRE_ENTETES = ("rg_keys.h", "rg_frame_view.h", "rg_host.h")


class ErreurRg(RuntimeError):
    def __init__(self, code, nom, message):
        super().__init__("%s -> %d : %s" % (nom, code, message))
        self.code = code


def _sans_commentaires(texte):
    texte = re.sub(r"/\*.*?\*/", " ", texte, flags=re.S)
    return re.sub(r"//[^\n]*", " ", texte)


class Entetes:
    """Contenu analyse des en-tetes : constantes, structures, signatures, tailles attendues."""

    def __init__(self, dossier_include):
        self.constantes = {}
        self.structures = {}        # nom -> classe ctypes.Structure
        self.champs = {}            # nom -> [(champ, type_c)]
        self.exports = {}           # nom -> (restype_c, [(type_c, nom_param)])
        self.tailles = {}           # nom -> taille attendue (static_assert)
        self.offsets = {}           # (nom, champ) -> offset attendu
        self.callbacks = {}         # nom de champ -> type CFUNCTYPE
        self.rappels = {}           # nom de typedef de rappel -> type CFUNCTYPE
        for nom in _ORDRE_ENTETES:
            with open(os.path.join(dossier_include, nom), encoding="utf-8") as f:
                self._analyser(f.read())

    # --- analyse ---------------------------------------------------------------------------------
    def _analyser(self, texte):
        texte = _sans_commentaires(texte)
        for m in re.finditer(r"^[ \t]*#[ \t]*define[ \t]+(RG_\w+)[ \t]+\(?(-?\d+)\)?[ \t]*$", texte, flags=re.M):
            self.constantes[m.group(1)] = int(m.group(2))
        for m in re.finditer(r"(?:_Static_assert|static_assert|RG_STATIC_ASSERT)\(\s*sizeof\((\w+)\)\s*==\s*(\d+)", texte):
            self.tailles[m.group(1)] = int(m.group(2))
        for m in re.finditer(r"(?:_Static_assert|static_assert|RG_STATIC_ASSERT)\(\s*offsetof\((\w+),\s*(\w+)\)\s*==\s*(\d+)", texte):
            self.offsets[(m.group(1), m.group(2))] = int(m.group(3))
        # structures, dans l'ordre, avec l'etat de #pragma pack
        pack = 0
        pos = 0
        motif = re.compile(
            r"#[ \t]*pragma[ \t]+pack\((push,[ \t]*(\d+)|pop)\)"
            r"|typedef[ \t]+struct[ \t]+(\w+)[ \t]*\{(.*?)\}[ \t]*(\w+)[ \t]*;"
            r"|typedef[ \t]+struct[ \t]+(\w+)[ \t]+(\w+)[ \t]*;", flags=re.S)
        for m in motif.finditer(texte):
            if m.group(1):
                pack = int(m.group(2)) if m.group(2) else 0
            elif m.group(3):
                self._structure(m.group(5), m.group(4), pack)
            elif m.group(6):
                self.structures.setdefault(m.group(7), type(m.group(7), (ctypes.Structure,), {}))
        # types de rappel : typedef <type> (*nom)(params);
        for m in re.finditer(r"typedef[ 	]+(\w[\w 	\*]*?)[ 	]*\(\s*\*\s*(\w+)\s*\)\s*\(([^;{}]*?)\)\s*;", texte):
            self.rappels[m.group(2)] = ctypes.CFUNCTYPE(self._type_c(m.group(1)), *[self._type_c(p[0]) for p in self._params(m.group(3))])
        # exports : RG_API <type> nom(params);  (hors #define)
        sans_directives = re.sub(r"^[ \t]*#.*$", " ", texte, flags=re.M)
        for m in re.finditer(r"\bRG_API\s+([\w\s\*]+?)\s*\b(\w+)\s*\(([^;{}]*?)\)\s*;", sans_directives, flags=re.S):
            self.exports[m.group(2)] = (m.group(1).strip(), self._params(m.group(3)))

    def _params(self, brut):
        brut = brut.strip()
        if brut in ("", "void"):
            return []
        res = []
        for p in brut.split(","):
            p = " ".join(p.split())
            m = re.match(r"^(.*?)(\w+)(\[\d*\])?$", p)
            type_c, nom, tab = m.group(1).strip(), m.group(2), m.group(3)
            if not type_c:       # parametre sans nom : le type est le dernier mot
                type_c, nom = nom, ""
            if tab:
                type_c += "*"
            res.append((type_c, nom))
        return res

    def _structure(self, nom, corps, pack):
        champs = []
        for decl in corps.split(";"):
            decl = " ".join(decl.split())
            if not decl:
                continue
            fp = re.match(r"^(.*?)\(\s*\*\s*(\w+)\s*\)\s*\((.*)\)$", decl)
            if fp:
                ret = fp.group(1).strip()
                champs.append((fp.group(2), ("fn", ret, self._params(fp.group(3)))))
                continue
            mots = [w for w in decl.replace("*", " * ").replace(",", " , ").split() if w != "const"]
            base, reste = mots[0], " ".join(mots[1:])
            for d in reste.split(","):
                md = re.match(r"^((?:\*\s*)*)(\w+)\s*(?:\[(\w+)\])?$", d.strip())
                etoiles = md.group(1).count("*")
                taille = md.group(3)
                if taille is not None and not taille.isdigit():
                    taille = self.constantes[taille]
                champs.append((md.group(2), (base, etoiles, int(taille) if taille is not None else None)))
        self.champs[nom] = champs
        cls = self.structures.get(nom)
        if cls is None:
            cls = type(nom, (ctypes.Structure,), {})
            self.structures[nom] = cls
        if pack:
            cls._pack_ = pack
        cls._fields_ = [(n, self._type_champ(t)) for n, t in champs]

    # --- types -----------------------------------------------------------------------------------
    def _type_base(self, base, etoiles):
        if base == "void":
            return ctypes.c_void_p if etoiles else None
        if base == "char" and etoiles == 1:
            return ctypes.c_char_p
        t = _SCALAIRES.get(base) or self.structures.get(base) or self.rappels.get(base)
        if t is None:
            raise KeyError("type inconnu : " + base)
        for _ in range(etoiles):
            t = ctypes.POINTER(t)
        return t

    def _type_champ(self, t):
        if t[0] == "fn":
            return ctypes.CFUNCTYPE(self._type_c(t[1]), *[self._type_c(p[0]) for p in t[2]])
        base, etoiles, taille = t
        if base == "char" and etoiles == 2:
            r = ctypes.POINTER(ctypes.c_char_p)
        else:
            r = self._type_base(base, etoiles)
        return r * taille if taille is not None else r

    def _type_c(self, texte):
        etoiles = texte.count("*")
        mots = [w for w in re.sub(r"\*", " ", texte).split() if w != "const"]
        base = mots[-1]
        if base == "char" and etoiles == 2:
            return ctypes.POINTER(ctypes.c_char_p)
        return self._type_base(base, etoiles)

    def type_export(self, texte):
        return self._type_c(texte)


class Binding:
    """DLL chargee : exports types, erreurs negatives levees en ErreurRg."""

    def __init__(self, dll_path, dossier_include):
        self.entetes = Entetes(dossier_include)
        self.struct = self.entetes.structures
        self.const = self.entetes.constantes
        self.lib = ctypes.CDLL(dll_path)
        self._fonctions = {}
        self.appeles = {}
        for nom, (ret, params) in self.entetes.exports.items():
            f = getattr(self.lib, nom)
            f.restype = self.entetes.type_export(ret) if ret != "void" else None
            f.argtypes = [self.entetes.type_export(t) for t, _ in params]
            self._fonctions[nom] = (f, ret)

    @classmethod
    def open(cls, dll_path, dossier_include):
        return cls(dll_path, dossier_include)

    def appel(self, nom, *args, brut=False):
        f, ret = self._fonctions[nom]
        r = f(*args)
        # rg_host_render_setting et rg_host_render_setting_effective : -1 (RG_RENDER_AUTO) est une valeur, l'erreur est -2.
        negatif = ret == "int32_t" and r < 0 and not (nom in ("rg_host_render_setting", "rg_host_render_setting_effective") and r == -1)
        if not negatif:
            self.appeles[nom] = self.appeles.get(nom, 0) + 1
        if not brut and negatif and nom != "rg_last_error":
            raise ErreurRg(r, nom, self.derniere_erreur())
        return r

    def derniere_erreur(self):
        tampon = ctypes.create_string_buffer(1024)
        self._fonctions["rg_last_error"][0](tampon, 1024)
        self.appeles["rg_last_error"] = self.appeles.get("rg_last_error", 0) + 1
        return tampon.value.decode("utf-8", "replace")

    def __getattr__(self, nom):
        if nom.startswith("rg_") and nom in self.__dict__.get("_fonctions", {}):
            return lambda *a, **k: self.appel(nom, *a, **k)
        raise AttributeError(nom)

    def verifier_tailles(self):
        """Compare ctypes.sizeof et offsets aux static_assert des en-tetes ; liste des ecarts (vide = bon)."""
        ecarts = []
        for nom, attendu in self.entetes.tailles.items():
            cls = self.struct.get(nom)
            if cls is None:
                ecarts.append("%s : structure inconnue" % nom)
            elif ctypes.sizeof(cls) != attendu:
                ecarts.append("%s : sizeof %d, attendu %d" % (nom, ctypes.sizeof(cls), attendu))
        for (nom, champ), attendu in self.entetes.offsets.items():
            cls = self.struct.get(nom)
            if cls is not None and getattr(cls, champ).offset != attendu:
                ecarts.append("%s.%s : offset %d, attendu %d" % (nom, champ, getattr(cls, champ).offset, attendu))
        taille_dll = self.appel("rg_frame_view_size")
        if taille_dll != ctypes.sizeof(self.struct["rg_frame_view"]):
            ecarts.append("rg_frame_view_size() = %d, sizeof ctypes = %d" % (taille_dll, ctypes.sizeof(self.struct["rg_frame_view"])))
        return ecarts


def lire_entetes(dossier_include):
    """Analyse seule, sans DLL (scenario de couverture des vues)."""
    return Entetes(dossier_include)
