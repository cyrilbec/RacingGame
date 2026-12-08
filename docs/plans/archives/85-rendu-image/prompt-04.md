# Prompt 04 — Étalonnage commun (LUT)

Modèle : Sonnet, thinking low

Contrats à lire : [contrat-lut.md](contrat-lut.md), [contrat-unreal.md](contrat-unreal.md), [contrat-godot.md](contrat-godot.md).

- Objectif : `ColorLut` dans les deux moteurs, à partir d'une seule définition.
- Étapes :
  1. `content/look/grading.json` et `tools/look/build_luts.py` (contrat) ; test `tools/look/test_build_luts.py` (Python `unittest`, `python -I`) : cas de référence du contrat et identité relue à 1/255 ; `content/look/luts/diffusion.png`, `film.png` générés et versionnés ; ligne dans l'index de `tools/` (README des outils).
  2. Godot : jonction `look` vers `content/look` dans `tools/content/link-content.ps1` (même forme que `vegetation`) ; `.import` des PNG en `Texture3D` (16 × 1) ; `Look/LookGrade.cs` ; `case HostRenderSetting.ColorLut:` d'une ligne dans `RenderSettingsApply` ; lignes `ColorLut` dans `tools/godot/verify_render_look.gd` (le créer : contrat Godot).
  3. Unreal : `tools/unreal/rg_lut_import.py` appelé par `tools/unreal/build-materials.ps1` ; `RacingLookGrade.h`/`.cpp` (`ApplyGrade`) ; `case` d'une ligne dans `RacingRenderSettings.cpp` ; `Tests/RenderGradeTest.cpp` (`RacingGame.Render.Grade` : choix 1 → `ColorGradingLUT` non nul, 0 → override faux).
- Scénarios d'itération : `RG_ONLY=rendu :|frontière : client Unreal|frontière : client Godot` ; `python -I tools/look/test_build_luts.py` ; build Godot (`dotnet build` du client) ; `verify_render_look.gd` en `--headless` ; `tools/unreal/build-materials.ps1`, `build.ps1`, `test.ps1`.
- Critère de sortie : tests Python, `verify_render_look.gd` et `RacingGame.Render.Grade` verts ; `ColorLut` absent des manques du garde-fou.
