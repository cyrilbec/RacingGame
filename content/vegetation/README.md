# Végétation

Bibliothèque commune des arbres 3D, partagée par tous les clients et tous les circuits. Chaque circuit place ses arbres dans son `vegetation.json` ([Arbres 3D](../stages/README.md#arbres-3d)).

- `species.json` : registre unique des essences. Il est lu par le générateur Blender, l'extraction des cartes d'arbres et le client Godot. Champs par essence : `id`, `kind` (`broadleaf` ou `palm`) et `foliage` (texture du feuillage) ; facultatifs : `foliageNormal` (carte de normales du feuillage), `fixedCardNormals` (les cartes gardent la même normale au revers) et `alphaMipScale` (gonflement de l'alpha par niveau de mipmap, 0,25 par défaut). Le rang d'une essence fixe sa graine de génération : ajouter à la fin, sans réordonner.
- `<id>/` : une essence. Elle contient 3 variantes (`<id>_v0.glb` à `_v2.glb`, LOD0 à LOD2 dans chaque GLB), leurs atlas d'imposteurs (`<id>_v<n>_imp.png`, `_imp_n.png`), `bark.png`, `bark_n.png`, la texture de feuillage (avec `leaves_n.png` pour le chêne de Virginie) et, pour certains chênes, `moss.png`.

Les GLB ne sont pas versionnés : ils sont rangés dans `<dépôt>-ressources/content/vegetation/` et copiés par [sync-assets.ps1](../../tools/content/sync-assets.ps1). Dans Godot, le dossier est `res://vegetation` (jonction créée par [link-content.ps1](../../tools/content/link-content.ps1)).

Génération : [tools/content/blender/vegetation](../../tools/content/blender/vegetation/README.md). Rendu Godot : [Végétation 3D](../../src/clients/RacingGame.Client.Godot/Track/README.md#végétation-3d).
