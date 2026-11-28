# Prompt 03 — Plat dessiné sur le pneu 3D

Modèle : Sonnet, thinking high

Contrats à lire : [contrat-phase.md](contrat-phase.md), [contrat-forme.md](contrat-forme.md).

- **Résultat attendu** : un plat se voit sur la bande du pneu 3D (creux et zone glacée) et revient au contact une fois par tour. À l'arrêt après un blocage, il est posé au sol. Rien ne change sans plat ni quand la déformation est désactivée.
- **Fichiers** : `Physics/Presentation/TireDeformationVisualizer.cs` (calcul de `λ`, retrait dans `Displace`), `Client/Vehicle/TireDeformation.gdshader`, `Client/Vehicle/VehicleTireDeformation.cs`, `VehicleView` (transmission phase et lobes), chargeur du manifeste, `vehicle.schema.json`, `tools/validate_vehicle_schema.py`.
- **Scénarios** (`TireDeformationScenarios.cs`) :
  - lobe à λ = 0 : le sommet bas recule de `gain · profondeur`, un sommet à 3 demi-largeurs n'est pas touché.
  - `λ` suit `φc` : après une rotation de π de `θ`, le lobe passe en haut.
  - HUD (`TireHudProfile`) identique au bit près.
  - manifeste : bornes refusées, défauts appliqués.
  - contrôle de découplage (`rg`) toujours vert.
- **Sortie** : scénarios ciblés (`RG_ONLY`) et build du client. La validation complète, la documentation et les essais en jeu sont au prompt 04.
