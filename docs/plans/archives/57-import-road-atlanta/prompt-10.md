# Prompt 10 — Dernier correctif de recette (L4, buissons)

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-regles.md](contrat-regles.md).

La recette (prompt 06, deuxième passage) refuse la ligne visuelle L4 : les buissons `alfie_bushes` sortent en cônes gris lisses et mouchetures gris-blanc (sec-tour03, sec-tour06, mouille-tour06). Rapport : `artifacts/ac-validation/road_atlanta/recette.md`, image `recette2-buissons.png`. Décision de l'arbitre : `contexte.md`. C'est le dernier correctif sur L4.

Hypothèse unique : le gris est le reflet spéculaire du `StandardMaterial3D` importé (spéculaire par défaut, cartes double face vues en rasant, à contre-jour). La texture est vert sombre (moyenne des texels opaques RVB 35, 40, 24) : un éclairage diffus ne peut pas en tirer un gris neutre.

Résultat attendu : buissons vert sombre en Haut et en Ultra sur `road_atlanta`. Aucun changement de rendu des circuits livrés (clé facultative, absente de leurs dossiers).

1. Reproduire par la mesure de la recette, avec un script temporaire dans `artifacts/ac-validation/road_atlanta/buissons/` : pose de tour06 (station fraction 0,458), Haut, sec, arbres 3D masqués. Pixels de buisson = ceux qui changent quand `alfie_bushes` est masqué ; gris clair = luminance > 90 et écart RVB < 30. Attendu avant correctif : environ 12 %, soit un échec du critère « 1 % au plus ».
2. Isoler : même mesure avec la seule `MetallicSpecular = 0` sur ce matériau (alpha haché inchangé).
3. Critère atteint : clé facultative `matte` (regex de matériaux) dans `materials_look.json`, lue par `SurfaceFamilies`, appliquée par `StageMaterials` avant les passes d'alpha et de feuillage, avec une ligne de journal ; `"matte": "^alfie_bushes$"` pour `road_atlanta` seul. Ajouter à `verify_stage_materials.gd` le contrôle « spéculaire nul sur les matériaux `matte` », rouge avant, vert après. Documenter la clé (`Track/README.md`, `docs/import-circuit-assetto-corsa.md`).
4. Refaire la mesure en jeu, puis la planche (V7) ; regarder sec-tour03, sec-tour06 et mouille-tour06 : ni cône gris lisse ni moucheture gris-blanc.

Hypothèse réfutée (mesure au-dessus de 1 %, ou cônes gris toujours visibles) : ne pas essayer d'autre piste, annuler les changements de code et de configuration, écrire sous « Défauts parqués » de `contexte.md` la ligne L4, les mesures avant et après, les vues, l'étendue (à moins de 40 m de l'axe sur 2436 m) et les pistes non départagées (alpha haché, normales, SSR). Rendre alors `Statut : Fait (L4 parqué)` : la recette reprend, le défaut va à l'essai final.

Interdits en plus du contrat : modifier la texture, le GLB, l'importeur ou le seuil de mesure ; masquer les buissons.

Ne fermer aucun Godot non lancé par soi.

Réussi si : mesure à 1 % au plus et L4 sans « non » sur les trois vues, V1 à V8 verts, `verify_stage_materials.gd` PASS ; ou L4 parqué avec ses mesures dans `contexte.md` et arbre sans changement de code.
