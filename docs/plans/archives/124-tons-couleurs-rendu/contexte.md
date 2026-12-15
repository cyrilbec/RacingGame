# Chantier « tons et couleurs du rendu » — contexte

Conception du plan : faits établis, constats, décisions. Jamais lu par un prompt. Cadrage (symptôme, réussi si, options, pré-mortem) : [cadrage-realisme-rendu-circuits.md](../etudes/cadrage-realisme-rendu-circuits.md), option B avec le garde-fou d'albédo de C. Ce plan est la tranche 1 « Tons et couleurs » (écarts 1, 2 en partie, 3) ; les tranches 2 à 4 s'écrivent après sa fusion.

## Faits établis (2026-12-14)

- Albédo de chaussée (`RoadTone.albedo`) : Unreal applique `Couleur × Albedo^2,2` (`MF_RgRoadTone`, `tools/unreal/rg_layer_materials.py`), Godot `albedo_color × Albedo` sans puissance (`StageMaterials.RoadSurface`). Même valeur de contenu, deux teintes : 0,78 donne ×0,579 sous Unreal et ×0,78 sous Godot. Concerné : béton de Daytona (0,78 et 0,72) et des stands de Road Atlanta (0,78). `SoilDetail.tintScale` suit le même schéma côté Unreal.
- Végétation : aucune clé de teinte ni de saturation. Le contrat ne publie que `VegetationLook(AlphaCutoffFloor)` ; sous Unreal la couleur des brins vient d'un littéral et de la texture du sol (`tools/unreal/rg_grass.py`), celle des feuilles de la texture et des palettes de saison (`M_RgFoliage`). Sous Godot : `GrassBlades.gdshader`, `Foliage.gdshaderinc`, `StageMaterials.Grass.cs`.
- Unreal cuit l'aspect à l'import : toute valeur de `materials_look.json` hors `look.render` exige un réimport de la spéciale, que `./tools/unreal/prepare.ps1` (sans `-Force`) déclenche seul (environ 4 minutes par spéciale, 924 s mesurées pour quatre). Godot relit au chargement.
- Table de couverture Unreal : `rg_look_import.py` associe chaque champ du contrat à une fonction d'import (`("VegetationLook", "AlphaCutoffFloor"): alpha_cutoff_floor`) ; les scénarios « frontière : couverture du contrat (<client>) » la contrôlent.
- Captures : `tools/unreal/capture-track-render.ps1` (états `sec`, `couvert`, `pluie`… ; `stats.txt` avec moyenne, noir, brûlé ; ordres console par `-Exec`) et `tools/godot/capture-track-render.ps1` (états `sec`, `mouille` ; aucune statistique ; code de retour 1 à cause de trois erreurs de journal préexistantes). Les deux lisent les vues de `tools/godot/capture_track_views.json`. Aucun outil ne compare une capture à une photo.
- Frange : littéraux du client, `{0 ; 0,6 ; 1,5}` sous Unreal (`RacingLookOptics.cpp`), `{0 ; 0,0015 ; 0,003}` sous Godot (`Look/LensEffects.cs`) ; le cœur ne publie que le niveau 0 à 2. Le défaut relevé (franges visibles à l'arrêt sur grillages et panneaux) l'a été sous Unreal.
- Contrôles de frontière en échec sur `main` depuis le 2026-12-13 (commit « cloud and flag ») : « formules en double » (littéraux 1,93 ; 0,362 ; 0,932 de l'onde du drapeau, communs à `TracksideFlag.cs` et `rg_effects_materials.py`), « client Unreal sans règle » (`RacingTracksideMotion.cpp` lit le manifeste d'import `trackside_visuals.json` sans figurer dans `JsonReaders` ; un commentaire de `rg_trackside_visuals.py` cite deux fichiers de contenu), « constantes de présentation » (38 constantes, 31 attendues : décompte non mis à jour).
- Cibles de Long Beach par beau temps (photo de l'utilisateur) : moyenne 0,449 ; p2 0,116 ; p50 0,464 ; p98 0,739 ; asphalte au soleil 0,50 à 0,56 ; ciel 0,625 ; herbe 0,43 ; feuillage 0,19. État d'Unreal après calage de la lumière : moyenne 0,464 ; p2 0,101 ; p50 0,495 ; p98 0,771.
- Photos libres (Wikimedia Commons) : noirs plus profonds que la photo de l'utilisateur (p2 de 0,02 à 0,09). Elles servent aux teintes par famille, pas à la lumière.
- Photos déjà rangées le 2026-12-14 dans `RacingGame-ressources/references/<circuit>/rendu/` : Long Beach 7 (dont `utilisateur_long_beach_01.png`), Road Atlanta 3, Daytona 3, Sebring 2. Sebring n'a ni herbe, ni feuillage, ni ciel exploitables et Daytona pas de feuillage : sans photos ajoutées par l'utilisateur, le prompt 03 se bloque sur ces deux circuits (comportement voulu).
- Plages d'albédo (luminance linéaire de la couleur de base). Documentation d'Unreal, « Physically Based Materials » : asphalte frais 0,02, asphalte usé 0,08, herbe verte 0,21, béton frais 0,51. Tables compilées : asphalte neuf 0,04 à 0,05, vieilli 0,10 à 0,18, herbe rase 0,20 à 0,25, béton neuf 0,40 à 0,55. Feuillage : 0,08 à 0,18 pour un couvert forestier (ordre de grandeur, non sourcé ici).

## Décisions

- 2026-12-14, utilisateur : photos de référence dans un dossier hors dépôt ; il y dépose celles de Sebring et de Daytona avant le lancement ; le prompt de mesure s'arrête si une famille obligatoire d'un circuit n'a pas de photo. Dossier retenu : `RacingGame-ressources/references/<circuit>/rendu/` (convention déjà en place dans ce dossier, avec `SOURCES.md`), au lieu du `photos_reference/` proposé dans la question.
- 2026-12-14, utilisateur : les trois contrôles de frontière en échec sont réparés par le premier prompt du plan.
- Une seule notion pour toute correction de couleur : une matrice 3×3 calculée par le cœur à partir de trois clés d'auteur (`gain`, `saturation`, `tint`) et publiée ; les clients ne font qu'un produit matrice × couleur linéaire. Raison : une formule utile aux deux clients se calcule dans le cœur (`AGENTS.md`). Elle sert à la chaussée (`RoadTone`), à l'herbe et au feuillage, et remplace `SurfaceLayer.Albedo`.
- Les multiplicateurs d'auteur sont perceptuels : facteur linéaire = valeur^2,2. C'est le comportement actuel d'Unreal, dont l'image, validée par l'utilisateur, ne change donc pas ; Godot s'aligne (le béton de Daytona et de Road Atlanta y fonce).
- Clés absentes : matrice non publiée, image identique à celle d'avant le plan.
- Mesure par famille sur des zones rectangulaires posées à la main (photos et vues témoins), valeur d'une zone = couleur médiane. Plus robuste qu'une moyenne aux lignes blanches et aux voitures ; pas de masque de matériau à produire par les moteurs.
- Critère ajouté à ceux de la fiche : écart de teinte ≤ 15° pour l'herbe et le feuillage. Raison : l'écart 2 est un défaut de teinte (jaune-vert), que luminance et saturation ne voient pas.
- Centiles de l'image (p2, p50, p98) : critère seulement pour les circuits qui ont une photo `utilisateur_*` ; informatif ailleurs. Raison : le traitement des photos libres écrase les noirs.
- Contrôle d'albédo sous Unreal seul (tampon de couleur de base), le contenu étant commun aux deux clients une fois la convention d'albédo unifiée.
- Frange : valeurs d'Unreal abaissées à `{0 ; 0,2 ; 0,5}`, jugées en jeu ; Godot inchangé (défaut non relevé).
- `RG_API_VERSION` reste à 27 : seule la description JSON gagne des champs, comme pour `look.render`. À revoir si l'utilisateur fixe une règle.
- Seuil GPU : +1,0 ms en Haut à Sebring, cumulé sur les quatre tranches ; cette tranche n'ajoute que trois produits scalaires par matériau, coût attendu négligeable, relevé en finalisation.
- Nuit : aucun état de capture ; contrôlée en jeu à la finalisation. Pluie : planches de non-régression (`pluie` sous Unreal, `mouille` sous Godot).
- Pas de prompt de revue : ni physique ni FFB touchés.

## Suite

- Tranche 2 « Matière de la piste et relief », à écrire après la fusion de ce plan.
