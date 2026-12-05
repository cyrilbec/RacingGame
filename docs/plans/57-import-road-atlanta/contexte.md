# Import de road_atlanta

Mod : `C:\Projets\RacingGame-ressources\ac_tracks\jr_road_atlanta_2022`. Plan généré par le skill `/import-circuit`.

## Décisions

Chaque décision prise sans l'utilisateur : choix, mesure, retour arrière possible.

- Prompt 01, mod : auteur JohnR ; `ui_track.json` annonce 4088 m, sens horaire ; `fast_lane.ai` mesure 4053 m (écart 0,9 %), extrémités à 3,4 m ; 3 paires de portes `AC_TIME`.
- Prompt 01, layout : `full` (premier du classement) ; écartés : `full_left`, `short`, `short_left`, `drift`. Retour : `layout` de la recette.
- Prompt 01, nom : « Michelin Raceway Road Atlanta » (description de `ui_track.json`).
- Prompt 01, fichiers écartés : `ratl_marshals_looking.kn5` et `ratl_marshals_talking.kn5` (personnages animés, illisibles, R04). `ratl_crew`, `ratl_crowd`, `ratl_traffic` (véhicules à l'arrêt) et les autres sont lisibles, sans avion ni son : gardés. Retour : `exclude`.
- Prompt 01, surfaces : `PITS` Asphalt 1 (`1PITS-LANE`, `PITS-LANE` mu 0,95, stands), `PATCH` Asphalt 2 (`1PATCH`, mu 1,02), `T` Asphalt 2 (`1T5PATCH`, `T5PATCH` mu 1,05), `TURN` Asphalt 2 (`1TURN10A`, mu 0,97), `NOCUT` Grass 6 (`1NOCUT`, mu 0,5, `grass.wav`) ; précédent R10, à confirmer par C04 et V3. Retour : `surface-maps/road_atlanta.json`.
- Arbitrage après deux refus de L4 : dernier correctif (prompt 10), non parqué. Les deux refus ont des causes différentes (imposteurs, corrigés ; buissons `alfie_bushes`, jamais traités). Hypothèse : reflet spéculaire du matériau importé ; indices : texture vert sombre (texels opaques RVB moyen 35, 40, 24), 0,0 % de gris clair en rendu non éclairé contre 12,0 % en jeu, gris neutre qu'un éclairage diffus de cette texture ne produit pas ; non prouvée, l'alpha haché n'étant pas départagé. Étendue (à moins de 40 m de l'axe sur 2436 m) trop large pour parquer sans cet essai. Portée : clé facultative `matte` de `materials_look.json`, circuits livrés inchangés. Critère : 1 % au plus de gris clair, fixé avant mesure ; sinon annulation et défaut parqué, sans autre piste. Retour : retirer la clé.

## Défauts parqués

- L4, buissons `alfie_bushes` en cônes gris lisses et mouchetures gris-blanc (prompt 10, parqué). Vues : sec-tour03, sec-tour06, mouille-tour06. Étendue : à moins de 40 m de l'axe sur 2436 m. Mesure à la pose de tour06, Haut, sec, arbres 3D masqués, temps figé, moyenne de 16 images (bruit témoin : 27 pixels), gris clair parmi les pixels changés (écart > 12) : avant 28,5 % ; avec `MetallicSpecular = 0` 8,1 %, au-dessus du critère de 1 %. Changements : aucun (clé `matte` non créée). Pistes non départagées : alpha haché, normales, SSR.
  - Limites de la mesure : le script de la recette (12,0 % et 0,0 %) n'a pas été conservé et ses chiffres ne sont pas retrouvés. La texture brute non éclairée en découpe alpha donne ici 7,1 % : le critère de 1 % est sous ce témoin (franges mêlées au ciel clair). Seuil d'écart porté à 45, une image : avant 11,4 %, spéculaire nul 3,7 %, texture brute 3,7 % ; au-dessus de 1 % dans toutes les variantes calculées (minimum 1,6 à 2,0 %, silhouettes érodées).
  - À l'essai final : avec `MetallicSpecular = 0`, les cônes gris disparaissent à tour06 (feuillage vert sombre, franges grises au sommet), image `artifacts/ac-validation/road_atlanta/buissons/isole/compar.png` ; non essayé sous la pluie, en Ultra (`Foliage.gdshader` reprend `specular_value`) ni sur sec-tour03.
