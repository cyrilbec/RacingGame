# Prompt 08 — Traces de pneus

Modèle : Sonnet, thinking low.

Contrats à lire : [contrat-traces.md](contrat-traces.md), [contrat-calque.md](contrat-calque.md) (mode de décalque retenu).

- Objectif et périmètre : `RacingSkid::MakeQuad` et son test, `ARacingSkidMarks` (anneau de 16 × 2 048 quads), `M_RgSkid`, journal `RG_ROAD traces`. — essai en jeu
- Fichiers de départ : `src/clients/RacingGame.Client.Godot/Track/SkidMark.gdshader` (référence), `src/clients/RacingGame.Client.Godot/Track/SkidMarkRenderer.cs` (l.10, l.42-120, référence), `src/clients/RacingGame.Client.Unreal/Source/RacingGame/RacingHostSubsystem.h` (`TakeSkidPoints`), `RacingGameMode.cpp` (`StartPlay`), `tools/unreal/build_materials.py`.
- Scénarios d'itération : `build.ps1`, `test.ps1` (`RacingGame.Road.Skid`), `build-materials.ps1`. La capture n'a pas de glissade : le contrôle visuel se fait à l'essai en jeu.
- Critère de sortie : test vert ; build et matériaux sans erreur ; essai en jeu à lister : freinage appuyé à Imola, traces visibles, effacées au-delà de 200 m.
