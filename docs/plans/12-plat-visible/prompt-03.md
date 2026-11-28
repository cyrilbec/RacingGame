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
- **Sortie** : `./tools/verify-quick.ps1` complet (Godot) ; `-ImportAssets` si le shader l'exige. Documentation :
  - `docs/tire-model.md` : § Plats, retirer la limite « ne se voit pas » ; § Déformation visuelle.
  - `docs/ARCHITECTURE.md` (« Déformation des pneus »).
  - `src/RacingGame.Client/vehicles/README.md`.
- **Fin de plan** : checklist de `docs/plans/README.md` (archive, demande d'essai).
- **Essais en jeu** à lister :
  - blocage franc puis arrêt : plat au sol, visible en vue extérieure ;
  - roulage lent : le plat passe une fois par tour, sans scintillement ;
  - `flatSpotGain` 1 puis 5 : retenir une valeur ;
  - `flatSpotMarking` : marque visible sans paraître peinte ;
  - roue sans plat : rendu identique à avant.
