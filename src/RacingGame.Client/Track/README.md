# Piste côté client

## Gomme visible

Lorsque la session possède un état de gomme, une surcouche transparente est construite en arrière-plan à partir des triangles physiques d'asphalte et de vibreur. Elle utilise les coordonnées de route et ne modifie pas les matériaux importés. Une texture RGB est actualisée au plus quatre fois par seconde depuis les instantanés publiés par la simulation : gomme, billes, puis débris. La gomme s'assombrit et devient plus lisse quand elle est humide ; les billes apparaissent en grains clairs, tandis que les débris forment un dépôt granuleux brun-gris, opaque à 70 % de leur niveau et très rugueux. L'instantané conserve le canal RG8 gomme/billes existant et publie les débris dans un tableau parallèle, absent des anciens lecteurs étant traité comme nul. Essai en jeu restant : sortie dans l'herbe puis retour en piste, pour vérifier la trace de dépôt.

## Piste mouillée

`RubberOverlay` accepte aussi l'état d'eau (`ComposedSession.Water`) : sans état de gomme, la surcouche existe quand même. Une texture R8 (mêmes blocs de 16 384 stations que la gomme) suit `WaterSnapshot.Version` ; le shader décode `h = 5 mm · (v/255)²`, interpole `h` entre les quatre cellules, calcule `w = 1 − exp(−h/H0)` puis assombrit (`1 − 0,35 w`), baisse la rugosité (0,05) et, au-delà de 1 mm, trace une eau stagnante (rugosité 0,02, ondulations dont la densité suit l'intensité). La gomme devient plus brillante avec `w`. Hors bande, l'uniforme global `rg_offroad_wetness` (`project.godot`, `[shader_globals]`) assombrit `TerrainSurface` et les sols teintés d'`AcMultilayer`. `WeatherLook` (Assembly) lit l'instantané : soleil × `(1 − 0,8 · nuages)`, ambiance plus froide, ciel gris par le brouillard, visibilité de 2 km à 300 m, lissage sur 2 s ; sans état d'eau, rien n'est écrit. `tools/verify_wet_track.gd` (banc `WetTrackVerifier`) produit les captures `artifacts/pluie/`. Carrosserie : aucun paramètre de vernis n'existe, rien n'est appliqué. Essais en jeu restants : scintillement, alignement des flaques, reflets (les surfaces blendées ne reçoivent pas le SSR), aspect du ciel gris.

## Traces de glisse

Les échantillons de session alimentent des rubans par roue, conservés dans 16 maillages recyclés de 2 048 segments. Le script `tools/verify_skidmarks.gd` contrôle les rubans synthétiques sur Imola et produit une capture. Essais en jeu restants : freinage roues bloquées, ABS, dérive et passage sur vibreur.
