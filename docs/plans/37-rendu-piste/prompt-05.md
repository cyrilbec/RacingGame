# Prompt 05 — Cuisson des GLB, import AC refait et Imola traité

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-uv-route.md](contrat-uv-route.md) (sections 3 et 4).

- Préalable : `tools/assetto_corsa/import-ac-track.ps1` doit exister (plan 34 fusionné). Sinon `Bloqué (plan 34 non fusionné)`, sans rien écrire.
- Objectif :
  - `tools/road_uv/bake_road_uv.py` et son test, puis `tools/bake-road-uv.ps1` ;
  - étape ajoutée dans `import-ac-track.ps1`, après l'écriture du GLB et avant le réimport Godot ;
  - **refaire l'import AC complet de Sebring avec cette étape** ;
  - **traiter Imola**.
- Fichiers de départ :
  - `tools/road_uv/road_projection.py` (prompt 04) ;
  - `tools/assetto_corsa/import-ac-track.ps1` ;
  - `docs/import-circuit-assetto-corsa.md` : commande d'import de Sebring, mod `C:\Projets\RacingGame-ressources\ac_tracks\rt_sebring`, en lecture seule ;
  - `tools/sync-assets.ps1` (lignes 1-40).
- Test `tools/road_uv/test_bake_road_uv.py` : un GLB synthétique écrit par le test, avec une boucle fermée de 100 m dont la fixture de repères est faite à la main. Il contient :
  - une bande de route (matériau `ROAD`) ;
  - un carré à 20 m de la route (`GRASS`) ;
  - un tablier à 5 m au-dessus (`BRIDGE`) ;
  - un triangle à cheval sur la station 0.
  - Attendus :
    - `ROAD` vaut `road` ; `GRASS` et `BRIDGE` sont absents ;
    - sentinelle sur `GRASS` ;
    - triangle de couture dupliqué, avec stations ≥ 95 et ≤ 105 ;
    - une seconde cuisson donne un fichier identique ;
    - le GLB relu par le test est valide (longueurs des chunks, alignement).
- Synchronisation : le GLB cuit doit survivre à `sync-assets.ps1`. Lire le sens de la copie, puis cuire la copie source ou resynchroniser, et le noter dans le compte rendu.
- Commits : `road_materials.json` d'Imola est versionné. Celui de Sebring suit la règle du dossier `stages/sebring/` (non versionné aujourd'hui). Aucun GLB, PNG ou JPG.
- Scénarios d'itération : tests unittest de `tools/road_uv` ; fin de prompt : headless complet (`AGENTS.md`).
- Critère de sortie :
  - Imola et Sebring cuits, réimportés par Godot sans erreur ;
  - `road_materials.json` plausible : chaque matériau de route connu est `road`, aucun mur ni tablier ;
  - durées données.
- Acquis à proposer : matériaux `road` et `kerb` par circuit (noms) ; durée de cuisson de Sebring ; sens de synchronisation retenu.
