# Prompt 22 — Client Unreal : session, lien, affichage, sans clavier

Modèle : Sonnet, thinking low

Contrats à lire : [contrat-natif.md](contrat-natif.md), [contrat-entrees.md](contrat-entrees.md).

- Objectif et périmètre : section « Client Unreal » du contrat natif : `UserDataDir` vide par défaut, `-session=` et `-link=` (dernière partie sans `-session=`), qualité et mode d'affichage appliqués, `QuitRequested`, suppression de `RacingKeyboard.cpp/.h` et des appels retirés, `DefaultInput.ini` sans bascule de plein écran ; nouveaux exports chargés par `RacingHostApi` ; test d'automatisation `RacingGame.Host.SessionPath` sur le modèle de `RacingGame.Host.Lifecycle`.
  - Résultat attendu : lancé par le launcher, Unreal démarre la requête en plein écran sans bordure ; Échap → launcher ; Reprendre → Unreal au premier plan.
- Fichiers de départ : `src/RacingGame.Unreal/Source/RacingGame/` (`RacingHostSettings.h`, `RacingHostSubsystem.cpp` ~42-75, `RacingHostApi.h/.cpp`, `RacingKeyboard.cpp/.h`, `Tests/HostLifecycleTest.cpp`, `Tests/HostAlignmentTest.cpp`), `src/RacingGame.Unreal/Config/DefaultGame.ini`, `DefaultInput.ini` (~64-65), `src/RacingGame.Host.Native/include/rg_host.h`.
- Validation : `./tools/native/publish-host.ps1`, `./tools/unreal/build.ps1`, `./tools/unreal/test.ps1` (tous les `RacingGame.*` verts) ; Unreal introuvable → `Bloqué (Unreal absent)`, ne pas contourner. Aucun scénario headless.
- Critère de sortie : build et tests Unreal verts ; essai en jeu : partie Godot (Porsche 911 GT3 Cup, Imola) en cours, Unreal lancé depuis le launcher (Mercedes-AMG GT3, Imola, qualité Bas) ; les deux tournent ; Échap dans chacun ouvre le launcher sur le bon moteur.
