# Prompt 22 — Étalonnage et finition

Modèle : Haiku, thinking medium

Contrats à lire : [contrat-qualite.md](contrat-qualite.md).

- Objectif : donner une couleur d'ensemble cohérente, au sec comme sous la pluie, et une finition d'image discrète. Lignes « 22 » de la table.
- Fichiers de départ :
  - `src/RacingGame.Client/Assembly/WorldEnvironmentBuilder.cs` (`Environment`) ;
  - `src/RacingGame.Client/Assembly/WeatherLook.cs` : `Apply` (~37-51), qui règle `AdjustmentEnabled` et `AdjustmentSaturation` ;
  - `src/RacingGame.Client/Gameplay/MinimalHud.cs` : `CanvasLayer` du HUD (calque par défaut 1).
- LUT (`Assembly/ColorGrade.cs`) :
  - `ImageTexture3D` de 32³ en RGB8, calculée au démarrage, posée dans `Environment.AdjustmentColorCorrection` ;
  - entrée et sortie en valeurs d'affichage (après le tonemapping), identité = coordonnées du texel ;
  - pour une entrée `c`, `lum` = luminance Rec. 709 :
    - contraste : `c = 0,45 + (c − 0,45) × 1,06` ;
    - saturation : `c = lum + (c − lum) × 1,04` ;
    - ombres `× (0,98 ; 1,00 ; 1,03)` pondérées par `1 − smoothstep(0, 0,5, lum)` ;
    - hautes lumières `× (1,03 ; 1,00 ; 0,97)` pondérées par `smoothstep(0,5, 1, lum)`.
  - Résultat limité à [0, 1].
  - `ColorGrade.MaxIdentityError()` : avec tous les paramètres neutres, l'écart max doit être ≤ 1/255. Journal `GRADE identite=<x>` au démarrage.
  - Réglage sur planche : au plus deux retouches des quatre paramètres, valeurs finales notées.
- `WeatherLook.Apply`, si `RenderFeature.ColorGrade` :
  - `AdjustmentEnabled` reste vrai ;
  - `AdjustmentSaturation` = `look.AdjustmentSaturation` si `look.AdjustmentEnabled != 0`, sinon 1,0.
  - Sans cette garde, la LUT disparaîtrait au sec.
- Vignette et grain (`Gameplay/Post/FilmFinish.cs`, si `RenderFeature.FilmFinish`) :
  - `CanvasLayer` de calque −1 : dessiné après la 3D, FSR2 et le tonemapping, sous le HUD ;
  - `ColorRect` plein écran, shader `canvas_item` avec `hint_screen_texture` ;
  - vignette : `r = distance(SCREEN_UV, 0,5) / 0,7071`, couleur `× 1 − 0,15 × smoothstep(0,45, 1, r)` ;
  - grain : `couleur += (hash(SCREEN_UV × taille + frame) − 0,5) × 0,025 × 4 × lum × (1 − lum)`, recalculé à chaque image ;
  - `MouseFilter = Ignore`.
- Scénarios d'itération : aucun. Fin de prompt : validation de `AGENTS.md`.
- Planche (`capture`) : `-Tag 22-etalonnage -Compare 21-ombres-lointaines`, puis `-Tag 22-etalonnage-ultra -Quality Ultra -Compare 21-ombres-lointaines-ultra`. Toutes les vues, au sec et mouillé : teintes plus riches sans dérive de couleur, pluie toujours désaturée, HUD intact.
- Critère de sortie : `gpu_ms` en Haut ≤ 7,0 ; `GRADE identite` ≤ 1/255.
- Acquis à proposer : paramètres de LUT retenus ; `gpu_ms`.
