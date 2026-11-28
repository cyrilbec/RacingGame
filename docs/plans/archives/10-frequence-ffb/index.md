# Chantier « fréquence FFB » — index

Orchestrateur : Haiku, thinking low

Objectif : physique à 1 000 Hz par défaut dans le jeu, et fréquence d'envoi du FFB réglable dans les options (360, 500 ou 1 000 Hz, 360 Hz par défaut).

## Prompt de lancement (à coller dans une nouvelle session)

> Orchestre le plan `docs/plans/10-frequence-ffb/index.md` sur la branche `feature/frequence-ffb` : lance chaque prompt « À faire » dans l'ordre de la liste `## Prompts`, chacun dans un sous-agent au modèle de sa ligne `Modèle`. Lis seulement cet index ; `AGENTS.md` fait foi.

## Règles communes

- Branche `feature/frequence-ffb` tirée de `main` à jour, après la fusion du plan 07. Commit en fin de prompt. Validation (`verify-quick`) seulement au dernier prompt ; les autres lancent leurs scénarios ciblés (`RG_ONLY`).
- Aucune allocation par pas ni par envoi FFB (tampons préalloués, pas de LINQ ni de fermeture).
- Scénarios à 400 Hz et FFB à 1 000 Hz : résultats et seuils inchangés ; télémétrie FFB identique au bit près.
- Itération : `$env:RG_ONLY="Fréquence"` avec `dotnet run --project src/RacingGame.Physics.Headless -c Release -- --vehicles src/RacingGame.Client/vehicles`.
- Documentation, par sections ciblées : `docs/force-feedback.md` (« Fréquence de simulation et de traitement », « Base Direct Drive », diagramme « Du contact à la base »), `src/RacingGame.Session/README.md`, `src/RacingGame.Physics.Headless/README.md`.

## Contrats figés

- [contrat-physique.md](contrat-physique.md) : `SimulationRate`, défaut du jeu 1 000 Hz, fréquence de référence 400 Hz (prompt 01).
- [contrat-ffb.md](contrat-ffb.md) : `ForceFeedbackRate`, file de lots, `TryReadSteeringTorqueMean` (prompts 02 à 04).
- [contrat-reglage.md](contrat-reglage.md) : `SimulationConfiguration`, `ControlsHost`, option d'interface (prompt 04).

## Acquis

- Prompt 01 : `ReferenceFrequencyHz` = 400 (scénarios, IA, repli de `default(SimulationRate)`), `DefaultFrequencyHz` = 1 000 (jeu, repli de `ReplayLauncher`) ; fréquences supportées 400/800/1000/2000, 4 000 Hz retiré du moteur ; `SelectableFrequenciesHz` contient 2 000.
- Prompt 01 : files audio via `CabinVibrationQueue.CapacityFor(hz)` et `WiperAudioQueue.CapacityFor(hz)` (10,24 s). Pour mesurer la boucle temps réel, fermer la fenêtre de démarrage (JIT) en appelant `Metrics` une fois avant de mesurer.
- Prompt 01 : cohérence FFB 400/4 000 Hz ramenée à 400 Hz seul pour les efforts longitudinaux (à 2 000 Hz, 0,130 N·m pour un seuil de 0,2).
- Prompt 02 : `ForceFeedbackRate` (360/500/1000, défaut 360) ; `SteeringBatchQueue` de 64 lots avec écrasement du plus ancien (compteur `OverwrittenCount`) ; `TryReadSteeringTorqueMean` vide la file quand la lecture est refusée.
- Prompt 02 : `SteeringTorqueSample.Batches` vaut 1 par défaut ; `Accept` compte `écart de ticks / SubStepsPerBatch − Batches` ; `PhysicsSession.AdvanceBatch` est public pour les scénarios de lecture décimée.
- Prompt 03 : `ForceFeedbackRuntime(..., ffbRate)` expose `EffectiveFrequencyHz` ; hors lots, échéance fixe et `TryReadSteeringTorqueMean` (pas de `WaitForPhysics`). `DirectInputWheelService` prend `batchFrequencyHz` pour l'intervalle de publication.
- Prompt 03 : `Thread.Sleep` est trop grossier pour cadencer le FFB ; le travailleur simulé utilise `WindowsWheelPlatform.CadenceTimer`, thread en priorité `AboveNormal`.
- Prompt 04 : `SimulationConfiguration.LoadForceFeedbackRate` et `Save(ForceFeedbackRate)` conservent les réglages dans `user://simulation.cfg` ; `ControlsHost.SetForceFeedbackRate` alimente le sélecteur `ForceFeedbackFrequency`.
- Prompt 05 : documentation alignée sur une physique par défaut à 1 000 Hz (jusqu’à 2 000 Hz) et une cadence FFB réglable de 360 à 1 000 Hz.

## Prompts

- [Prompt 01 — Physique à 2 000 Hz par défaut](prompt-01.md) — Fait
- [Prompt 02 — Fréquence FFB et lecture décimée du couple](prompt-02.md) — Fait
- [Prompt 03 — Cadence des travailleurs FFB](prompt-03.md) — Fait
- [Prompt 04 — Options et interface](prompt-04.md) — Fait
- [Prompt 05 — Documentation, validation complète et archivage](prompt-05.md) — Fait
