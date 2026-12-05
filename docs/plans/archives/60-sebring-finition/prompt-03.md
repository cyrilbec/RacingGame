# Prompt 03 — Gains de performance avant ajouts

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-budget.md](contrat-budget.md).

- Objectif : ramener chaque vue `gpu: true` de Sebring à 15,0 ms au plus en Haut, sans dégradation visible, pour financer la suite.
- Méthode : `./tools/godot/perf-ablation.ps1 -Stage sebring -State sec -Quality Haut` (sortie `artifacts/perf-ablation/`), puis agir sur les trois postes les plus chers : distances de niveaux, ombres, herbe, végétation, portée de visibilité des petits objets du GLB (paddock, câbles).
- Fichiers de départ : `src/clients/RacingGame.Client.Godot/Assembly/RenderQualitySettings.cs` (~42-112), `Track/VegetationField.cs`, `Track/GrassBlades.cs`, `Track/StageMaterials.cs`.
- Un réglage propre à Sebring passe par une clé facultative de `materials_look.json` ; autres circuits inchangés. Ultra ne perd rien.
- Critère de sortie : planche `sf-p03` sans différence gênante ; `gpu_ms` avant et après dans « Acquis ». Cible hors d'atteinte : le dire avec le coût par poste, sans bloquer.
