# Prompt 08 — Godot : cartes AC et herbe au vent

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-shader.md](contrat-shader.md).

- Objectif : section « Cartes AC et herbe ».
- Fichiers de départ : `Track/Foliage.gdshaderinc`, `Track/StageMaterials.Foliage.cs` (`ApplyFoliage`, `FoliageAnchorMode`), `Track/GrassBlades.gdshader` (uniforme `wind` ~l.15, usage ~l.59) ; `GrassGround.gdshader` seulement s'il anime l'herbe ; include `Track/Wind.gdshaderinc`.
- Ancrage : au chargement, composantes connexes de chaque surface de feuillage convertie (union des sommets partagés ou confondus), écrire dans une couche libre la hauteur au-dessus du pied et la hauteur de la composante ; ne pas écraser une `UV2` utilisée (sinon `CUSTOM0`). Aucun coût par image ; durée de préparation journalisée.
- Composante de hauteur < 0,5 m : frémissement seul. `anchor_mode` retiré. Effet coupé : surfaces non converties comme aujourd'hui.
- Contrôle : build ; script `verify_vegetation.gd` étendu (une surface convertie d'Imola ou Sebring a des hauteurs non nulles, pied à 0).
- Critère de sortie : vert. — essai en jeu : murs d'arbres sans décollement du sol.
