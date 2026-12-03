# Prompt 19 — Feuillage animé

Modèle : Sonnet, thinking low

Contrats à lire : [contrat-qualite.md](contrat-qualite.md).

- Objectif : les arbres en plans d'AC bougent au vent et s'éclairent par transparence à contre-jour. Ligne « 19 » de la table.
- Fichiers de départ :
  - `src/RacingGame.Client/Track/StageMaterials.cs` : `ApplyAlphaHash` (prompt 03), `ApplyFamilies` (prompt 18) ;
  - `src/RacingGame.Client/Gameplay/CloudField.cs` (prompt 10) : vent fixe 6 m/s vers l'azimut 45°, à exposer en constante `internal` s'il ne l'est pas ;
  - `src/RacingGame.Client/Track/RoadSurface.gdshader` : liste des uniformes repris du `StandardMaterial3D`.
- Sélection (`StageMaterials.ApplyFoliage`, appelée après `ApplyAlphaHash`, si `RenderFeature.FoliageWind`) :
  - `BaseMaterial3D` en `AlphaHash` ou `AlphaScissor` ;
  - nom vérifiant `(?i)tree|leaf|leaves|foliage|bush|hedge|arbre|pine|palm|oak|veg` ;
  - journal `FEUILLAGE <id> surfaces=<n> materiaux=<noms>`. Un grillage reconnu par erreur est ajouté à une liste d'exclusion dans le code.
- `src/RacingGame.Client/Track/Foliage.gdshader`, `ShaderMaterial` mis en cache par matériau source :
  - reprend albedo, couleur, UV, normale, rugosité et le mode de coupure (`cull_disabled` si le matériau l'était) ;
  - alpha haché (`ALPHA_HASH_SCALE` 1,0) ; en scissor, il garde son seuil ;
  - `BACKLIGHT = albedo × 0,45` ;
  - frémissement : `offset = 0,02 m × bruit(world.xz × 0,7 + TIME × 2,3)`, le long de la normale ;
  - balancement : `offset += dir_vent × 0,08 m × a × sin(TIME × 1,1 + phase)`, avec `phase = hash(floor(world.xz / 6))` ;
  - ancrage `a` : `1 − UV.y` (bas de la texture = pied de l'arbre), si l'examen de deux textures de feuillage par circuit le confirme. Sinon `a = 0` (frémissement seul). Noter le choix.
- Scénarios d'itération : aucun. Fin de prompt : validation de `AGENTS.md`.
- Planche (`capture`) : `-Tag 19-feuillage -Compare 18-familles`, puis `-Tag 19-feuillage-ultra -Quality Ultra -Compare 18-familles-ultra`. Vues `ligne` et `depart` : feuillage plus lumineux à contre-jour, aucun arbre décollé de son pied. Le mouvement et les fantômes FSR2 relèvent de l'essai en jeu (prompt 16).
- Critère de sortie : `gpu_ms` en Haut ≤ 7,0.
- Acquis à proposer : matériaux de feuillage par circuit ; ancrage retenu ; `gpu_ms`.
