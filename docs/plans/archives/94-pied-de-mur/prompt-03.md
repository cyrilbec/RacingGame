# Prompt 03 — Bandes de Sebring et Long Beach

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-geometrie.md](contrat-geometrie.md), [contrat-format.md](contrat-format.md).

- Objectif et périmètre : écrire `sebring_wallfoot.json` et `long_beach_wallfoot.json`, générer les deux `content/stages/<id>/wallfoot.json`.
- Murs : tout muret ou barrière posé au sol (béton, glissière pleine, piles de pneus, murs de bâtiment au bord). Ni grillages, ni lisses sur poteaux, ni toiles. Départ : `content/stages/<id>/materials_look.json` (familles `beton`, `pneus`, `crepi`) et `tools/content/trackside/inventory_glb.py` ; chercher aussi les noms sans famille (par exemple `SEBRING_CONCWALLS_*`).
- Réglages : Sebring `widthMeters` [0,35 ; 0,8], `opacity` 0,9, `tone` 0,8 ; Long Beach [0,25 ; 0,6], 0,9, 0,15.
- Contrôle chiffré, sans capture : couverture ≥ 80 % sur chaque circuit ; sur la ligne droite des stands de Sebring (stations autour de la ligne de départ, ± 200 m), muret des stands présent d'un côté sans trou de plus de 5 m. Fichier ≤ 5 Mo.
- Scénarios d'itération : `RG_ONLY="équivalence scène de piste"`.
- Critère de sortie : les deux fichiers générés, deux fois de suite identiques ; chiffres dans le compte rendu.
