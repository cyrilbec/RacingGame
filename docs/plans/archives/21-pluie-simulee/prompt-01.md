# Prompt 01 — Mesure du budget GPU

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-rendu.md](contrat-rendu.md).

- Objectif : mesurer, avant tout code C#, le surcoût GPU du rendu retenu et fixer la résolution de la carte de hauteur (`TexW`) et la capacité du pool (`Capacity`). Ne rien brancher dans le jeu (prompt 05).
- À écrire : `src/RacingGame.Client/Vehicle/WindscreenDrops.gdshader` et `src/RacingGame.Client/Vehicle/WindscreenGlass.gdshader`, tels que dans le contrat ; `tools/measure_windscreen_gpu.gd` (outil réutilisable, ajouté à l'index `tools/README.md`).
- Fichiers de départ : `tools/verify_rain_render.gd` (mise en place l. 15-60, `SetRainForVerification`, `DriveWindscreen` l. 92, `gpu_ms` l. 143-154) ; lancement d'un script rendu : `tools/verify.ps1` l. 20-36 (`Invoke-GodotTest … -Rendered`, client déjà compilé comme le fait `verify-quick`).
- Script : Porsche, vue intérieure, `SetRainForVerification(0.6)`, `DriveWindscreen(0, 28.93, 40.0)` pour activer le calque actuel ; trouver le `MeshInstance3D` dont `material_overlay.shader.resource_path` finit par `WindscreenRain.gdshader`. Mesures `gpu_ms` :
  - (a) calque retiré (référence) ; (b) calque analytique actuel ;
  - (c) pour N ∈ {2 048, 4 096} et TexW ∈ {1 024, 2 048} : `SubViewport` + `MultiMeshInstance2D` du contrat, N gouttes non recouvrantes (grille jitterée, a ∈ [0,8 ; 3] mm), film aléatoire 0-40 µm en `ImageTexture`, calque `WindscreenGlass.gdshader` (repère vitre = boîte englobante locale du maillage, `model_from_mesh` = identité), tampon et film réécrits à chaque image comme en jeu.
  - Sortie : une ligne `INFO` par mesure, fichier `artifacts/pluie-simulee/gpu.txt`, `PASS` à la fin.
- Règle de choix (pas de jugement) : retenir le couple le plus grand, N d'abord, dont `(c) − (a)` ≤ 0,8 ms (0,2 ms laissés au film et aux envois) ; si (2 048 ; 1 024) dépasse 1,0 ms : `Bloqué (budget GPU : x ms)`, le plan reprend son choix (compute) avec ces chiffres.
- Scénarios d'itération : aucun (pas de C#) ; fin de prompt : headless complet (`AGENTS.md`).
- Critère de sortie : shaders compilés sans erreur dans le journal Godot, mesures écrites, couple retenu. Lignes « Acquis » proposées : `TexW`, `Capacity`, `(a)`, `(b)`, `(c)` retenu (ms).
