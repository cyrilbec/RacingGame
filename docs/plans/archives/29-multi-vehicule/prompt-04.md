# Prompt 04 — Instantané de la piste, du chrono et de la session

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-instantane.md](contrat-instantane.md).

- **Objectif et périmètre** : `TrackWaterState`, `TrackRubberState` et `StageTiming` implémentent `ISimulationStateStore`. `PhysicsSession.SaveState` et `LoadState` suivent l'ordre du contrat (joueur, eau, gomme, chrono ; adversaires au prompt 05).
- **Fichiers de départ** :
  - `src/RacingGame.Physics/Track/TrackWaterState.cs` : constructeur l.38, `Step` l.127, `PublishIfDue` l.357 ;
  - `src/RacingGame.Physics/Track/TrackRubberState.cs` (`Reset` alloue par `Clone` : le `Load` copie dans la grille existante, sans allouer) et `RubberGrid.cs` l.100 ;
  - `src/RacingGame.Session/StageTiming.cs` : champs l.28-36, `Advance` l.41 ;
  - `src/RacingGame.Session/PhysicsSession.cs` l.52-135.
- **Contraintes** : instantanés publiés (`WaterSnapshot`, révision de gomme) remis à jour après `Load` par le chemin de publication existant. Le scénario n'est pas modifié.
- **Scénarios d'itération** : `RG_ONLY=instantané|gomme|eau|Empreinte du solveur` ; fin de prompt : headless complet.
- **Critère de sortie** : les cinq scénarios d'instantané sont verts.
