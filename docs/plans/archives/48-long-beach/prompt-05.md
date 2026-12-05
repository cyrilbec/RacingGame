# Prompt 05 — Matériaux et planche de rendu

Modèle : Sonnet, thinking low

- Objectif : écrire `content/stages/long_beach/materials_look.json`, ajouter les vues de capture de Long Beach et produire une planche en préréglage Haut.
- Fichiers de départ : `content/stages/sebring/materials_look.json` et celui de Daytona (format), `tools/godot/capture_track_views.json` (entrées Sebring et Daytona), `capture-track-render.ps1`, `docs/import-circuit-assetto-corsa.md` « Cuissons et fichier écrit à la main ».
- Familles (béton, métal, pneus, verre des immeubles) par regex sur les noms de `content/stages/long_beach/road_materials.json` et du GLB ; un nom douteux reste hors famille. Contrôle par la ligne `FAMILLES long_beach …`.
- Vues (stations depuis `route.json`) : départ sur Shoreline Drive, épingle (virage 11), fontaine et rond-point, rue étroite entre murs, stand.
- Une seule planche (`-Stage long_beach -State sec -Quality Haut`), regardée une fois ; défauts visibles (texture absente, transparence cassée, route confondue, cartes d'arbres restées visibles, couronnes des palmiers 3D gardés du mod `Tree_Palm_G_001_a.001` et `VEG_Tree_Palm_Top_001_Leaves.001` (transparence)) : corriger s'ils tiennent à `materials_look.json`, sinon les lister.
- Ne pas modifier les `StageMaterials*.cs` : un défaut qui l'exigerait est listé dans le compte rendu.
- Scénarios d'itération : aucun headless.
- Critère de sortie : fichier écrit, planche produite. « Acquis » : ligne `FAMILLES`, chemin de la planche, défauts restants.
