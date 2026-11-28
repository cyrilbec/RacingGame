# Chantier « fréquence FFB » — index

Orchestrateur : aucun (une session par prompt)

Objectif : physique à 2 000 Hz par défaut dans le jeu, et fréquence d'envoi du FFB réglable dans les options (360, 500 ou 1 000 Hz, 1 000 Hz par défaut).

## Prompt de lancement (à coller dans une nouvelle session)

> Exécute le premier prompt « À faire » de `docs/plans/10-frequence-ffb/index.md`, sur la branche `feature/frequence-ffb`. Lis seulement cet index, le fichier du prompt et les contrats qu'il cite ; `AGENTS.md` fait foi.

## Règles communes

- Branche `feature/frequence-ffb` tirée de `main` à jour, après la fusion du plan 07. Commit en fin de prompt. Validation (`verify-quick`) seulement au dernier prompt ; les autres lancent leurs scénarios ciblés (`RG_ONLY`).
- Aucune allocation par pas ni par envoi FFB (tampons préalloués, pas de LINQ ni de fermeture).
- Scénarios à 400 Hz et FFB à 1 000 Hz : résultats et seuils inchangés ; télémétrie FFB identique au bit près.
- Itération : `$env:RG_ONLY="Fréquence"` avec `dotnet run --project src/RacingGame.Physics.Headless -c Release -- --vehicles src/RacingGame.Client/vehicles`.
- Documentation, par sections ciblées : `docs/force-feedback.md` (« Fréquence de simulation et de traitement », « Base Direct Drive », diagramme « Du contact à la base »), `src/RacingGame.Session/README.md`, `src/RacingGame.Physics.Headless/README.md`.

## Contrats figés

- [contrat-physique.md](contrat-physique.md) : `SimulationRate`, défaut du jeu 2 000 Hz, fréquence de référence 400 Hz (prompt 01).
- [contrat-ffb.md](contrat-ffb.md) : `ForceFeedbackRate`, file de lots, `TryReadSteeringTorqueMean` (prompts 02 à 04).
- [contrat-reglage.md](contrat-reglage.md) : `SimulationConfiguration`, `ControlsHost`, option d'interface (prompt 04).

## Acquis

- Aucun prompt fait pour l'instant.

## Prompts

- [Prompt 01 — Physique à 2 000 Hz par défaut](prompt-01.md) — À faire
- [Prompt 02 — Fréquence FFB et lecture décimée du couple](prompt-02.md) — À faire
- [Prompt 03 — Cadence des travailleurs FFB](prompt-03.md) — À faire
- [Prompt 04 — Options et interface](prompt-04.md) — À faire
- [Prompt 05 — Documentation, validation complète et archivage](prompt-05.md) — À faire
