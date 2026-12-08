# Prompt 03 — Détecteur de chocs de roue

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-evenements.md](contrat-evenements.md), [contrat-detecteur-roues.md](contrat-detecteur-roues.md).

- Objectif : `WheelImpactDetector` émet `WheelImpact` (butée, retombée, entrée sur vibreur) dans la file d'événements audio.
- Fichiers de départ : `src/RacingGame.Session/PhysicsSession.cs` (appel après `ChassisImpactDetector`, ~l.398 ; construction des émetteurs voisins comme `_skidEmitter` et `_cabinFilter`) ; `src/RacingGame.Physics/Contracts/PhysicsTelemetry.cs` (`WheelTelemetry` l.54-80 : `SuspensionCompressionMeters`, `SuspensionSpeedMps`, `HasContact`, `Surface`, `ContactPositionMeters`) ; `src/RacingGame.Physics/Contracts/VehicleComponentSpecs.cs` (~l.150-190 : course, butée) ; `src/RacingGame.Physics/VehicleSimulator.cs` (~l.407, signe de la vitesse de suspension, lecture seule) ; `src/RacingGame.Audio/AudioRuntime.cs` (`Update` : `WheelImpact` → `AudioEventKind.WheelImpact`).
- Nouveau fichier `src/RacingGame.Session/WheelImpactDetector.cs`. Tableaux de 4 alloués au constructeur seulement.
- Aucun changement dans `RacingGame.Physics`.
- Scénarios : `WheelImpactScenarios.cs`, `Run("chocs de roue : butée, retombée, vibreur, réfractaire, 400 et 1000 Hz, allocations", …)` près de ~l.498 de `Program.cs` ; les 5 cas du contrat ; plus, si un scénario existant roule sur un vibreur (grep `SurfaceType.Curb` dans `src/RacingGame.Physics.Headless`), un contrôle de bout en bout sur sa session : jamais plus d'un `WheelImpact` par roue et par 0,12 s. Sinon, le noter dans les Acquis sans en créer.
- Ne pas modifier `ChassisImpactScenarios.cs` ni ses seuils ; un seuil faux = `Bloqué (échec : …)`.
- Itération : `RG_ONLY=chocs de roue|chocs de carrosserie|conditionnement audio|vibrations des roues`.
- Critère de sortie : scénarios verts, empreintes physiques inchangées.
