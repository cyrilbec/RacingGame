# Prompt 01 — Phase de roue publiée et affichée

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-phase.md](contrat-phase.md).

- **Résultat attendu** : les roues 3D tournent avec l'angle `θ` du solveur (interpolé) au lieu d'une intégration propre au client. Elles gardent le même sens et la même vitesse, sans saccade.
- **Fichiers** : `Contracts/VehicleRenderSnapshot.cs`, `Contracts/IVehicleSimulation.cs`, `VehicleSimulator.Readout.cs`, `Session/VehiclePresentationInterpolator.cs`, `Client/Vehicle/VehicleView.Wheels.cs` (+ l'appelant dans `VehicleView.cs`).
- **Scénarios headless** (nouveau fichier `WheelSpinPhaseScenarios.cs`) :
  - interpolation : deux pas à 16 ms d'écart, ω = 240 rad/s. À t = 0,5, l'angle vaut `θ_old + ω·8 ms (mod 2π)` à 1e-4 près. Ce cas échoue avec un `Lerp` direct.
  - solveur : sur une ligne droite à vitesse constante, la variation de `WheelSpinAnglesRad` sur N pas vaut `Σ ω·dt` (mod 2π). Roue bloquée : angle constant.
  - empreinte du solveur inchangée, 0 octet par pas.
- **Hors périmètre** : forme du plat, shader.
- **Sortie** : scénarios ciblés verts (`RG_ONLY`), build Debug du client. Mettre à jour `src/RacingGame.Physics/README.md` (champ publié) et `docs/ARCHITECTURE.md` (« Chemins de présentation »).
- **Essais en jeu** à lister dans le compte rendu : sens et vitesse de rotation inchangés en marche avant et arrière ; aucune saccade à 250 km/h ni au ralenti ; arrêt et redémarrage d'essai sans saut de jante.
