# Prompt 02 — Pas léger du solveur

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-pas-leger.md](contrat-pas-leger.md).

- Objectif et périmètre : partie « Solveur » du contrat. Créer `IVehicleStepSource` et `VehicleStepResult`, puis les implémenter dans `VehicleSimulator`. Ne pas toucher `RacingGame.Session`.
- Fichiers de départ :
  - `src/RacingGame.Physics/Contracts/IVehicleSimulation.cs` (`VehicleFrame` ~l.56-92, `IVehicleSimulation` ~l.95) ;
  - `src/RacingGame.Physics/VehicleSimulator.Contract.cs` (`Step` ~l.52-66) ;
  - `src/RacingGame.Physics/VehicleSimulator.Readout.cs` (`ReadSnapshot` ~l.45-111) ;
  - `src/RacingGame.Physics.Headless/SolverFingerprintScenarios.cs` (`Create` ~l.145, manœuvres ~l.34-81, `BitHasher` ~l.332).
  - Le sous-agent ne cherche rien d'autre.
- Tests d'abord : nouveau fichier `src/RacingGame.Physics.Headless/PasLegerScenarios.cs`, enregistré dans `Program.cs` à côté de l'empreinte (~l.336).
  - Libellé : `pas léger : identique au bit à Step (dix manœuvres de l'empreinte, 400 et 1 000 Hz)`.
  - Deux solveurs avancent en parallèle sur chaque manœuvre : l'un par `Step`, l'autre par `Advance`.
  - À chaque pas :
    - hachage `BitHasher` de `VehicleStepResult.From(stepFrame)` égal à celui du résultat de `Advance` (ajouter à `BitHasher` une méthode pour `VehicleStepResult` si elle manque) ;
    - tous les 50 pas, `BitHasher.Frame` de `ReadFrame()` égal à celui de `stepFrame`.
- Ne pas modifier `fingerprints/solver.json` ni `SolverRevision`. Un écart d'empreinte veut dire que l'ordre des opérations a changé : le corriger, ne jamais régénérer.
- Scénarios d'itération : `RG_ONLY=pas léger|Empreinte du solveur|révision du solveur` ; fin de prompt : headless complet.
- Acquis proposés : chemins et noms exacts (`IVehicleStepSource`, `VehicleStepResult.From`, méthodes privées factorisées).
- Critère de sortie : scénario « pas léger » réussi, empreintes inchangées, 0 octet par pas.
