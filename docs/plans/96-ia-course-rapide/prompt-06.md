# Prompt 06 — Contrôle de course : grille, feux, tours, classement

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-course.md](contrat-course.md).

- Objectif : `RaceSettings`, `GridSpawns.Race`, `RaceStart`, `RaceTracker`, `RoadAlignment.ProjectNear`, `RaceStatus` dans `PublishedStep`, câblés dans `PhysicsSession` quand `SessionCompositionRequest.Race` n'est pas null. Sans course : identique au bit près.
- Fichiers de départ : `src/RacingGame.Session/Hosting/SessionComposer.cs` (requête ~16, adversaires ~67-85), `src/RacingGame.Session/Hosting/GridSpawns.cs` (`Behind`), `src/RacingGame.Session/PhysicsSession.cs` (`AdvanceCore` ~68, joueur ~418), `src/RacingGame.Session/StageTiming.cs` (franchissement ~145), `src/RacingGame.Session/PublishedStep.cs`, `src/RacingGame.Physics/Track/RoadAlignment.cs` (`Project` ~62). Nouveau dossier `src/RacingGame.Session/Race/`. Le frein forcé avant le vert s'applique aux commandes du joueur et des adversaires, à un seul endroit.
- Scénarios (nouveau `src/RacingGame.Physics.Headless/CourseScenarios.cs`), pilotes scriptés (gaz constant ou `AiDriver` sans persona), circuit `sebring` :
  - « course : projection locale » : `ProjectNear` = `Project` sur 1 000 points de la route.
  - « course : grille » : 12 emplacements, joueur en 5, positions conformes au contrat à 1 cm.
  - « course : feux » : 5 feux à 1 s, vert dans [0,5 ; 2,5] s après le 5e, même graine = même instant ; aucune voiture n'avance avant le vert malgré gaz à fond.
  - « course : tours et classement » : 3 voitures, 2 tours ; ordre, tours, écarts cohérents ; damier puis `Finished`.
  - « course : abandon » : voiture garée → abandon à 30 s, classée dernière.
  - « course : sans course identique » : la pratique avec adversaires donne la même empreinte qu'avant.
- Scénarios d'itération : `RG_ONLY=course :|adversaires`.
- Critère de sortie : scénarios verts, 0 allocation par pas conservée ; banc `adversaires : coût` sans `FAIL`.
