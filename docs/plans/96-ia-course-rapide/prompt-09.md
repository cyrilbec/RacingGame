# Prompt 09 — Course IA : couloirs, suivi, départ

Modèle : Sonnet, thinking high (débogage de comportement sur plusieurs modules)

Contrats à lire : [contrat-trafic.md](contrat-trafic.md), [contrat-pilote.md](contrat-pilote.md).

- Objectif : `LaneProfiles` et la part de `RaceCraft` qui couvre couloirs candidats, coût, largeur de voiture, suivi à écart minimal, transition latérale et départ aux feux. Le dépassement volontaire et la défense restent au prompt 10 (coût de risque seul ici).
- Fichiers de départ : `src/RacingGame.AI/AiDriver.cs` (`GetCommand`, écart latéral, cible de vitesse), `src/RacingGame.AI/SpeedProfile.cs` (`ComputeInto`), `src/RacingGame.AI/DriverPersona.cs`, `src/RacingGame.Session/Race/TrafficSnapshot.cs`. Nouveaux : `src/RacingGame.AI/LaneProfiles.cs`, `src/RacingGame.AI/RaceCraft.cs`. Sans `Traffic` dans l'observation, `AiDriver` est inchangé au bit près.
- Ne pas modifier `src/RacingGame.Physics.Headless/CourseIaScenarios.cs` ni ses seuils ; un seuil faux = `Bloqué (échec : …)`.
- Scénarios d'itération : `RG_ONLY=course IA : départ|course IA : suivi|course IA : déterminisme|IA pilote|IA force`.
- Critère de sortie : « départ sans contact provoqué », « suivi » et « déterminisme » verts ; 0 allocation par pas ; banc `adversaires : coût` sans `FAIL`.
