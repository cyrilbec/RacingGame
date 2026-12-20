# Prompt 08 — Fantôme : rendu translucide dans les deux clients

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-fantome.md](contrat-fantome.md) (sections « Contrat de frontière » et « Clients »).

- **Objectif** : `FrameView.Ghost` et `GhostVisible` publient la pose du prompt 07 ; Godot et Unreal montrent une copie translucide de la voiture du joueur, sans ombre ni effet, masquée hors contre-la-montre.
- **Fichiers de départ** :
  - `src/RacingGame.Host.Contract/FrameView.cs` (`Opponents`, `OpponentView`), `rg_frame_view.h`, `src/RacingGame.Host/README.md#ajouter-un-champ-à-frameview` ;
  - `GhostLap` (prompt 07) ;
  - Godot : `src/clients/RacingGame.Client.Godot/Vehicle/OpponentVehicleView.cs`, `RacingGameRoot.Presentation.cs` (chargement du véhicule du joueur, `VehicleLivery.Apply`) ;
  - Unreal : `src/clients/RacingGame.Client.Unreal/Source/RacingGame/RacingOpponentPawn.cpp` (`Build`, `BindSurfaceMaterials`, `Present`), `RacingHostSubsystem.cpp`.
- **Règles** :
  - Aucun code propre à un véhicule ; contrôles « frontière » intacts ; `hote-reference.txt` régénéré avec la même vérification des champs anciens qu'au prompt 06.
  - Lancer `./tools/unreal/prepare.ps1` avant le palier Unreal.
- **Scénarios d'itération** :
  - `./tools/test.ps1 -Palier architecture` ;
  - `-Palier e2e -Only HoteReferenceVerify` ;
  - `-Palier godot` et `-Palier unreal`, avec `-Only` sur les tests d'adversaires (noms par grep : `OpponentAlignmentTest` côté Unreal) ;
  - `-Palier unit,architecture`.
- **Critère de sortie** : les tests passent ; les deux clients compilent.
