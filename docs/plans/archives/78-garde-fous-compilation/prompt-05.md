# Prompt 05 — Zéro octet par Tick

Modèle : Sonnet, thinking high (invariant 0 allocation, pause comprise)

Contrats à lire : [contrat-echecs.md](contrat-echecs.md).

- Objectif : ligne 13 du contrat.
- Mesurer d'abord : instrumenter localement (non commité) `GameHost.Tick` par blocs avec `GC.GetAllocatedBytesForCurrentThread` pour trouver chaque allocation ; noter les octets par source dans le compte rendu.
- Fichiers de départ : `src/RacingGame.Host/GameHost.Tick.cs` (l.63-142, l.228-241), `GameHost.Presentation.cs` (l.15-43), `GameHost.Link.cs` (l.24-50), `src/RacingGame.Controls/ControlsService.cs` (l.130), `ControlsService.Driving.cs` (l.14, l.28), `src/RacingGame.Physics/…/RealtimePhysicsLoop.cs` (l.60).
- Corrections attendues : texte mis en cache et réécrit seulement quand il change (compteur de révision), instantanés par `ref`/`out` dans un tampon réutilisé, pas de `new` de classe ni de fermeture par `Tick`.
- Ne pas modifier les scénarios ni leurs seuils.
- Scénarios d'itération : `RG_ONLY=host gamehost|frontière client factice|adversaires|équivalence gomme|IA roulent|pause couple|lien pause|télémétrie FFB`.
- Fin : banc (`--bench`, un contrôle à la fois, `exclusif machine`) sur les contrôles de cadence de `RacingGame.Host` et `RacingGame.Controls` ; un `AVERT` se signale.
- Critère de sortie : 0 octet par `Tick` dans tous ces contrôles.
