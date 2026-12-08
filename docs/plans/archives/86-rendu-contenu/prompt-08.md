# Prompt 08 — Herbe variée (Godot et Unreal)

Modèle : Sonnet, thinking low

Contrats à lire : [contrat-reglages.md](contrat-reglages.md).

- Objectif : `GrassVariation` dans les deux moteurs, même formule.
- Formule (position monde `p` en mètres, plan horizontal `q`) : `n1 = bruit_valeur(q × 0.05)`, `n2 = bruit_valeur(q × 0.4)`, dans [0, 1] ; à `v` = 1 : couleur = mélange(couleur, (0.62, 0.55, 0.30), 0.35 × n1) × (0.85 + 0.3 × n2) ; hauteur × (0.75 + 0.5 × n1) ; à `v` = 0 : inchangé. `bruit_valeur` : bruit de valeur 2D à interpolation lissée (smoothstep), hachage `fract(sin(dot(i, (127.1, 311.7))) × 43758.5453)`, identique dans les deux shaders.
- Godot : shader des brins de `GrassBlades` (rechercher le `.gdshader` qu'il charge), uniforme `grass_variation` ; `Look/GrassVariation.cs` (pose l'uniforme) ; `case HostRenderSetting.GrassVariation:` d'une ligne dans `RenderSettingsApply` ; lignes dans `tools/godot/verify_render_look.gd` (le créer s'il n'existe pas : un `PASS`/`FAIL` par choix, code de retour non nul en cas d'échec).
- Unreal : matériau des touffes généré par `tools/unreal/rg_grass.py` (WPO ~214 pour la hauteur, couleur) ; scalaire `GrassVariation` de `MPC_RgVegetation` (créée au prompt 07 ; si le prompt 07 n'est pas encore fusionné, ajouter le scalaire à la même collection dans `tools/unreal/rg_materials.py`, la synchro réunit) ; `RacingVegetationLook.cpp` : `ApplyGrassVariation` (fichier partagé avec le prompt 07, fonction distincte) ; `case` d'une ligne dans `RacingRenderSettings.cpp` ; `Tests/RenderGrassTest.cpp` (`RacingGame.Render.Grass`).
- Scénarios d'itération : `RG_ONLY=rendu :|frontière : client Godot|frontière : client Unreal` ; build Godot, `verify_render_look.gd` en `--headless` ; `build-materials.ps1`, `build.ps1`, `test.ps1`.
- Critère de sortie : contrôles verts ; `GrassVariation` absent des manques du garde-fou pour les deux moteurs.
