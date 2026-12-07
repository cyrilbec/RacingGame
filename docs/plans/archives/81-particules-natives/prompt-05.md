# Prompt 05 — Godot : émissions des pneus depuis les particules de l'hôte

Modèle : Sonnet, thinking low

Contrats à lire : [contrat-particules.md](contrat-particules.md), [contrat-apparences.md](contrat-apparences.md).

- Objectif : `VehicleTireEmissions` émet chaque `ParticleSpawnView` reçu (position, vitesse, `Scale`, `Seed`) dans le `GpuParticles3D` de son genre, sans plus rien calculer de position ni de vitesse ; ses `ParticleProcessMaterial` sont construits depuis `ParticleLookView` (rendu identique à l'œil : la table reprend les valeurs actuelles).
- Fichiers de départ (Godot, `src/clients/RacingGame.Client.Godot/`) :
  - `Vehicle/VehicleTireEmissions.cs` : `AttachWheel` l.112 (capacités = `CapacityPerEmitter`), `Advance` l.152, `Emit` l.170-230 (à remplacer par une boucle sur les particules du joueur, `Car == 0`, roue = `Wheel`), `Spawn`/`Throw`/`Gauss` l.241-269 (à supprimer), matériaux l.299-365 (à construire depuis la table ; `Expansion`, `Fade`, `Shades` paramétrés par la ligne).
  - `Vehicle/VehicleTireEmissions.Grass.cs` : `GrassThrowSpeed`, `EmitShreds` (à supprimer), `TurfMaterial`, `ShredMaterial` (depuis la table). La teinte (`SetSoilTint`, `SetGrassTint`) reste : déclenchée par `Surface` et `Flags` de la particule.
  - `Vehicle/IVehicleVisualExtension.cs` l.7 : ajouter `ReadOnlySpan<ParticleSpawnView> ParticleSpawns` à `VehiclePresentContext` ; le remplir là où il est construit (`host.Buffers.ParticleSpawns`, comme `RacingGameRoot.cs` l.293).
  - Table des apparences : lue une fois par `IGameSession.ParticleLooks` à la création de la vue du véhicule.
  - Tirages visuels (rotation des mottes, angle des bouffées) : générateur local initialisé par `Seed`.
  - Vérification : `Vehicle/VehicleView.Wheels.cs` l.76 et `tools/godot/verify_tire_emissions.gd` (lancé par `tools/verify.ps1` l.366) : injecter des particules au lieu de compteurs ; mêmes attentes (rien à l'arrêt, fumée à l'avant au blocage, rien après un reset).
- Ne lire ni `Effects.Spawns`, ni `Effects.Styles`, ni `Tyres.Emissions[…].EjectionVelocity` dans ces fichiers. Ces champs restent dans la vue (diagnostic) : la règle « chaque champ de la vue est lu par le client » (scénario « frontière : champs consommés ») est tenue en les affichant dans la ligne de roue du panneau de télémétrie (`Gameplay/FfbTelemetryHud.cs` l.119-121 : nombres par genre, styles, vitesse d'éjection), sans exception dans `ReadElsewhere`.
- Scénarios d'itération : `RG_ONLY=particules :|frontière : champs consommés|frontière : accès` ; script Godot `verify_tire_emissions.gd` seul (commande de `tools/verify.ps1` l.366).
- Critère de sortie : build Godot sans avertissement nouveau, `verify_tire_emissions.gd` vert ; essai en jeu à lister : burnout bitume, sortie gravier et herbe (Porsche 992, Imola).
