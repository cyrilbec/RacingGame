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

- Prompt 09 : bilan dans `contexte.md`, empreintes identiques, `verify-quick.ps1` complet OK ; plan archivé.

- Prompt 08 : `Client/Assembly/` (`VehicleAssembler`, `StudioBankLocator`, `WorldEnvironmentBuilder`) ; `VehicleView` en partiels `.Cockpit`, `.Dashboard`, `.Wheels` (blocs déplacés à l'identique) ; `RacingGameRoot` 515 → 382 lignes. `verify-quick.ps1` complet OK ; essais en jeu non faits.
- Prompt 07 : `CockpitCameraSettings` (`Client/Controls/`, accès `ControlsHost.Cockpit`) et `CommandGates` (`RacingGame.Controls`, scénario `VerifyCommandGates`). `PublishDriving` reste au client (dépend de `Session`), en partial `ControlsHost.Driving.cs` ; `ControlsHost.cs` 459 lignes. `-HeadlessOnly` OK (un shard échoué une fois, réussi seul et à la relance) ; Godot et essais en jeu non faits.
- Prompts 03 à 06 : `VehicleSystemsModel`, `PowertrainModel` + `GearboxModel`, `DriverAidsModel`, `AerodynamicsModel` (`Simulation/`) ; état possédé, lecture seule vers le cœur ; freins, différentiels et `ApplyFuelMass` restent dans le cœur. Empreinte identique, 0 octet/pas, headless OK, compilation Client non vérifiée.
- Prompt 02 : `VehicleSpecs.Effective*BrakeTorqueNm` et valeurs par défaut uniques (freinage, limiteur, alarmes thermiques) ; `InternalsVisibleTo` dans le csproj ; `ARCHITECTURE.md` aligné.
- Prompt 01 : empreinte SHA-256 du solveur dans `fingerprints/solver.json` (référence sur `main`, 4402b90).

## Prompts

- [Prompt 01 — Empreinte du solveur au bit près](prompt-01.md) — Fait
- [Prompt 02 — Valeurs par défaut uniques et documentation alignée](prompt-02.md) — Fait
- [Prompt 03 — Systèmes du véhicule : carburant, thermique, trappe](prompt-03.md) — Fait
- [Prompt 04 — Groupe motopropulseur : moteur, boîte, transmission](prompt-04.md) — Fait
- [Prompt 05 — Aides à la conduite : ABS et antipatinage](prompt-05.md) — Fait
- [Prompt 06 — Aérodynamique](prompt-06.md) — Fait
- [Prompt 07 — ControlsHost : réglages de cockpit et commande testable](prompt-07.md) — Fait
- [Prompt 08 — RacingGameRoot et VehicleView : assemblage](prompt-08.md) — Fait
- [Prompt 09 — Bilan, validation complète et archivage](prompt-09.md) — Fait
