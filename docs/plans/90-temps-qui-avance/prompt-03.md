# Prompt 03 — Horloge de séance et rejeu

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-horloge-seance.md](contrat-horloge-seance.md).

- Objectif : `SessionClock`, `SkyStepper` (`src/RacingGame.Frontend/Sky/`), branchement dans `SkyPublisher`, champs de rejeu dans `ReplayConditions` (`src/RacingGame.Session/Replay/`), rejeu qui restaure l'horloge.
- Ne pas modifier `SessionClockScenarios.cs` ni ses attentes ; cas faux = `Bloqué (échec : <cas>)`.
- Déterminisme : aucune lecture d'horloge murale dans l'hôte pour l'instant du ciel ; `SkyStepper` reçoit le temps réel depuis le compteur de présentation déjà utilisé par l'hôte (passé en argument).
- Scénarios d'itération : `RG_ONLY=ciel :|rejeu`.
- Critère de sortie : ces contrôles verts.
