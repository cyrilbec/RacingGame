# Prompt 13 — Unreal : objets mobiles et morceaux à l'exécution

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-liaison.md](contrat-liaison.md).

- Objectif : acteur `ARacingTracksideDynamic` qui applique à chaque trame les poses de `TracksideObjectPoses` aux maillages importés au prompt 12, masque les instances HISM `replace` et affiche les morceaux au bit cassé, selon le contrat.
- Fichiers de départ : `src/clients/RacingGame.Client.Unreal/Source/RacingGame/RacingHostSubsystem.h` (`GetTracksideBindings` ~30, `TracksideObjectPoses` ~147), `RacingHostSubsystem.cpp` (lecture des liaisons ~194-206, poses ~315-322, remise à zéro ~841), `RacingTrackside.h/.cpp`, table d'import de l'Acquis du prompt 12. Modèle de comportement : `TracksideField.Dynamic.cs` Godot (`Present`, `AddPiece`).
- Conversion de pose : celle déjà faite par l'hôte (`EngineTransform`, unités et axes du moteur) ; aucune conversion supplémentaire.
- Test d'automatisation `RacingGame.Trackside.Dynamic` dans `Source/RacingGame/Tests/` : objet actif suit la pose, morceau masqué puis visible au bit 2, instance HISM `replace` masquée.
- Client : lecture du contrat seulement ; aucune règle de simulation.
- Scénarios d'itération : `tools/unreal/test.ps1` ; fin de prompt : validation `-Client unreal`.
- Critère de sortie : tests verts. — essai en jeu : Unreal, Sebring et Road Atlanta, plot projeté, panneau cassé en morceaux, remise en place au redémarrage.
