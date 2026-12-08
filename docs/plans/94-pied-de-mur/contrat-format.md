# Contrat — fichier, description de scène et maillage

Lu par les prompts 02 à 05, 08.

## `content/stages/<id>/wallfoot.json`

`{"schemaVersion":1,"ribbons":[{"kind":"wallfoot"|"wallbase","rows":[[[x,y,z],…],…],"widthMeters":w,"opacity":o,"tone":t}],"instances":[…]}`

- Repère Godot, comme `ribbons.json` : (x, y, z) = (-iso.y, iso.z, -iso.x), 3 décimales. Une ligne de texte par élément, écriture seulement si le contenu change.
- `rows` : 2 lignes au moins, toutes de même longueur ≥ 2. `wallfoot` : pied, milieu, bord libre. `wallbase` : de bas en haut.
- `instances` : même schéma que `dressing.json`.

## Cœur et contrat d'hôte

- `RibbonKind` : ajout de `WallFoot` (6) et `WallBase` (7) à la fin.
- `Ribbon` et `RibbonInfo` : `Vector3[][]? RowsMeters` (ISO) et `float Tone` ; `PointsMeters` = première ligne.
- JSON natif des rubans : champs `rows` et `tone` ajoutés ; version de description inchangée.
- `RibbonLayout.Read` : `ribbons.json` puis `wallfoot.json` ; lignes incohérentes = élément ignoré.
- `Placement` (objets) : `wallfoot.json` ajouté à la liste des fichiers d'instances.

## Maillage (identique dans les deux clients)

- Sommet (r, i) = `rows[r][i]`, sans décalage ni hauteur ajoutée ; deux triangles par case.
- UV.x par ligne : `wallfoot` 0 ; 0,5 ; 1. `wallbase` 0,057 ; 0,286 ; 0,571 ; 1 (les premières si moins de lignes). UV.y = abscisse sur la ligne 0 / longueur totale.
- Données : Godot `CUSTOM0` = (longueur, `widthMeters`, graine, `tone`) ; Unreal UV1 = (longueur, `widthMeters`), UV2 = (graine, `tone`). Rouge de la couleur = opacité.
- Normale : `wallfoot` vers le haut ; `wallbase` = haut × tangente (ISO), vers la route.
- Aucune ombre portée ; les ombres reçues restent actives.
