# Prompt 13 — Daytona, Sebring et Long Beach

Modèle : Sonnet, thinking low (circuits et règles décidés ; seuls des fichiers à ajuster).

Contrats à lire : [contrat-lieux.md](contrat-lieux.md).

- Objectif : mettre `daytona`, `sebring` et `long_beach` en conformité avec `check_flore.py`. Daytona et Sebring : seule la règle `washingtonia → sabal` (peut déjà être appliquée à la main : le remap est alors sans effet). Long Beach : toutes les règles ; essences `canary_palm`, `ficus`, `jacaranda`, `eucalyptus` (prompts 03 à 06) nommées dans les règles, sans que leurs GLB soient nécessaires.
- Ordre : 1) corriger les listes d'essences des fichiers `tools/content/trackside/dressing/<id>*.json` (et les clés `rural` de ce fichier s'il y en a) pour n'y garder que des essences autorisées, aux proportions du lieu ; 2) relancer les outils qui écrivent `vegetation.json` à partir de ces fichiers (chercher par `grep` : `place_undergrowth.py`, `place_horizon.py`, commandes de l'étape `bord`/`vegetation` du réimport) ; 3) ajouter la clé `remap` (règles de `contrat-lieux.md`) à `tools/content/assetto_corsa/vegetation/<id>.json`, puis lancer `remap_species.py` ; 4) `python -I tools/content/check_flore.py --stage <id>` : `OK`.
- Les fichiers de `content/stages/<id>/` que git suit sont commités (chemins explicites). Mettre à jour le nombre d'arbres du circuit dans `content/stages/README.md` s'il change.
- Contrôles : `check_flore.py` seulement ; Godot et `verify-vegetation.ps1` relèvent du prompt 17. Parallèle avec l'autre circuit : ne toucher que les fichiers de ses circuits ; commit de ses seuls chemins.
- Fichiers de départ : `tools/content/assetto_corsa/vegetation/{long_beach,daytona,sebring}.json`, `tools/content/trackside/dressing/long_beach_horizon.json` (listes `species` l. ~22 et ~26), `place_undergrowth.py`.
- Critère de sortie : `check_flore.py` `OK` pour les trois circuits  ; commit.
