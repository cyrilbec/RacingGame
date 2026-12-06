# Prompt 14 — Road Atlanta

Modèle : Sonnet, thinking low (circuit et règles décidés).

Contrats à lire : [contrat-lieux.md](contrat-lieux.md).

- Objectif : mettre `road_atlanta` en conformité avec `check_flore.py` : plus de `slash_pine` ni de `live_oak`, essences `loblolly_pine`, `tulip_poplar`, `sweetgum`, `hickory` (prompts 07 à 10) posées selon les règles ; les buissons `scrub` des cartes `alfie_bushes` restent.
- Ordre : 1) corriger les listes d'essences des fichiers `tools/content/trackside/dressing/<id>*.json` (et les clés `rural` de ce fichier s'il y en a) pour n'y garder que des essences autorisées, aux proportions du lieu ; 2) relancer les outils qui écrivent `vegetation.json` à partir de ces fichiers (chercher par `grep` : `place_undergrowth.py`, `place_horizon.py`, commandes de l'étape `bord`/`vegetation` du réimport) ; 3) ajouter la clé `remap` (règles de `contrat-lieux.md`) à `tools/content/assetto_corsa/vegetation/<id>.json`, puis lancer `remap_species.py` ; 4) `python -I tools/content/check_flore.py --stage <id>` : `OK`.
- Les fichiers de `content/stages/<id>/` que git suit sont commités (chemins explicites). Mettre à jour le nombre d'arbres du circuit dans `content/stages/README.md` s'il change.
- Contrôles : `./tools/godot/verify-vegetation.ps1 -Stages <id>` (import Godot fait, GLB présents au magasin) ; aucune capture, aucun PNG ouvert.
- Fichiers de départ : `tools/content/assetto_corsa/vegetation/road_atlanta.json` (`cardRegions` pointent aujourd'hui `slash_pine` : les remplacer par `loblolly_pine`), `tools/content/trackside/dressing/road_atlanta_horizon.json` (clé `rural`), `place_undergrowth.py` (`PINE`, `RING`, `UNDER`, l. 52-69, remplacés par `rural`).
- Critère de sortie : `check_flore.py` `OK` pour `road_atlanta` ; `verify-vegetation.ps1` vert ; commit.
