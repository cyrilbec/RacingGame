# Prompt 07 — Godot : arbres, imposteurs et nuages au vent

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-publication.md](contrat-publication.md), [contrat-shader.md](contrat-shader.md).

- Objectif : globales `rg_wind`, `rg_wind_scroll` écrites par image ; include `Track/Wind.gdshaderinc` ; tronc et feuilles sur les arbres 3D, imposteurs ; nuages sur le vent publié. Pas de branches, de cartes AC ni d'herbe.
- Fichiers de départ : `Track/Vegetation.gdshader` (bloc `if (wind)` ~l.42), `Track/VegetationImpostor.gdshader` (`vertex`), `Track/VegetationField.cs` (`AssignMaterials` ~l.275), `Gameplay/CloudField.cs`, `RacingGameRoot.cs` (~l.171 et ~l.359), `project.godot` (`[shader_globals]`).
- L'écorce suit le tronc sans frémissement. Les ombres doivent suivre (même `vertex`). Étendre la boîte englobante si des cimes sont rognées.
- Contrôle : étendre `tools/godot/verify_vegetation.gd` : globales présentes, uniformes posés, effet coupé → géométrie d'origine.
- Critère de sortie : build et contrôle verts. — essai en jeu : Sebring, Orage puis Calme ; surveiller traînées et scintillement (FSR2).
