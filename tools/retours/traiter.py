"""Traite les retours vocaux d'une session de jeu (format : FORMAT.md, usage : README.md).

python -I tools/retours/traiter.py [--dossier <racine>] [--tous]
python -I tools/retours/traiter.py --marquer-traite <nom> [<nom>...]

Transcrit chaque voix.wav sans texte.txt avec whisper.cpp (hors ligne), puis écrit <racine>/rapport.md et l'affiche.
"""

from __future__ import annotations

import argparse
import json
import os
import re
import subprocess
import sys
import tempfile
import time
from datetime import datetime
from pathlib import Path

FORMAT_VERSION = 1
MARQUE = "traite.txt"
RAPPORT = "rapport.md"
TRANSCRIPTION = "texte.txt"
VOIX = "voix.wav"
COMMANDE_INSTALLATION = "./tools/retours/installer-whisper.ps1"
DEPOT = Path(__file__).resolve().parents[2]

# Invite initiale de whisper : des phrases, qu'il imite mieux qu'une liste. 224 jetons au plus.
INVITE = (
    "Retour d'un pilote sur un jeu de course. Sous-virage en entrée, survirage à la sortie, "
    "le train avant décroche, l'arrière glisse au lever de pied. Le vibreur secoue trop, le retour de force "
    "est mou dans le volant. J'ai raté le point de corde, le point de freinage, la corde et la sortie de virage. "
    "Blocage de roue, patinage, antipatinage, ABS, transfert de charge, appui aéro, adhérence, pression et "
    "température des pneus, rapport engagé, rétrogradage, chicane, épingle, ligne droite, stands, "
    "l'IA, le son du moteur, la saccade à l'image."
)

# Phrases que whisper invente sur un enregistrement sans parole (constaté : silence -> « Amara.org »).
INVENTIONS = re.compile(r"amara\.org|sous-titr\w+ (réalisés?|par)\b|merci d'avoir regardé", re.IGNORECASE)


class TranscriptionImpossible(Exception):
    pass


def racine_retours(environnement=os.environ) -> Path:
    """Même règle que HostPaths.UserDataRoot, plus « retours »."""
    variable = environnement.get("RACINGGAME_USERDATA", "")
    if variable.strip():
        return Path(variable).resolve() / "retours"
    return Path(environnement.get("APPDATA", str(Path.home() / "AppData" / "Roaming"))) / "RacingGame" / "retours"


def dossier_whisper(environnement=os.environ) -> Path:
    variable = environnement.get("RACINGGAME_WHISPER", "")
    if variable.strip():
        return Path(variable)
    return Path(environnement.get("LOCALAPPDATA", str(Path.home() / "AppData" / "Local"))) / "RacingGame" / "whisper"


def trouver_whisper(dossier: Path) -> tuple[Path, Path] | None:
    """(exécutable, modèle), ou None si l'installation est absente. Le modèle medium, s'il est là, prime."""
    executable = dossier / "bin" / "whisper-cli.exe"
    modeles = [dossier / f"ggml-{nom}.bin" for nom in ("medium", "small")]
    modele = next((m for m in modeles if m.is_file()), None)
    return (executable, modele) if executable.is_file() and modele else None


def transcrire_whisper(wav: Path, executable: Path, modele: Path, lancer=subprocess.run) -> str:
    arguments = [
        ("-m", None), (str(modele), "mbcs"), ("-f", None), (str(wav), "mbcs"), ("-l", None), ("fr", None),
        ("-t", None), (str(min(8, os.cpu_count() or 4)), None), ("-nt", None), ("-np", None), ("-sns", None),
        ("--carry-initial-prompt", None), ("--prompt", None), (INVITE, "utf-8"),
    ]
    # Fichier de réponse (« @fichier », un argument par ligne) : sur la ligne de commande, whisper-cli reçoit la page
    # de codes du système et l'invite accentuée lui arriverait fausse. Ici l'invite est en UTF-8, ce que le modèle
    # attend, et les chemins dans la page de codes du système, ce que ses ouvertures de fichiers attendent.
    encodage_chemins = "mbcs" if sys.platform == "win32" else "utf-8"
    with tempfile.TemporaryDirectory() as temporaire:
        reponse = Path(temporaire) / "arguments.txt"
        reponse.write_bytes(
            b"".join(
                texte.encode(encodage_chemins if encodage == "mbcs" else "utf-8") + b"\n"
                for texte, encodage in arguments
            )
        )
        try:
            resultat = lancer([str(executable), f"@{reponse}"], capture_output=True, timeout=600)
        except (OSError, subprocess.TimeoutExpired) as erreur:
            raise TranscriptionImpossible(str(erreur)) from erreur
    texte = " ".join(resultat.stdout.decode("utf-8", errors="replace").split())
    erreurs = resultat.stderr.decode("utf-8", errors="replace")
    # whisper-cli sort avec le code 0 quand il ne peut pas lire le fichier audio.
    if resultat.returncode != 0 or (not texte and "error:" in erreurs):
        lignes = [ligne for ligne in erreurs.splitlines() if ligne.strip()]
        detail = next((ligne for ligne in lignes if "error" in ligne), lignes[-1] if lignes else "")
        raise TranscriptionImpossible(f"code {resultat.returncode} {detail}".strip())
    sans_parole = INVENTIONS.search(texte) or not any(c.isalnum() for c in texte)
    return "" if sans_parole else texte


def git(depot: Path, *arguments: str) -> str | None:
    try:
        resultat = subprocess.run(["git", "-C", str(depot), *arguments], capture_output=True, timeout=60)
    except (OSError, subprocess.TimeoutExpired):
        return None
    return resultat.stdout.decode("utf-8", errors="replace").strip() if resultat.returncode == 0 else None


def etat_depot(depot: Path = DEPOT) -> tuple[str | None, bool]:
    return git(depot, "rev-parse", "HEAD"), bool(git(depot, "status", "--porcelain"))


def lire_contexte(dossier: Path) -> dict:
    contexte = json.loads((dossier / "retour.json").read_text(encoding="utf-8-sig"))
    if not isinstance(contexte, dict) or contexte.get("version") != FORMAT_VERSION:
        raise ValueError(f"version de format inconnue (attendue : {FORMAT_VERSION})")
    return contexte


def transcrire_dossiers(dossiers: list[Path], transcrire) -> dict[Path, str]:
    """Écrit les texte.txt manquants ; renvoie les échecs par dossier."""
    echecs: dict[Path, str] = {}
    for dossier in dossiers:
        voix, sortie = dossier / VOIX, dossier / TRANSCRIPTION
        if sortie.exists() or not voix.is_file():
            continue
        debut = time.monotonic()
        try:
            texte = transcrire(voix)
        except TranscriptionImpossible as erreur:
            echecs[dossier] = str(erreur)
            continue
        provisoire = dossier / (TRANSCRIPTION + ".tmp")
        provisoire.write_text(texte + "\n", encoding="utf-8")
        provisoire.replace(sortie)
        print(f"transcrit en {time.monotonic() - debut:.1f} s : {dossier.name}", file=sys.stderr)
    return echecs


def valeur(contexte: dict, cle: str, format_: str = "{}") -> str:
    brut = contexte.get(cle)
    return "inconnu" if brut is None else format_.format(brut)


def date_lisible(brut) -> str:
    try:
        return datetime.fromisoformat(brut).strftime("%Y-%m-%d %H:%M:%S")
    except (TypeError, ValueError):
        return "inconnue" if brut is None else str(brut)


def fichier(dossier: Path, nom) -> str:
    if not nom:
        return "absent"
    chemin = dossier / nom
    return f"`{chemin}`" if chemin.is_file() else f"absent (`{nom}` attendu)"


def texte_du_retour(dossier: Path, contexte: dict, echec: str | None, installe: bool) -> str:
    sortie = dossier / TRANSCRIPTION
    if sortie.is_file():
        texte = sortie.read_text(encoding="utf-8-sig", errors="replace").strip()
        return texte or "(aucune parole reconnue : écouter la voix)"
    if not (dossier / VOIX).is_file():
        return "(pas de voix : appui court ou pas de micro)"
    if echec:
        return f"non transcrit (échec de whisper : {echec})"
    return "non transcrit" if installe else f"non transcrit (installer whisper : `{COMMANDE_INSTALLATION}`)"


def bloc(dossier: Path, echec: str | None, installe: bool, head: str | None, modifie: bool) -> str:
    traite = " (traité)" if (dossier / MARQUE).exists() else ""
    lignes = [f"## {dossier.name}{traite}", ""]
    try:
        contexte = lire_contexte(dossier)
    except (OSError, ValueError) as erreur:
        return "\n".join(lignes + [f"- **Illisible** : retour.json : {erreur}", f"- Dossier : `{dossier}`", ""])
    commit = contexte.get("commit")
    avertissements = []
    if not commit:
        avertissements.append("commit du jeu inconnu : le code a peut-être changé depuis.")
    elif head is None:
        avertissements.append("HEAD du dépôt illisible : commit du retour non comparé.")
    elif commit != head:
        avertissements.append(f"le commit du retour diffère du HEAD du dépôt ({head[:10]}).")
    if modifie:
        avertissements.append("le dépôt a des modifications non commitées.")
    proches = "; ".join(
        f"n° {valeur(a, 'index')} à {valeur(a, 'distanceMeters', '{:.1f}')} m ({valeur(a, 'speedKmh', '{:.0f}')} km/h)"
        for a in contexte.get("others") or []
    )
    lignes += [
        f"- Date : {date_lisible(contexte.get('createdAt'))}",
        f"- Voiture : {valeur(contexte, 'vehicleId')}",
        f"- Circuit : {valeur(contexte, 'stageId')}",
        f"- Tour : {valeur(contexte, 'lap')}",
        f"- Position le long du circuit : {valeur(contexte, 'stationMeters', '{:.0f} m')}",
        f"- Vitesse : {valeur(contexte, 'speedKmh', '{:.0f} km/h')} (rapport {valeur(contexte, 'gear')})",
        f"- Pas signalé : {valeur(contexte, 'markStep')} (relâché au pas {valeur(contexte, 'releaseStep')}, "
        f"{valeur(contexte, 'simulationHz')} Hz)",
        f"- Voitures proches : {proches or 'aucune'}",
        f"- Commit : {commit or 'inconnu'}",
        *[f"- **Avertissement** : {a}" for a in avertissements],
        f"- Dossier : `{dossier}`",
        f"- Voix : {fichier(dossier, contexte.get('audio'))}",
        f"- Capture : {fichier(dossier, contexte.get('capture'))}",
        f"- Replay : {fichier(dossier, contexte.get('replay'))}",
        "",
        *[f"> {ligne}" for ligne in texte_du_retour(dossier, contexte, echec, installe).splitlines()],
        "",
    ]
    return "\n".join(lignes)


def rapport(racine: Path, tous: bool, transcrire, head: str | None, modifie: bool) -> str:
    """transcrire : fonction (wav) -> texte, ou None si whisper n'est pas installé."""
    entrees = sorted(d for d in racine.iterdir() if d.is_dir()) if racine.is_dir() else []
    dossiers = [d for d in entrees if (d / "retour.json").is_file()]
    echecs = transcrire_dossiers(dossiers, transcrire) if transcrire else {}
    retenus = dossiers if tous else [d for d in dossiers if not (d / MARQUE).exists()]
    titre = "Retours" if tous else "Retours à traiter"
    lignes = [f"# {titre} : {len(retenus)}", "", f"Racine : `{racine}`", ""]
    if not transcrire:
        lignes += [f"Whisper n'est pas installé ; pour transcrire : `{COMMANDE_INSTALLATION}`", ""]
    if len(entrees) > len(dossiers):
        lignes += [f"Dossiers incomplets ignorés (sans retour.json) : {len(entrees) - len(dossiers)}", ""]
    lignes += [bloc(d, echecs.get(d), transcrire is not None, head, modifie) for d in retenus]
    return "\n".join(lignes)


def marquer_traite(racine: Path, noms: list[str], head: str | None) -> int:
    dossiers = [racine / nom for nom in noms]
    inconnus = [d.name for d in dossiers if d.parent != racine or not (d / "retour.json").is_file()]
    if inconnus:
        print(f"Retour introuvable dans {racine} : {', '.join(inconnus)}", file=sys.stderr)
        return 2
    for dossier in dossiers:
        date = datetime.now().astimezone().isoformat(timespec="seconds")
        (dossier / MARQUE).write_text(f"{date}\n{head or 'inconnu'}\n", encoding="utf-8")
        print(f"Marqué traité : {dossier.name}")
    return 0


def main(arguments: list[str] | None = None, transcrire=None, depot: Path = DEPOT) -> int:
    for flux in (sys.stdout, sys.stderr):
        if hasattr(flux, "reconfigure"):
            flux.reconfigure(encoding="utf-8", errors="replace")
    analyseur = argparse.ArgumentParser(description="Transcrit les retours du jeu et en fait le rapport.")
    analyseur.add_argument("--dossier", type=Path, help="racine des retours (défaut : données utilisateur)")
    analyseur.add_argument("--tous", action="store_true", help="inclure les retours déjà traités")
    analyseur.add_argument("--marquer-traite", nargs="+", metavar="NOM", help="marquer des retours comme traités")
    options = analyseur.parse_args(arguments)
    racine = (options.dossier or racine_retours()).resolve()
    head, modifie = etat_depot(depot)
    if options.marquer_traite:
        return marquer_traite(racine, options.marquer_traite, head)
    if transcrire is None:
        installation = trouver_whisper(dossier_whisper())
        if installation:
            executable, modele = installation
            transcrire = lambda wav: transcrire_whisper(wav, executable, modele)
    texte = rapport(racine, options.tous, transcrire, head, modifie)
    if racine.is_dir():
        (racine / RAPPORT).write_text(texte, encoding="utf-8")
    print(texte)
    return 0


if __name__ == "__main__":
    sys.exit(main())
