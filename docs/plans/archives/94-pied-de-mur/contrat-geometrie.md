# Contrat — géométrie de la ligne mur/sol

Outil `tools/content/trackside/build_wall_foot.py` (`--stage content/stages/<id>`), tests `test_build_wall_foot.py` (géométrie synthétique, `python -I`). Lu par les prompts 01, 03, 08, 09.

## Entrées

- Triangles du GLB : `GlbGeometry` sans `prepare` (géométrie visible) ; repère ISO (X avant, Y gauche, Z haut, m). Un nœud non pris en charge est sauté et compté.
- Axe : centres de `frames` de `route.json`, rééchantillonnés tous les 0,5 m ; gauche = (-t.y, t.x).
- Réglages `tools/content/trackside/dressing/<id>_wallfoot.json` : `walls` (regex de noms de matériaux), `reachMeters` (25), `widthMeters` [min, max], `opacity`, `tone` (0 gris gomme et ciment, 1 sable ocre), `seed`.

## Algorithme

- Murs : triangles de matériau reconnu par `walls` avec |n_z| < 0,8. Sol : autres triangles opaques avec |n_z| ≥ 0,8 (`SurfaceIndex`) ; hauteur retenue = la plus proche de la référence, à 1 m près.
- Pour chaque station et chaque côté : plan vertical (axe, normale gauche ou droite) ; chaque triangle de mur coupé donne un segment (distance d, z). Impacts par d croissant, au plus 3, séparés d'au moins 1 m.
- Pour un impact : sol z0 à d - 0,05 ; écarté si le point le plus bas du profil dépasse z0 + 0,15.
- Lignes du mur (`wallbase`) : pour h dans (0,02 ; 0,10 ; 0,20 ; 0,35), plus petit d où le profil atteint z0 + h ; point = ce d moins 0,006, à z0 + h. On s'arrête à la première hauteur absente ; moins de 2 lignes : pas de `wallbase`.
- Lignes du sol (`wallfoot`) : d_pied = d du point de `wallbase` à h = 0,02 (retrait de 0,006 compris) ; W = min + (max - min) × bruit lisse de la station (période 4 m) ; points à d_pied, d_pied - W/2, d_pied - W, z = sol à cet endroit + 0,004.
- Chaînage par (côté, rang d'impact) : stations consécutives dont les pieds sont à 1,2 m au plus ; point qui recule le long de la tangente : rejeté. Simplification du pied (tolérance 2 cm, pas maximal 3 m), mêmes indices sur toutes les lignes. Moins de 1,5 m : jeté. Découpe tous les 25 m avec point partagé.
- Ordre des points : le côté route est à gauche du sens de parcours (ISO : haut × tangente pointe vers la route).

## Cas de référence (tests)

Sol plan z = 0, route droite sur X de 0 à 50 m, largeur de bande fixe 0,5 :

- mur vertical y = +6, z de 0 à 1 : `wallfoot` lignes à y = 5,994 ; 5,744 ; 5,494 (z = 0,004) ; `wallbase` 4 lignes y = 5,994, z = 0,02 ; 0,10 ; 0,20 ; 0,35 ; points parcourus vers -X ;
- même mur à y = -6 : miroir, points vers +X ;
- face inclinée de (y = 6, z = 0) à (6,35 ; 0,35) : à h = 0,20, y = 6,194 ± 0,005 ;
- lisse de glissière de z = 0,4 à 0,7 : aucune bande ;
- deux murs à y = 6 et 12 : deux chaînes ; mur à y = 30 : rien ;
- mur de 0,15 m de haut : `wallbase` à 2 lignes (0,02 ; 0,10).

Sortie imprimée : mètres de bandes, taux de couverture (stations×côtés avec un triangle de mur à moins de `reachMeters` qui ont une bande), nœuds sautés.
