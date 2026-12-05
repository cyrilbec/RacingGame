# Prompt 17 — Passages sous les ponts

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-budget.md](contrat-budget.md), [contrat-outils.md](contrat-outils.md).

- Objectif : sous les ponts et le tunnel : obscurité progressive crédible, luminaires allumés, sous-faces détaillées, reflets propres sur route mouillée, aucune fuite de lumière ni pluie sous toiture.
- D'abord relever stations et défauts (vues `tunnel` et `tour*`).
- Moyens : sondes de reflet intérieures, lumières sans ombre en petit nombre (clé `lights` de `materials_look.json` : position, couleur, portée), famille `beton`.
- Fichiers de départ : `Track/RoadReflectionProbes.cs`, `Assembly/WorldEnvironmentBuilder.cs` (~38-80), `Track/FarHeightField.cs`.
- Contrôles : `verify_wet_track.gd` ; vues `tunnel` sec et mouillé.
- Critère de sortie : planche `lb-p17` ; `gpu_ms` dans « Acquis ».
