# Contrat — petits objets au pied des murs

Lu par les prompts 07, 08, 09.

## Modèles (`content/trackside/<id>/<id>.glb`, entrées dans `assets.json`)

| id | contenu | encombrement | triangles |
|---|---|---|---|
| `wf_gravel` | 40 à 60 gravillons gris-beige de 1 à 3 cm, en amas allongé | 0,6 × 0,18 m | ≤ 300 |
| `wf_rubber` | 15 à 25 boulettes de gomme noire de 1 à 4 cm | 0,5 × 0,15 m | ≤ 250 |
| `wf_litter` | 4 à 6 bouts de papier et plastique pliés, 4 à 10 cm | 0,5 × 0,2 m | ≤ 120 |
| `wf_tuft` | touffe de 20 à 30 brins vert terne, 5 à 12 cm | 0,3 × 0,1 m | ≤ 200 |

Grand axe le long de l'axe X du modèle glTF, base à la hauteur 0, trois niveaux nommés comme les autres objets (LOD1 moitié moins d'éléments, LOD2 un seul triangle sous le sol). `lodMeters` [25, 60].

## Semis (`build_wall_foot.py`, clé `instances`)

- Réglage `objects` du fichier `<id>_wallfoot.json` : `{"spacingMeters":0.7,"mix":{"wf_gravel":0.6,…}}` ; Sebring : gravillons, gomme, touffes ; Long Beach : gomme, gravillons, détritus.
- Le long de chaque pied, tous les `spacingMeters` : posé seulement si un bruit lisse (période 6 m) dépasse 0,45 (amas irréguliers) ; écart au mur 0,08 à 0,20 m côté route ; z du sol ; lacet le long du mur ± 15° ; échelle 0,7 à 1,3.
- 8 000 instances au plus par circuit (au-delà, `spacingMeters` agrandi) ; tirages déterministes par `seed`.

## Affichage

Les deux clients cessent d'afficher les objets `wf_*` au-delà de la fin du LOD1 publiée par l'hôte (60 m), sans ombre portée, et les masquent quand le réglage `WallFoot` vaut 0.
