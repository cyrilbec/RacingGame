# Prompt 09 — Godot : phares, feux, tableau de bord et circuit

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-feux-voitures.md](contrat-feux-voitures.md), [contrat-eclairage-circuits.md](contrat-eclairage-circuits.md), [contrat-vue-nuit.md](contrat-vue-nuit.md).

- Objectif : feux du joueur et des adversaires d'après `LampsView` et le bloc `lamps` ; tableau de bord ; lumières, appareils et émissifs de circuit d'après `night_lights.json` quand `TrackLightsOn` vaut 1 ; tous les émissifs × `EmissiveScale`.
- Fichiers de départ (client Godot) : `Vehicle/VehicleView.Wheels.cs` (l.244-255), `Vehicle/VehicleView.cs` (l.51, l.365-368), `Vehicle/OpponentVehicleView.cs` (l.10-27), `Vehicle/VehicleDashboardLights.cs`, `Vehicle/VehicleView.Dashboard.cs` (l.25), `Assembly/WorldEnvironmentBuilder.cs` (`AddUnderpasses` l.137-203, modèle des lumières de circuit). Code neuf : `Vehicle/VehicleLamps.cs`, `Track/NightLights.cs`.
- Adversaires sans bit 4 : lentilles émissives et halo au sol (décalque additif) sans lumière. Ombre : un seul phare du joueur, si le réglage 42 (`HeadlightShadows`) est actif.
- Pluie : vérifier que le sol mouillé reflète les phares (SSR existant) ; ne rien régler hors de ce plan.
- Scénarios : `RG_ONLY=frontière` (les champs lus par Godot doivent y apparaître) ; compilation C#.
- Critère de sortie : compilation verte. Essai : Long Beach 23:00, peloton de 20, sec puis pluie.
