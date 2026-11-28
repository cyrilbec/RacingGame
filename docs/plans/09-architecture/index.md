# Chantier « architecture » — index

Orchestrateur : aucun (une session par prompt)

Objectif : extraire les sous-systèmes de `VehicleSimulator` dans des classes qui possèdent leur état, supprimer les valeurs par défaut dupliquées, découper `ControlsHost`, `VehicleView` et `RacingGameRoot`, réaligner `docs/ARCHITECTURE.md`. Comportement identique au bit près, aucune allocation supplémentaire par pas, API publique inchangée (détail dans [contexte.md](contexte.md)).

## Prompt de lancement (à coller dans une nouvelle session)

> Exécute le premier prompt « À faire » de `docs/plans/09-architecture/index.md`, sur la branche `feature/architecture`. Lis seulement cet index, le fichier du prompt et les contrats qu'il cite ; `AGENTS.md` fait foi.

## Règles communes

- Branche `feature/architecture` depuis `main` à jour ; commits sur cette branche uniquement, chemins explicites.
- **Refactorisation pure** : l'empreinte du prompt 01 reste identique pour chaque véhicule, manœuvre et fréquence. Ne jamais régénérer la référence ; une empreinte différente est un bogue du prompt en cours.
- Ordre des opérations flottantes conservé (déplacer, ne pas réécrire, regrouper ni simplifier ; pas de `float` ↔ `double`). Aucune allocation par pas : `sealed class` créées au `Reset` ou à la construction, tableaux préalloués, ni interface, méthode virtuelle, LINQ ni fermeture dans `Step`.
- API publique de `VehicleSimulator` (`IVehicleSimulation`, `IPhysicsTelemetrySource`) inchangée ; composants `internal` à `RacingGame.Physics`.
- Itération : `$env:RG_ONLY="Empreinte"`.

## Contrats figés

- [contrat-empreinte.md](contrat-empreinte.md) : scénario `SolverFingerprintScenarios`, référence `fingerprints/solver.json` (prompts 01 et 09).
- [contrat-composants.md](contrat-composants.md) : forme d'un composant extrait de `VehicleSimulator` (prompts 03 à 06).

## Acquis

- Prompt 06 : `AerodynamicsModel` (`Simulation/`) possède atmosphère, ouvertures actives, décrochage, accélération latérale précédente et télémétrie aéro ; `Atmosphere`, `Telemetry`, `ActiveAero`, `OpeningCount` en lecture, `SetAtmosphere` appelé par le constructeur `SimulationSetup`. Châssis, specs, état, piste et entrées passés en paramètres à `Compute`/`Configure`/`UpdateArms` ; `AeroLoads`, `AirFlow`, `AeroElement` déplacés en types `internal`. Empreinte identique, 0 octet/pas, `-HeadlessOnly` OK, compilation Client non vérifiée.
- Prompt 05 : `DriverAidsModel` (`Simulation/`) possède ABS (modulateur cyclique par roue) et coupure antipatinage ; pression ABS, fraction de couple et états de cycle en lecture seule. Les couples de frein (`MaxBrakeTorque`, `GetWheelBrakeTorque`) restent dans le cœur. `SteeringCues` inchangé (aucune référence). Empreinte identique, headless OK, compilation Client non vérifiée.
- Prompt 04 : `PowertrainModel` (moteur, limiteur, turbo, démarreur, embrayage/convertisseur, couplage ; `Simulation/PowertrainModel*.cs`) et `GearboxModel` (boîte, séparée car > 500 lignes) possèdent `_engineRpm`, `_engineRunning`, `_engagedGear`, phases de passage, `_previousWheelDriveTorques` ; lecture seule vers le cœur et `Systems`. Différentiels, freins et prédiction de vitesse des roues restent dans `VehicleSimulator.WheelDrive.cs`, appelés par deux délégués créés une fois au constructeur (pas d'interface ni de fermeture). Empreinte identique, 0 octet/pas, `-HeadlessOnly` OK, compilation Client non vérifiée.
- Prompt 03 : `VehicleSystemsModel` (`Simulation/`) possède carburant, températures eau/huile, `PitCap` et la limite de stands ; `ApplyFuelMass` reste dans le cœur (il modifie position, châssis, `_localWheelOffsets`). Pas de trappe dans le code. Empreinte identique, headless OK, compilation Client non vérifiée.
- Prompt 02 : `VehicleSpecs.Effective{Front,Rear}BrakeTorqueNm`, `DefaultFrontBrakeSharePercent` et constantes `DefaultFront/RearBrakeTorqueNm` ; `PitLimiterSpecs.DefaultSpeedLimitKph`, `EngineThermalSpecs.DefaultWaterAlarmC/DefaultOilAlarmC` ; `InternalsVisibleTo` déplacé dans `RacingGame.Physics.csproj` ; `ARCHITECTURE.md` aligné (AI). Headless `-HeadlessOnly` OK, compilation Client non vérifiée (Godot non lancé).
- Prompt 01 : empreinte SHA-256 du solveur (2 véhicules × 400/1 000 Hz × 9 manœuvres, 226 800 pas par véhicule) dans `fingerprints/solver.json`, référence enregistrée sur `main` (4402b90) ; 0 octet alloué par pas.

## Prompts

- [Prompt 01 — Empreinte du solveur au bit près](prompt-01.md) — Fait
- [Prompt 02 — Valeurs par défaut uniques et documentation alignée](prompt-02.md) — Fait
- [Prompt 03 — Systèmes du véhicule : carburant, thermique, trappe](prompt-03.md) — Fait
- [Prompt 04 — Groupe motopropulseur : moteur, boîte, transmission](prompt-04.md) — Fait
- [Prompt 05 — Aides à la conduite : ABS et antipatinage](prompt-05.md) — Fait
- [Prompt 06 — Aérodynamique](prompt-06.md) — Fait
- [Prompt 07 — ControlsHost : réglages de cockpit et commande testable](prompt-07.md) — À faire
- [Prompt 08 — RacingGameRoot et VehicleView : assemblage](prompt-08.md) — À faire
- [Prompt 09 — Bilan, validation complète et archivage](prompt-09.md) — À faire
