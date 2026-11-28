# Chantier « commandes hors client » — index

Orchestrateur : aucun (une session par prompt)

Objectif : sortir du client Godot vers `RacingGame.Controls` les règles de commande (réglages d'aides du véhicule, conversion des appuis en commande de conduite), testées en headless ; une seule conversion de repère, `CoordinateConverter`. Comportement en jeu inchangé.

## Prompt de lancement (à coller dans une nouvelle session)

> Exécute le premier prompt « À faire » de `docs/plans/11-commandes-hors-client/index.md`, sur la branche `feature/commandes-hors-client`. Lis seulement cet index, le fichier du prompt et les contrats qu'il cite ; `AGENTS.md` fait foi.

## Règles communes

- Branche `feature/commandes-hors-client` tirée de `main` à jour ; commit en fin de prompt.
- Refactorisation pure : mêmes messages affichés (textes testés par `tools/verify_dashboard_display.gd`), même ordre des effets dans une image, empreinte du solveur inchangée. Code déplacé tel quel, sans réécriture des calculs.
- `-HeadlessOnly` ne compile pas le client : tout prompt qui touche `RacingGame.Client` lance aussi `dotnet build src/RacingGame.Client -c Debug`.
- Références nouvelles de `Controls` (`Physics` au prompt 02, `Session` au prompt 03) : `.csproj`, table de `docs/ARCHITECTURE.md` et `ArchitectureScenarios.Graph` dans le même commit.
- Le prompt 04 du plan 10 touche aussi `ControlsHost.cs` (`_Ready`) : en cas de conflit, garder les deux changements.

## Contrats figés

- [contrat-reglages-vehicule.md](contrat-reglages-vehicule.md) : `CockpitAdjustments` (règles pures) et `VehicleSettingsSession` (ex-`CockpitCameraSettings`) dans `Controls` (prompt 02).
- [contrat-commande-conduite.md](contrat-commande-conduite.md) : `DevicePress` déplacé, `DrivingCommandMapper`, `DrivingFrame`, partage avec `ControlsHost` (prompt 03).

## Acquis

- Aucun prompt fait pour l'instant.

## Prompts

- [Prompt 01 — Conversion de repère unique](prompt-01.md) — À faire — indépendant des deux autres
- [Prompt 02 — Réglages du véhicule dans Controls](prompt-02.md) — À faire
- [Prompt 03 — Commande de conduite dans Controls](prompt-03.md) — À faire — après prompt 02 ; dernier prompt du plan
