# Prompt 03 — Session au pas léger

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-pas-leger.md](contrat-pas-leger.md).

- Objectif et périmètre : partie « Session » du contrat. Les publications restent identiques au bit près.
- Fichiers de départ :
  - `src/RacingGame.Session/PhysicsSession.cs` :
    - `Reset` ~l.250-273 ;
    - `CollectOpponents` ~l.278-283 ;
    - `AdvanceOpponents` ~l.286-301 ;
    - `AdvanceBatch` / `AdvanceCore` ~l.311-387 ;
    - `AdvanceWipers` ~l.405-435 ;
    - `ReadTelemetry` ~l.435 ;
  - `src/RacingGame.Session/OpponentState.cs` (`From` ~l.13) ;
  - `src/RacingGame.Session/SimulationFaultException.cs` (`SimulationHealth` ~l.18-32) ;
  - pour les tests :
    - `src/RacingGame.Physics.Headless/AdversairesScenarios.cs` (`Build` ~l.52, `Bytes` ~l.63) ;
    - `WiperSystemScenarios.cs` (`ConfigureWipers` ~l.314) ;
    - `SimulationFaultScenarios.cs` (décorateur `WatchingSolver` ~l.161).
  - Le sous-agent ne cherche rien d'autre.
- Tests d'abord, dans `PasLegerScenarios.cs` :
  - Libellé : `session : pas léger identique au bit (joueur, 5 adversaires, essuie-glaces, 400, 1 000 et 2 000 Hz)`.
  - Deux sessions identiques. Dans la seconde, chaque solveur est enveloppé dans un décorateur qui n'implémente que `IVehicleSimulation` (chemin de repli, donc comportement d'avant le plan).
  - Pour 3 s de lots, comparer chaque `PublishedStep` :
    - `Vehicle` par `BitHasher.Frame` ;
    - `Opponents` par octets ;
    - `Stage`, `Tick`, `SimulationTimeSeconds`, `Throttle01`, `SteeringWheelAngleRad`, `OpponentCount`.
- Scénarios intouchables : ne pas modifier `AdversairesScenarios.cs`, `SimulationFaultScenarios.cs`, `WiperSystemScenarios.cs`, `fingerprints/` ni leurs seuils. Un seuil faux donne `Bloqué (échec : …)`.
- Scénarios d'itération : `RG_ONLY=pas léger|adversaires|essuie|défaillance|instantané|rejeu|charge à 31` ; fin de prompt : headless complet.
- Acquis proposés : nouveaux membres (`OpponentState.From(in VehicleStepResult)`, surcharge de `FirstNonFinite`) ; `PhysicsSession.cs` en nombre de lignes.
- Critère de sortie : scénario réussi aux trois fréquences ; `charge à 31` à 0 octet ; aucun scénario existant modifié.
