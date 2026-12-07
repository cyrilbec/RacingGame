# Prompt 07 — Air chaud des échappements

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-unreal.md](contrat-unreal.md), [contrat-godot.md](contrat-godot.md).

- Objectif : `ExhaustHaze` dans les deux moteurs : distorsion de l'image dans un cône derrière chaque nœud `Exhaust` du modèle, d'intensité `k` = clamp(0.25 + 0.75 × accélérateur, 0, 1) × (1 si régime > 0, sinon 0) ; nulle si `v` = 0.
- Forme commune : quad orienté vers la caméra (billboard d'axe vertical), 0.35 m × 0.6 m, origine 0.1 m derrière le nœud, axe −Z local du nœud (vers l'arrière) ; déplacement d'UV par bruit animé : amplitude `0.004 × k` (en UV d'écran), fréquence spatiale 18 par mètre, vitesse de montée 1.2 m/s ; fondu sur les bords du quad (lissage 0.15).
- Données : accélérateur et régime lus dans `FrameView` là où le tableau de bord ou l'audio des clients les lisent déjà (rechercher `Throttle` et `Rpm` dans `FrameView.*.cs` et dans chaque client) ; aucune lecture nouvelle hors de `RacingGame.Host.Contract`. Si une donnée manque, `Bloqué (information manquante : champ <nom>)`.
- Godot : `Vehicle/ExhaustHaze.cs`, `Vehicle/exhaust_haze.gdshader` (`spatial`, `unshaded`, `hint_screen_texture`), posé sur chaque nœud `Exhaust` (comme `AddBackfireEffect`, `Vehicle/VehicleView.cs` ~236) ; `case` d'une ligne dans `RenderSettingsApply` ; lignes dans `verify_render_look.gd` (quad présent et visible selon `v`).
- Unreal : `RacingExhaustHaze.h`/`.cpp` (composant attaché au point `Exhaust` du modèle importé, rechercher comment `RacingCarModel.cpp` nomme les nœuds) ; matériau translucide à réfraction généré par `tools/unreal/rg_effects_materials.py` (`M_RgExhaustHaze`, paramètre scalaire `Strength`) ; `case` d'une ligne dans `RacingRenderSettings.cpp` ; `Tests/RenderExhaustTest.cpp` (`RacingGame.Render.Exhaust` : composant créé si `v` = 1, absent si 0).
- Scénarios d'itération : `RG_ONLY=rendu :|frontière : client Godot|frontière : client Unreal|frontière : champs consommés` ; builds des deux clients ; `verify_render_look.gd` ; `build-materials.ps1`, `build.ps1`, `test.ps1`.
- Critère de sortie : contrôles ci-dessus verts ; `ExhaustHaze` absent des manques du garde-fou.
