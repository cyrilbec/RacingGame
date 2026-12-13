# Contrat — liaison des visuels mobiles (Godot et Unreal)

Lu par les prompts 07, 12 et 13. Données : `SessionInfo.TracksideObjects` (`TracksideObjectInfo` : `Id`, `ParentId`, `Family`, `VisualBindings`, `HalfSizeMeters`, `PositionMeters`, `Forward`, `Up`, `LocalOffsetMeters`) et, par trame, `TracksideObjectView` (`BindingIndex`, `Pose`, `Family`, `Flags` : bit 0 actif, bit 1 endormi, bit 2 cassé).

## Grammaire d'une clé de `VisualBindings`

`<fichier>#<mode>#<json>` ; `<fichier>` : nom du GLB de la spéciale, `trackside.json` ou `dressing.json` ; `<mode>` : `replace`, `retain` ou `clip`.

| Source | `replace` | `retain` | `clip` |
|---|---|---|---|
| GLB (`json` : `node`, `mesh`, `material`) | le nœud est retiré du décor statique et suit la pose de l'objet | le nœud reste statique | `TracksideClip.Apply` (inchangé) |
| `trackside.json` / `dressing.json` (`json` : `indices` = liste de `[premier, nombre]`) | ces placements ne sont pas instanciés statiquement ; un maillage du modèle du placement (champ `asset` de l'entrée source) suit la pose | inchangé | inchangé |

## Comportement

- Aucun nom de circuit, de fichier GLB ou d'identifiant d'objet dans le code client : tout vient de la clé (supprimer `sebring.glb`, `sebring-cone-490`, `sebring-board-590`, `brake_board_300` de `TracksideField.Dynamic.cs:~34-39`).
- Objet racine (`ParentId` nul) : visible si bit 0 et pas bit 2. Morceau (`ParentId` non nul) : visible si le bit 2 de son parent est levé ; maillage = celui du parent mis à l'échelle de `HalfSizeMeters` du morceau / parent, décalé de `LocalOffsetMeters` (comportement actuel de `AddPiece` Godot, à reproduire dans Unreal).
- La pose publiée est appliquée telle quelle, sans interpolation ni physique côté client.
- Unreal : maillages des nœuds GLB `replace` importés à part, nommés `SM_TS_<stage>_<node>` ; placements `replace` = instances HISM masquées par index dans `ARacingTrackside`.

## Déjà codé (2026-12-12, hors plan)

- Table de liaison API 26 (`rg_trackside_binding`, 88 octets) : `visual_origin_offset_m`, `local_offset_m`, `half_size_m` en mètres ISO, plus `reserved_tail`. Unreal lit la taille d'un morceau dans `half_size_m`, sans `SessionInfo`.
- Placements `replace` : clé `fichier#rang` (`sourceFile`, `sourceIndex` de la description) dans `ARacingTrackside`. Masquage par `ARacingTrackside::DetachSource`, affichage par `ARacingTracksideMotion` (racine famille 2 et morceaux). Pour Unreal, cet acteur remplace `ARacingTracksideDynamic` prévu au prompt 13.
- Écart à ce contrat : un morceau Unreal est un cube à `2 × half_size_m`, comme l'`AddPiece` actuel de Godot, et non le maillage du parent mis à l'échelle.
- Non couvert : nœuds GLB `replace` (plot), aucun `SM_TS_*` produit.
