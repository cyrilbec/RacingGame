# Prompt 04 — Gains de performance avant ajouts

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-budget.md](contrat-budget.md), [contrat-outils.md](contrat-outils.md).

- Objectif : chaque vue `gpu: true` à 15,0 ms au plus en Haut, sans dégradation visible.
- Méthode : `./tools/godot/perf-ablation.ps1 -Stage long_beach -State sec -Quality Haut`, puis agir sur les trois postes les plus chers (appels de dessin des 1 073 matériaux, portée de visibilité des petits objets, ombres, végétation).
- Fichiers de départ : `src/clients/RacingGame.Client.Godot/Assembly/RenderQualitySettings.cs`, `Track/StageMaterials.cs`, `Track/VegetationField.cs`.
- Réglages par clé de `materials_look.json` ; Ultra ne perd rien.
- Critère de sortie : planche `lb-p04` sans différence gênante ; `gpu_ms` avant / après. Cible hors d'atteinte : le dire avec le coût par poste, sans bloquer.
