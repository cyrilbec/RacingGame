# Prompt 24 — Lumière et ombres de contact

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-budget.md](contrat-budget.md), [contrat-materiaux.md](contrat-materiaux.md).

- Objectif (clé `look`, Sebring) : plus de blanc brûlé autour du soleil ni sur le béton ; ombres de contact sous objets, véhicules et pneus ; reflets cohérents sur vitres, peinture et route mouillée.
- Fichiers de départ : `Assembly/WorldEnvironmentBuilder.cs` (tonemap AgX ~38, exposition 1,3 ~39, SSAO ~42-56, auto-exposition ~74-80), `RenderQualitySettings.cs` (~95-112), `Track/RoadReflectionProbes.cs`, `Track/FarHeightField.cs` (recuire `far_height.bin` : `tools/godot/bake-far-height.ps1 -Stage sebring`).
- Ultra : SDFGI et rayons les plus longs. Ciel, nuages et météo intouchés.
- Contrôles : `verify_wet_track.gd`, `verify_vehicle.gd` ; histogramme de `ciel` et `beton-ligne` (part de pixels à 255 avant et après) ; Imola identique.
- Critère de sortie : planche `sf-p24` sec et mouillé ; valeurs retenues et `gpu_ms` dans « Acquis ».
