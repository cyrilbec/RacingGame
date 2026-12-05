# Chantier « details-bord-piste » — index

Orchestrateur : Haiku, thinking low

Objectif : sur un lot de Sebring (stations 980 à 1220 m), des vibreurs à dents identiques à l'image et à la physique, et des pneus, glissières et poteaux détaillés et instanciés, pour au plus +1 ms de GPU.

## Prompt de lancement (à coller dans une nouvelle session)

> /launch-plan 58-details-bord-piste

## Règles communes

- Hors du lot, rien ne change, ni visuel ni physique. Pas d'Unreal ; shaders de sol et `materials*.json` intouchés (plan 52).
- Validation : exception à `AGENTS.md` (consigne utilisateur) : jamais de suite headless complète ni de `verify-quick.ps1`, même au dernier prompt.
- Une seule instance de Godot, de Blender ou de build à la fois : prompts dans l'ordre, sans parallélisme.
- Le GLB de Sebring ne se modifie que par `build-trackside.ps1`, jamais avec `-Store` depuis le worktree.
- Autonomie : aucun essai demandé à l'utilisateur avant la fin ; ressources téléchargées en CC0 seulement.

## Contrats figés

- [contrat-profil.md](contrat-profil.md) : `kerbs.json`, formules des dents, valeurs de référence, API et application au pneu.
- [contrat-glb.md](contrat-glb.md) : fichier de lot, réécriture réversible du GLB, chaîne `build-trackside.ps1`.
- [contrat-objets.md](contrat-objets.md) : bibliothèque `content/trackside/`, `trackside.json`, rendu instancié.

## Acquis

- Prompt 01 : capture Sebring réparée (cause : avertissement stderr fatal sous PS 5.1, Godot appelé en `Continue`). Vues `lot-vibreur`, `lot-pneus`, `lot-glissiere` ajoutées avec `"gpu": true`.
- Prompt 01 : référence 3440×1440, 2e exécution : lot-vibreur 12.77 ms, lot-pneus 20.34 ms, lot-glissiere 12.88 ms ; la 1re exécution est plus lente (réchauffement), à ignorer. Mesurer au moins deux fois.
- Un worktree neuf demande un import Godot (`Godot --headless --import`) avant la capture.
- Prompt 02 : `KerbTeethField.TrySample` (grille 2 m, 0 allocation) donne les 8 valeurs de référence ; `ImportedTrack.KerbTeeth` est lu depuis `kerbs.json` par `StagePackage.Load`.
- Prompt 02 : au coude, la hauteur saute d'environ 2·d·sin(α)·pente ; le test de coude utilise 3° (pas 20°). Les bandes réelles du prompt 04 doivent rester à moins de 3° par point.
- Prompt 02 : échecs « json » (empreinte daytona) et « architecture » (tailles de VehicleSimulator.Tires.cs et VehiclePackageDefinition.cs) déjà présents sur `main` ; acceptés par l'utilisateur.
- Prompt 03 : dents appliquées au solveur (hauteur et normale ajoutées à `TrySampleTireContact`). GT3 R à 80 km/h : pic de charge à 74,0 Hz, 382 N = 13,6 % de la charge moyenne. Sans dents, piste identique au bit. `SolverRevision` 7 → 8.
- Prompt 04 : relevé Sebring (lot 980-1220) : 2 bandes, 117,2 m, 639 triangles de dents, 84,0 m² dans [30 ; 85] (borne relevée par l'utilisateur) ; écart GLB / terrain.bin médiane 0,08 mm, p95 0,09 mm. `build_kerbs.py --frames` demande `artifacts/road-uv/sebring/road_frames.json` (produit par `--road-frames`).
- Prompt 05 : `glb_edit.py` (restauration réversible, deux applications = mêmes octets), Sebring +76 286 triangles, 502 des 639 triangles d'origine retirés ; chaîne 18-25 s. Capture `bord-vibreurs` : aucun trou ni scintillement, GPU +0,3 ms au plus. Dents 8 mm non visibles sur les vues standard : à vérifier en jeu.
- Prompt 06 : `build-trackside-library.ps1` génère `content/trackside/` en 5 s (textures procédurales, aucune source téléchargée). Triangles LOD0 : pneu 792, armco_rail 428, armco_post 168, fence_post 192 (budgets respectés). Les GLB sont gitignorés : `sync-assets.ps1 -Collect` à lancer depuis le dépôt principal.
- Prompt 07 : `trackside.json` 7 012 instances (pneus 6 043, armco_rail 765, armco_post 113, fence_post 91) ; 133 348 triangles d'origine retirés. Écart d'emprise p95 : pneus 0 m, glissières 0,002 m, poteaux 0 m. TYREBARRIERFRONTS et 18 bouts de glissière restent d'origine. `road_materials.json` modifié par le bake, non commité.
- Prompt 08 : `TracksideField` crée 195 MultiMesh pour 7 012 instances (un par objet, cellule 25 m, LOD). `verify_trackside.gd` PASS. GPU 3440×1440 : lot-vibreur 12,79, lot-pneus 20,62, lot-glissiere 13,16 ms (réf. 12,77 / 20,34 / 12,88). Essai en jeu : pneus et glissières à moins de 30 m, transitions LOD, rétroviseurs.
- Prompt 09 : étape `bord` dans `import-ac-track.ps1` (après `controle`, avant `cuisson`) ; `kerbs.json` et `trackside.json` conservés au réimport. Réimport réel de Sebring non lancé : à confirmer au premier réimport.
- Prompt 10 : GPU 3440×1440 sec, moyenne des deux relevés : lot-vibreur 12,85, lot-pneus 20,60, lot-glissière 13,67 ms (réf. 12,77 / 20,34 / 12,88) : tous ≤ +1 ms. Mouillé : 13,06 / 21,10 / 13,09. Essai en jeu restant : dents 8 mm, LOD à 30 m, rétroviseurs, vibreur en pluie.
- Prompt 11 : revue sans défaut de physique ; scénario « dents : revue » ajouté ; `build_kerbs.py` `MAX_SPACING` 0,99 (marge d'arrondi).
- Prompt 12 : `verify_trackside` PASS (7 012 instances), `verify_vegetation` PASS (3 099 arbres), `verify_wet_track` PASS ; capture `bord-final` : GPU lot-vibreur 12,96 / lot-pneus 20,58 / lot-glissière 13,05 ms (réf. 12,77 / 20,34 / 12,88). Suite headless complète et `verify-quick` non lancés (interdit par consigne utilisateur).
- Prompt 03 : échec « host : gamehost » (`lock (` dans `LinkEndpoint.cs`, fichier non modifié) accepté comme préexistant par l'utilisateur, non vérifié par `git stash`.

## Prompts

- [Prompt 01 — Capture Sebring réparée et mesure de référence](prompt-01.md) — Fait
- [Prompt 02 — Champ de dents : profil, lecture et chargement](prompt-02.md) — Fait
- [Prompt 03 — Dents dans le solveur](prompt-03.md) — Fait — dépend de 02 — essai en jeu
- [Prompt 04 — Relevé des vibreurs du lot](prompt-04.md) — Fait — dépend de 02
- [Prompt 05 — Vibreurs visibles dans le GLB](prompt-05.md) — Fait — dépend de 01, 04 — essai en jeu
- [Prompt 06 — Bibliothèque d'objets de bord de piste](prompt-06.md) — Fait
- [Prompt 07 — Placement des objets et retrait des originaux](prompt-07.md) — Fait — dépend de 05, 06
- [Prompt 08 — Affichage Godot des objets](prompt-08.md) — Fait — dépend de 07 — essai en jeu
- [Prompt 09 — Rejeu après réimport](prompt-09.md) — Fait — dépend de 07
- [Prompt 10 — Preuves et réglages du lot](prompt-10.md) — Fait — dépend de 03, 08, 09
- [Prompt 11 — Revue](prompt-11.md) — Fait — dépend de 10
- [Prompt 12 — Finalisation et essai en jeu](prompt-12.md) — Fait — dépend de 11
