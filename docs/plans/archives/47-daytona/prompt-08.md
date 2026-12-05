# Prompt 08 — Matériaux et planche de rendu

Modèle : Sonnet, thinking low

- Objectif : écrire `content/stages/daytona/materials_look.json`, ajouter les vues de capture de Daytona et produire une planche en préréglage Haut.
- Fichiers de départ : `content/stages/sebring/materials_look.json` (format), `tools/godot/capture_track_views.json` (entrées Sebring ~78), `capture-track-render.ps1`, `docs/import-circuit-assetto-corsa.md` « Cuissons et fichier écrit à la main » (~51-55).
- Familles (béton, métal, pneus) par regex sur les noms de `content/stages/daytona/road_materials.json` et du GLB ; un nom douteux reste hors famille. Contrôle par la ligne `FAMILLES daytona …`.
- Vues : départ, entrée et milieu d'un relevé (stations des « Acquis » du prompt 06), chicane arrière, virage serré de l'infield.
- Une seule planche (`-Stage daytona -State sec -Quality Haut`), regardée une fois ; défauts visibles (texture absente, transparence cassée, route confondue avec un autre matériau) : corriger s'ils tiennent à `materials_look.json`, sinon les lister.
- Ne pas modifier les `StageMaterials*.cs` : tout défaut qui l'exigerait est listé dans le compte rendu.
- Scénarios d'itération : aucun headless.
- Critère de sortie : fichier écrit, planche produite. « Acquis » : ligne `FAMILLES` et défauts restants.
