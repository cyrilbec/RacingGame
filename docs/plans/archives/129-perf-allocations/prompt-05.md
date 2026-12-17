# Prompt 05 — Hôte : enregistreur et image sans allocation

Modèle : Sonnet, thinking high (zéro allocation par image)

Contrats à lire : [contrat-conception.md](contrat-conception.md) (sections A et C).

- Objectif : `UpdateControls` + `Tick` à 0 octet sur 30 s virtuelles, enregistreur de commandes compris ; fichiers de rejeu et pas de simulation inchangés.
- Fichiers de départ : `src/RacingGame.Host/GameHost.Recording.cs` (`PrefilledBlocks`, `PrefillRecorder`, `ServiceRecorder`), `src/RacingGame.Session/Replay/ReplayRecorder.cs` (`Replenish`, `Return`, constante `ReserveCap`, `TryAddBlock`), `src/RacingGame.Host/ControlsService.cs` (`ControlsService.Update`, `DetectDeviceChanges`), `src/RacingGame.Host/ControlsService.Samples.cs` (`RefreshSamples`), `src/RacingGame.Host/GameHost.Tick.cs` (`GameHost.Tick`), `tests/RacingGame.Host.Tests/` (`AllocationsHoteTests`), `src/RacingGame.Harness/RecordingScenarios.cs` (`ZeroAllocationPerStep`, `EmptyReserve` : intouchables).
- Étapes :
  1. Retirer le `Skip` de `Image_sans_allocation_en_regime_etabli` ; rouge attendu.
  2. Préremplissage (section C) : `PrefilledBlocks` calculé depuis la fréquence de la session et `Unsafe.SizeOf<DriverInputs>()` ; `ReserveCap` de `ReplayRecorder` fixé par le préremplissage (paramètre de `Replenish` ou propriété, au choix, sans casser les appelants de `src/RacingGame.Harness/`, `src/RacingGame.DevTools/`, `src/RacingGame.Session/Hosting/SessionComposer.cs`). `GetCommand` et le format de fichier : aucune modification.
  3. Si le test échoue encore, localiser le reste par tranches (`ControlsService.Update`, `GameHost.Tick`, publieurs de `HostFeatures`) et le corriger dans le plus petit changement ; un reliquat qui exige un fichier hors de la liste (`src/RacingGame.Host.Contract/`, `src/RacingGame.Host/Features/` d'un autre plan) : `Bloqué (information manquante)`.
  4. Vérifier que l'empreinte mémoire du préremplissage reste sous 64 Mo et noter dans « Acquis » la valeur de `PrefilledBlocks` à 1 000 Hz et le surcoût mesuré (ms) de `GameHost.Compose`.
- Garde-fou (critère 12) : relever la durée du palier unitaire (`./tools/test.ps1 -Palier unit`, ligne `DUREE`) avant (`git stash` interdit : utiliser la durée du prompt 04 ou un worktree de la base) et après ; si elle augmente de plus de 20 %, ou si un test d'hôte compose sans enregistrement du joueur, limiter le préremplissage de 300 s à l'enregistrement du joueur (valeur réduite sinon) et remesurer.
- Validation : `./tools/test.ps1 -Palier unit,architecture` vert, puis `./tools/test.ps1 -Palier unit -Only RecordingScenarios` (au moins 2 PASS).
- Critère de sortie : `AllocationsHoteTests` actif et vert (0 octet), `RecordingScenarios` verts, aucun `Skip` du plan restant sur cette classe. Commit de `src/RacingGame.Host/`, `src/RacingGame.Session/Replay/` et des tests.
