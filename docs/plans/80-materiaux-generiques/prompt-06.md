# Prompt 06 — Unreal : sol herbeux, eau, jets, vent

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-vocabulaire.md](contrat-vocabulaire.md).

- Objectif : gestionnaires `GroundLook` (teinte, luminance maximale, contre-jour sur le matériau d'herbe d'Unreal, `tools/unreal/rg_grass.py`), `WaterSurface` (`Sea`, `Pool`, `Fountain` : matériaux d'eau d'Unreal), `Emitter.WaterJet` (système Niagara créé ou réutilisé), `NodeBehavior.WindSway` (déplacement de sommets par le vent dans le matériau des nœuds cités) ; journal `applied …`.
- Modèle visuel : `GrassCommon.gdshaderinc`, `UrbanWater.gdshader`, `StageMaterials.Water.cs:73`, `StageMaterials.Families.cs:49` (Godot).
- Scénarios d'itération : `RG_ONLY=vocabulaire` ; `tools/unreal/build.ps1`.
- Critère de sortie : tous les types du vocabulaire dans `HANDLERS`.
