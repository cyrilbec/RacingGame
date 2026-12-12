# Prompt 08 — Brancher commandes et sorties

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-commandes.md](contrat-commandes.md).

- Objectif : relier les trois commandes aux contrôleurs et publier les sorties dans le contrat de frontière, le tableau de bord et le HUD de Godot, selon le contrat.
- Fichiers de départ : `src/RacingGame.Controls/ControlCatalog.cs` (actions et liaisons par défaut), `src/RacingGame.Host.Contract/HostInput.cs`, `FrameView.Dynamics.cs` et `FrameView.Parity.cs`, `src/RacingGame.Physics/Dashboard/DashboardSignals.cs`, `docs/contrat-client.md`, `docs/replay.md`.
- Membres publics conformes à `RG1003` ; parité de l’API C et des en-têtes générés ; aucun client ne lit les couches internes.
- Relecture d’un rejeu enregistré avant ce plan : identique, nouveaux champs à leur défaut.
- Banc temps réel (`docs/regles-agents.md`, « Validation ») avec l’IndyCar et 31 adversaires ; signaler tout `AVERT` et le confirmer au repos.
- Scénarios d’itération : `RG_ONLY=frontière|architecture|rejeu|contrôles|tableau`.
- Critère de sortie : commandes actives en jeu, sorties visibles au HUD, contrôles de frontière verts, banc résumé.
