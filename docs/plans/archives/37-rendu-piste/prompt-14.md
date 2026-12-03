# Prompt 14 — Mirage de chaleur

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-post.md](contrat-post.md), [contrat-qualite.md](contrat-qualite.md).

- Objectif : `Gameplay/Post/HeatHazeEffect.cs` et `HeatHaze.glsl`, deuxième effet de `PostChain` : ondulation et reflet du ciel au ras de la route au loin, quand il fait chaud et sec. Ligne « 14 » de la table.
- Fichiers de départ :
  - `src/RacingGame.Client/Gameplay/Post/PostChain.cs` et `CloudShadowEffect.cs` (reconstruction de la position) ;
  - `src/RacingGame.Client/RacingGameRoot.cs` : lecture de `FrameView.Weather` (`AirTemperatureC`, `Look.SunEnergy`, `Look.OffRoadWetness`, `Rain01`).
- Forçage pour la capture : `RacingGameRoot.SetHeatHazeForVerification(float heat)` remplace `heat` calculé. Le script de capture l'appelle avec 1,0 pour l'état `sec` (déjà prévu au prompt 01 par `has_method`).
- Scénarios d'itération : aucun. Fin de prompt : validation de `AGENTS.md`.
- Planche (`capture`) : `-Tag 14-mirage -Compare 13-flou`, puis `-Tag 14-mirage-ultra -Quality Ultra -Compare 13-flou-ultra`.
  - Vue `ligne` au sec : ondulation visible au ras de la route au loin, reflet du ciel ténu.
  - Au mouillé : aucun effet.
  - Vues proches : aucun changement.
- Critère de sortie : surcoût ≤ 0,3 ms en Haut ; `gpu_ms` total ≤ 7,0 ; aucune ondulation dans le cockpit ni sur la voiture proche.
- Acquis à proposer : surcoût mesuré ; constantes finales si elles ont été retouchées (et reportées dans le contrat).
