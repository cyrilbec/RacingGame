# Prompt 09 — FrameView et son remplissage

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-frameview.md](contrat-frameview.md), [contrat-repere.md](contrat-repere.md).

- Objectif et périmètre : créer `FrameView`, `EngineTransform`, `WheelView`, `Wheels4`, `SkidPointView`, `HostBuffers` et `FrameViewBuilder` dans `src/RacingGame.Host/`. Signature : `FrameViewBuilder.Fill(in VehiclePresentation interpolated, in StageStatus status, long tick, uint attemptId, double simulatedSeconds, in CameraPose camera, EngineCoordinates coordinates, ref FrameView view)`. Adapter les types d'entrée aux noms réels relevés. Pas encore branché à une session (prompt 10).
- Fichiers de départ : `src/RacingGame.Session/PhysicsSession.cs` (`PublishedStep` ~10) ; `src/RacingGame.Session/VehiclePresentationInterpolator.cs` (sortie interpolée) ; `VehicleFrame`, `VehiclePresentation`, `StageStatus` (les trouver par grep `record struct|struct` dans `src/RacingGame.Physics` et `src/RacingGame.Session`) ; `CameraPose` (`src/RacingGame.Frontend/Camera/CameraRig.cs`).
- Pour chaque champ de `FrameView`, noter sa source dans un commentaire `///` d'une ligne. Champ sans source : 0, listé dans le compte rendu, sans rien ajouter au solveur.
- Tests d'abord : scénario « host : frameview » (`src/RacingGame.Physics.Headless/FrameViewScenarios.cs`). Il vérifie :
  - les tailles et l'absence de référence (`RuntimeHelpers.IsReferenceOrContainsReferences`) ;
  - le cas de référence Unreal du contrat ;
  - l'ordre des roues ;
  - `Version` écrit ;
  - 0 octet alloué par `Fill` après chauffe.
- Ne pas modifier les valeurs attendues des contrats ; un cas faux = `Bloqué (échec : …)`.
- Scénarios d'itération : `RG_ONLY=host : frameview` ; fin de prompt : headless complet.
- Critère de sortie : scénario vert, sources de chaque champ documentées.
