# Prompt 01 — Mesure : rejeu à pas fixe

Modèle : Sonnet, thinking medium.

Contrats à lire : [contrat-rejeu.md](contrat-rejeu.md) (« Mesure »).

- Objectif et périmètre : écrire le scénario « natif : rejeu à pas fixe » et conclure (déterministe ou non, écart mesuré) dans les Acquis. Aucune correction de l'hôte ici.
- Fichiers de départ : `src/RacingGame.Physics.Headless/NativeHostScenarios.Api2.cs` (création d'hôte par l'API, `VerifySessionRequest`), scénarios de rejeu existants (recherche de `ReplayFile` dans `src/RacingGame.Physics.Headless/`), `src/RacingGame.Host/ReplayDirector.cs`, `src/RacingGame.Session/RealtimePhysicsLoop.cs` (l.115-119, l.199-209), `docs/replay.md`.
- Scénarios d'itération : `RG_ONLY="natif : rejeu"`.
- Critère de sortie : scénario écrit ; conclusion et écart (première image divergente, écart de position en m) dans les Acquis. S'il passe : prompt 02 marqué « Fait — sans objet ».
