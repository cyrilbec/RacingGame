# Prompt 06 — Gomme et eau dans le matériau opaque

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-etat-route.md](contrat-etat-route.md), [contrat-uv-route.md](contrat-uv-route.md) (section 5).

- Objectif :
  - uniformes globaux de l'état de route ;
  - `RoadState.gdshaderinc`, `RoadSurface.gdshader`, `RoadStateTextures` et `StageMaterials.ApplyRoad` ;
  - `RubberOverlay` gardé en repli ;
  - eau reflétée par le SSR.
- Fichiers de départ, dans `src/RacingGame.Client/` :
  - `Track/RubberOverlay.cs` (`Present` ~59-87, `Install` ~96-120, `UploadRubber` ~122-137, `UploadWater` ~140-155) ;
  - `Track/RubberOverlay.gdshader` en entier ;
  - `Track/AcMultilayer.gdshader` en entier ;
  - `Track/StageMaterials.cs` (`Apply` ~48-67, `ApplyGrass` ~139-196 comme modèle) ;
  - `RacingGameRoot.cs` : installation du décor et de la surcouche (~94-150) ;
  - `project.godot` (`[shader_globals]`).
- Diagnostic : `RacingGameRoot.SetRenderDebugForVerification(string mode)`.
  - modes `coordonnees` et `classement` → `rg_road_flags.z` ;
  - `coordonnees` lance aussi le contrôle numérique de la section 5 et affiche `ROADUV ecart p95=…`.
- Scénarios d'itération : aucun (client seul). Fin de prompt : validation de `AGENTS.md`.
- Planches (`capture` ; l'utilisateur valide les trois) :
  1. `-Tag 06-coordonnees -Debug coordonnees -State sec -Compare 03-nettete` : bandes régulières, continues d'un maillage à l'autre, sans saut à la ligne de départ ;
  2. `-Tag 06-classement -Debug classement -State sec -Compare 03-nettete` : route en vert, vibreurs en bleu, rien sur les murs ni sous les ponts ;
  3. `-Tag 06-etat-route -Compare 03-nettete`, puis `-Tag 06-etat-route-ultra -Quality Ultra -Compare 03-nettete-ultra` :
     - au sec, gomme et billes à l'identique de la surcouche ;
     - au mouillé, reflets du ciel et du décor dans l'eau stagnante.
- Critère de sortie :
  - `p95 ≤ 0,15 m` sur Imola et Sebring ;
  - surcouche absente quand des matériaux sont reconnus, présente sinon : vérifier en renommant temporairement `road_materials.json`, puis le remettre ;
  - `gpu_ms` en Haut ≤ 7,0.
- Acquis à proposer : noms des uniformes publiés ; `p95` par circuit ; `gpu_ms`.
