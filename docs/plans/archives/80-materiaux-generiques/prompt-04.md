# Prompt 04 — Unreal : matériaux, lumières, détail, qualité

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-vocabulaire.md](contrat-vocabulaire.md).

- Objectif : gestionnaires `HANDLERS` de l'import (`tools/unreal/rg_ground_import.py`, `tools/unreal/import_content.py` l.39-97, l.482-488) pour `MaterialOverride` (mode alpha, seuil, rugosité, spéculaire, double face, ombres, filtrage anisotrope), `PunctualLight` (`PointLight`, sans ombre si demandé), `NodeBehavior.KeepFullDetail` (Nanite et LOD automatiques désactivés), `MinQuality` (niveau de scalabilité), `VegetationLook` ; chaque gestionnaire journalise `applied …`.
- Lancer l'import Unreal d'une spéciale en ligne de commande si `tools/unreal/` le permet sans ouvrir l'éditeur ; sinon `tools/unreal/build.ps1` seul et le noter.
- Scénarios d'itération : `RG_ONLY=vocabulaire` ; `tools/unreal/build.ps1`.
- Critère de sortie : ces types présents dans `HANDLERS` ; build Unreal vert.
