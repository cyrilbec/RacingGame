# Contrat — grille d'altitude de la chaussée au pied des murs

Lu par les prompts 01, 02, 03. Un prompt peut ajouter, pas renommer.

## Calcul (une seule fois, `RacingGame.Frontend/Scene/WallGroundGrid.cs`, classe `WallGroundGrid`, pure, sans allocation contrainte)

Reprise exacte de l'ancien `StageMaterials.WallGround` de Godot (`src/clients/RacingGame.Client.Godot/Track/StageMaterials.Walls.cs` l.52-75, même ordre des opérations flottantes, types `float`) :

- Constantes (dans `WallGroundGrid`, plus nulle part ailleurs) : `CellMeters = 2f`, `ReachMeters = 24f`, `UnknownMeters = -1000f`.
- Entrée : les centres des repères de route (`RouteDefinition.Frames[i].Center`, ISO, m) **dans l'ordre du fichier**, convertis dans le plan du sol des tampons par `EngineCoordinates` (préréglage Godot, comme `CoordinateConverter`) : point (X, Y, Z) avec X = -y, Y = z (altitude), Z = -x. Aucune conversion écrite à la main.
- `minX = min(X) - Reach`, `minZ = min(Z) - Reach` ; `width = ceil((max(X) + Reach - minX) / Cell)`, `height = ceil((max(Z) + Reach - minZ) / Cell)` (`MathF.Ceiling`, puis `int`).
- `altitude[]` rempli de `UnknownMeters`, `nearest[]` de `Reach²` ; `reach = ceil(Reach / Cell)` = 12.
- Pour chaque point P dans l'ordre : `cx = (int)((P.X - minX) / Cell)`, `cz = (int)((P.Z - minZ) / Cell)` ; pour z de `max(cz - reach, 0)` à `min(cz + reach, height - 1)`, x de même sur `width` : `dx = minX + (x + 0.5f) * Cell - P.X`, `dz = minZ + (z + 0.5f) * Cell - P.Z`, `d = dx*dx + dz*dz` ; si `d < nearest[z*width + x]` (strict : à égalité le premier point gagne) alors `nearest = d`, `altitude = P.Y`.
- Aucun repère : pas de grille (`null`).

## Donnée publiée

Contrat (`src/RacingGame.Host.Contract/SceneInfo.cs`) : `public sealed record WallGroundInfo(float OriginX, float OriginZ, float CellMeters, int Width, int Height, float UnknownMeters, float[] AltitudesMeters);` rangées selon Z (`index = z * Width + x`), altitude en m. Propriété `public WallGroundInfo? WallGround { get; init; }` de `StageSceneInfo`. Données seules (règle `RG1005`).

JSON de `rg_content_describe_stage` (`SceneDescriptionJson.Stage`), clé `wallGround`, absente sans grille :
`{"frame": "sol-tampons", "originX": f, "originZ": f, "cellMeters": 2, "width": n, "height": n, "unknownMeters": -1000, "altitudes": "<base64 des float32 petit-boutistes, index = z*width + x>"}`.

Rectangle d'échantillonnage (inchangé pour les deux shaders) : `(OriginX, OriginZ, 1 / (Width * CellMeters), 1 / (Height * CellMeters))`.

## Cas de référence (scénario « murs : grille », égalité au bit)

1. Un repère ISO (x 0, y 0, z 5) : origine (-24, -24), 24 × 24, rectangle (-24, -24, 1/48, 1/48) ; cellule (x 12, z 12) = 5 ; (0, 12) = 5 (d² = 530) ; (0, 0) = -1000 (d² = 1058 ≥ 576).
2. Repères ISO (0, 0, 5) puis (0, -10, 7) (plan : X 0 puis X 10) : 29 × 24 ; cellule (16, 12) = 7 ; (14, 12) = 5 (égalité 26 = 26, premier point) ; (13, 12) = 5.
3. long_beach : grille non nulle, taille journalisée (`width`, `height`, octets du JSON) ; égale au bit à l'ancien algorithme Godot recopié dans le scénario (copie de test seule, dans `RacingGame.Physics.Headless`).
