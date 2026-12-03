# Prompt 20 — Champ de hauteur

Modèle : Sonnet, thinking low

Contrats à lire : [contrat-ombres-lointaines.md](contrat-ombres-lointaines.md).

- Objectif : produire `far_height.bin` pour Imola et Sebring, sans toucher au GLB. Ce prompt ne contient pas de rendu ; c'est le prompt 21 qui l'utilise.
- Fichiers de départ :
  - `tools/capture_track_render.gd` et `tools/capture-track-render.ps1` (prompt 01) : lancement de la scène de jeu avec affichage et choix du circuit ;
  - `src/RacingGame.Client/Track/StageMaterials.cs` : `Descendants` (parcours des `MeshInstance3D`) ;
  - `tools/assetto_corsa/import-ac-track.ps1` : étapes chronométrées, `-ImportGodot` ;
  - `docs/import-circuit-assetto-corsa.md`, section 2 « Étapes ».
- À écrire :
  - `src/RacingGame.Client/Track/FarHeightBaker.cs` : rastérisation et écriture du fichier (contrat) ; aucune dépendance hors du client ;
  - `tools/bake_far_height.gd` et `tools/bake-far-height.ps1 -Stage <id>` : code de retour non nul en cas d'échec, et une ligne de résumé reprise du journal `FARHEIGHT` ;
  - étape « Hauteurs » dans `import-ac-track.ps1` ; ligne ajoutée au tableau des étapes de `docs/import-circuit-assetto-corsa.md`.
- Contrôle de lecture : relire le fichier écrit et vérifier l'en-tête, la taille (`32 + 2·W·H` octets) et la hauteur au centre de la route en `StartStation`. Celle-ci doit égaler, à ±0,3 m, `RoadFrameAt(StartStation).Center.Y` (ou plus si un pont passe au-dessus). Écart : message d'échec.
- Lancer sur Imola et Sebring ; joindre `artifacts/far-height/<id>.png` au compte rendu. Les tribunes, les arbres et le relief doivent s'y reconnaître, sans dôme de ciel en aplat.
- Scénarios d'itération : aucun. Fin de prompt : validation de `AGENTS.md`.
- Critère de sortie : deux fichiers produits et relus ; durée de cuisson par circuit ≤ 120 s.
- Acquis à proposer : W, H, `cell` et durée par circuit ; nombre d'instances exclues ; règle de versionnement appliquée.
