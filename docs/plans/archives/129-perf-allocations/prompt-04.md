# Prompt 04 — Portes de commande et mappeur sans allocation

Modèle : Sonnet, thinking high (zéro allocation par image, résultats identiques)

Contrats à lire : [contrat-conception.md](contrat-conception.md) (sections A et B).

- Objectif : `DrivingCommandMapper.Map` et `ControlsService.PublishDriving` à 0 octet par image en régime établi, comportement inchangé.
- Fichiers de départ : `src/RacingGame.Controls/DrivingCommandMapper.cs` (`DrivingCommandMapper.Map`, `SortPresses`, `Settings`, `DrivingFrame`), `src/RacingGame.Controls/CommandGates.cs` (`GatePedals`, `HeldGateActions`, `HeldGears`, `ConnectedGearDevices`, `ReleaseUnheld`, `IsBlocked`), `src/RacingGame.Host/ControlsService.Driving.cs` (`PublishDriving`), `src/RacingGame.Host/ControlsService.cs` (`ConfirmGearPosition` : appelant des anciennes surcharges), `tests/RacingGame.Controls.Tests/` (`AllocationsPilotageTests`).
- Étapes :
  1. Retirer le `Skip` de `Mappeur_sans_allocation` ; il doit échouer (rouge) et indiquer l'octet cumulé.
  2. Remplacer dans `Map` : `_gates.GatePedals(...)` (copie de dictionnaires et `ToArray` tant qu'une pédale n'est pas armée : garder ce cas, il peut allouer ; le régime établi, pédales armées, ne doit rien allouer), `CommandGates.HeldGateActions(profile).ToArray()`, `HeldGears` (LINQ, tableau), `ConnectedGearDevices` (nouvel ensemble), les `foreach` sur `profile.Bindings` et `input.Samples` (interfaces), `ControlCatalog.Get(...)` si elle alloue, par des tampons en champs de `DrivingCommandMapper` et des variantes de `CommandGates` qui écrivent dans ces tampons (section B). Utiliser la surcharge `Resolve(…, reuse)` du prompt 03 avec une instance `ResolvedControls` en champ.
  3. Les surcharges existantes de `CommandGates` restent pour `ConfirmGearPosition` et les autres appelants.
  4. Chercher le reste par mesure : si le test échoue encore, isoler la méthode fautive en mesurant par tranches dans un test temporaire (non commité) et corriger jusqu'à 0 octet.
- Ne pas modifier `Resolution_identique_a_la_reference`, ni les tests de `CommandMappingScenarios` (`tests/RacingGame.Controls.Tests/Pilotage/CommandMappingScenarios.cs`) : ils doivent passer tels quels.
- Validation : `./tools/test.ps1 -Palier unit,architecture` vert, avec `Mappeur_sans_allocation` actif.
- Critère de sortie : 0 octet sur les deux profils, tests de commandes inchangés et verts. Commit de `src/RacingGame.Controls/`, `src/RacingGame.Host/ControlsService.Driving.cs` et des tests.
