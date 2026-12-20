# Prompt 06 — Affichage de la course dans les deux clients

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-affichage.md](contrat-affichage.md) (sections « Contrat de frontière », « Clients », « Contrôles »).

- **Objectif** : `FrameView.Race` publie les textes du prompt 05 ; Godot et Unreal dessinent les feux, le bandeau, la position, le tour, les écarts et la tour du classement, avec la même disposition.
- **Fichiers de départ** :
  - `src/RacingGame.Host.Contract/FrameView.cs`, `FrameView.Presentation.cs` (`HudView`, `Utf8Text16/32/64`, `HudColor`) ; `src/RacingGame.Host.Native/include/rg_frame_view.h` ; `src/RacingGame.Host/README.md#ajouter-un-champ-à-frameview` ;
  - `src/RacingGame.Host/Presentation/HudPublisher.cs`, `RaceHudComposer` (prompt 05) ;
  - Godot : `src/clients/RacingGame.Client.Godot/Gameplay/MinimalHud.cs` (et ses parties), `RacingGameRoot.Presentation.cs` (`PresentHud`) ;
  - Unreal : `src/clients/RacingGame.Client.Unreal/Source/RacingGame/RacingHud.h/.cpp`, `RacingHudTexts.h/.cpp`, `Tests/HudTextsTest.cpp` ;
  - `tests/RacingGame.EndToEnd.Tests/Hote/HoteReferenceVerify.cs` (`RG_HOTE_REFERENCE=write`).
- **Règles** :
  - Aucun calcul de course dans un client ; contrôles « frontière » intacts.
  - `hote-reference.txt` régénéré : vérifier par script que tous les champs anciens gardent leurs empreintes à chaque image, et le dire dans le compte rendu.
  - Lancer `./tools/unreal/prepare.ps1` avant le palier Unreal.
- **Scénarios d'itération** :
  - `./tools/test.ps1 -Palier architecture` ;
  - `-Palier e2e -Only HoteReferenceVerify` ;
  - `-Palier godot -Only Hud` et `-Palier unreal -Only Hud` (les noms exacts se trouvent par grep sous `tests/godot/` et `Tests/`) ;
  - `-Palier unit,architecture`.
- **Critère de sortie** : les tests passent ; les deux clients compilent ; captures d'écran non exigées (essai en jeu à la finalisation).
