# Prompt 06 — Pression MF-Tyre 6.1

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-pression.md](contrat-pression.md).

- Objectif : donner à la pression ses effets mécaniques sur les voitures `discreteBrush` : raideur radiale pour l'empreinte et la dynamique verticale, raideurs de carcasse et facteurs de μ. Pour ces voitures, `pressureGrip` cesse d'agir.
- Fichiers de départ :
  - `src/RacingGame.Physics/Components/Tires/TirePressureLaw.cs` ;
  - `src/RacingGame.Physics/VehicleSimulator.TireForces.cs` (`ComputeTireForces`, `pressureGrip`) ;
  - `src/RacingGame.Physics/VehicleSimulator.TangentForces.cs` (`StepTangent`) ;
  - `src/RacingGame.Physics/VehicleSimulator.Kinematics.cs` et `src/RacingGame.Physics/VehicleSimulator.Suspension.cs` (chaque `TireRateNPerMeter`) ;
  - `src/RacingGame.Physics/TireSpatialState.cs` (`PressureBar`) ;
  - `VehicleSimulator.State.cs` (`Reset`, `LoadState`).
- Travail : section « Application dans le solveur » de contrat-pression, avec `_radialRate` et `UpdateRadialRates()` appelé au début du pas. Pour une voiture `brushCarcass`, chaque usage lit exactement le même `float` qu'avant.
- Ne pas modifier `src/RacingGame.Physics.Headless/BrosseDiscretiseeScenarios.cs`, ni ses libellés et seuils. Un seuil faux se signale `Bloqué (échec : …)`.
- Doc : section pression de `docs/tire-model.md` (lois, clés, valeurs « estimation », retrait prévu de `pressureSensitivity`) ; clés de pression dans `src/RacingGame.Physics/README.md` si les clés de `physicsModel` y sont listées.
- Scénarios d'itération : `RG_ONLY=pression :|brosse discrétisée|Empreinte`. Tous les « pression : … » et « brosse discrétisée : … » doivent passer, et `Empreinte` rester inchangé.
- Critère de sortie : ces scénarios en succès, puis commit.
