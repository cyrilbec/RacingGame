# Chantier « pied de mur » — contexte

Conception du plan : faits établis, constats, décisions. Jamais lu par un prompt.

## Fiche de cadrage (2026-12-08)

- **Symptôme** : la jonction entre murets et piste est une ligne nette, pas réaliste (Sebring vers la ligne droite des stands, Long Beach).
- **Réussi si** : (mesurable) à Sebring et Long Beach, au moins 80 % des stations où un mur configuré est vu depuis la route portent une bande ; les deux clients reçoivent les mêmes bandes ; réglage « Pied de mur » coupé = aucune bande ni objet. (Essai en jeu) Sebring ligne droite des stands et Long Beach, Godot puis Unreal : plus de ligne nette, saleté différente d'un circuit à l'autre, rien qui flotte ou scintille.
- **Priorité** : rendu ; actif par défaut et désactivable.
- **Hors périmètre** : physique, fichiers GLB, matériaux de mur existants, relief du sol.
- **Choix de l'utilisateur** : les trois couches ; intensité selon le circuit ; tous les circuits, Sebring et Long Beach d'abord ; Godot et Unreal.

## Faits établis (base `main` 5778b521)

- Aucun outil ne calcule la ligne mur/sol. `obstacles.json` vient des collisions d'Assetto Corsa et peut différer du visible : la ligne se calcule sur le GLB (`tools/content/glb_geometry.py`).
- Rubans : horizontaux, deux sommets en travers, 2 mm au-dessus d'une ligne centrale : inutilisables tels quels en dévers (Daytona) ou sur un mur.
- La salissure de pied de `surface_wall_detail` (Godot) ne vise que les calques `WallBlocks` (Long Beach seul ; aucun à Sebring) et l'altitude de la chaussée à l'axe.
- Unreal importe le LOD0 seul des objets de bord de piste ; rubans et objets sont posés dans la carte à l'import.
- Rangs de `HostRenderSetting` 42 à 44 pris par `feature/nuit-lune` et `feature/perf-graphique` : ce plan prend 45.

## Options

| Option | Décision |
|---|---|
| A. Noircir le bas des murs dans leurs matériaux | écartée : la ligne reste côté sol, et une partie des murs n'a aucun matériau du projet |
| B. Bandes géométriques sur la ligne mur/sol calculée du GLB, au sol et sur le mur, puis petits objets | **retenue** |
| C. Carte de distance aux murs lue par tous les matériaux de sol et de mur | écartée : tous les matériaux des deux moteurs à modifier |

## Décisions de conception

- La bande du mur est elle aussi géométrique (lignes à 2, 10, 20 et 35 cm suivant le profil) : elle vaut pour tout matériau et suit un muret incliné.
- Fichier séparé `wallfoot.json` : les générateurs de `ribbons.json` et `dressing.json` ne l'écrasent pas.
- Lancer de rayons depuis l'axe de la route plutôt que découpe de tous les triangles : seules les faces vues de la piste, sans doublons.

## Pré-mortem

- Murs manqués ou bandes sur le décor → liste de matériaux par circuit, taux de couverture mesuré (prompt 03).
- Ligne nette toujours visible → bande du sol et bande du mur ensemble, liseré sombre ; essai après le prompt 06, avant les objets.
- Bande qui scintille ou flotte → hauteurs prises sur le GLB à chaque ligne, décalage 4 à 6 mm.
- Bandes claires à l'ombre (rubans Godot `shadows_disabled`) → shader Godot propre qui reçoit les ombres.
- Motif répété ou coupures tous les 25 m → bruit en coordonnées monde, aucun fondu d'extrémité.
