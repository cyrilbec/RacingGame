# Végétation

Bibliothèque commune des arbres 3D, partagée par tous les clients et tous les circuits. Chaque circuit place ses arbres dans son `vegetation.json` ([Arbres 3D](../stages/README.md#arbres-3d)).

- `species.json` : registre unique des essences. Il est lu par le générateur Blender, l'extraction des cartes d'arbres et le client Godot. Champs par essence : `id`, `kind` (`broadleaf` ou `palm`) et `foliage` (texture du feuillage) ; facultatifs : `foliageNormal` (carte de normales du feuillage), `fixedCardNormals` (les cartes gardent la même normale au revers) et `alphaMipScale` (gonflement de l'alpha par niveau de mipmap, 0,25 par défaut). Le rang d'une essence fixe sa graine de génération : ajouter à la fin, sans réordonner.
- `<id>/` : une essence. Elle contient 3 variantes, ou le nombre fixé par `variants` du registre (5 pour `plane_tree`, `lombardy_poplar` et `italian_cypress`) (`<id>_v0.glb` à `_v<n>.glb`, LOD0 à LOD2 dans chaque GLB), leurs atlas d'imposteurs (`<id>_v<n>_imp.png`, `_imp_n.png`), `bark.png`, `bark_n.png`, la texture de feuillage (avec `leaves_n.png` pour le chêne de Virginie) et, pour certains chênes, `moss.png`.

Les GLB ne sont pas versionnés : ils sont rangés dans `<dépôt>-ressources/content/vegetation/` et copiés par [sync-assets.ps1](../../tools/content/sync-assets.ps1). Dans Godot, le dossier est `res://vegetation` (jonction créée par [link-content.ps1](../../tools/content/link-content.ps1)).

Génération : [tools/content/blender/vegetation](../../tools/content/blender/vegetation/README.md). Rendu Godot : [Végétation 3D](../../src/clients/RacingGame.Client.Godot/Track/README.md#végétation-3d).

## Essences du lieu réel

Chaque circuit n'utilise que les essences de son lieu réel. Contrôle : `python -I tools/content/check_flore.py [--stage <id>]` (une ligne `OK` ou `ECHEC` par circuit ; essences autorisées par circuit dans la table `ALLOWED` du script). Pas d'essence d'une autre région en remplacement (palmiers de Floride en Californie, chênes de plaine côtière en Piémont). Essences ajoutées au plan 67 et leur lieu :

- `canary_palm` (palmier des Canaries), `ficus`, `jacaranda`, `eucalyptus` : Long Beach ;
- `loblolly_pine` (pin à encens), `tulip_poplar` (tulipier de Virginie), `sweetgum` (liquidambar), `hickory` (caryer) : Road Atlanta ;
- `plane_tree` (platane), `lombardy_poplar` (peuplier d'Italie), `italian_cypress` (cyprès d'Italie) : disponibles, sans circuit livré qui les utilise.

Les chênes, `slash_pine`, `washingtonia` et `sabal` étaient déjà au registre ; Daytona et Sebring sont ramenés à leur flore (chênes, pin des marais, sabal, sabal nain, broussailles).

## Méthode d'ajout d'une essence

Toute nouvelle essence, et toute refonte d'une essence existante, suit la méthode du chêne de Virginie (`live_oak`). Référence : `tools/content/blender/vegetation/hd_tree.py`, `hd_textures.py`, `species/live_oak.py` (feuillu) ; `hd_palm.py` et `species/sabal.py` pour un palmier.

1. **Photos** : recherche automatique, sans intervention de l'utilisateur. Un sous-agent cherche sur internet, pour chaque essence, 6 à 10 photos couvrant ses composantes : silhouette, tronc et écorce, charpente, feuillage (ou palmes et couronne), base. Il ne retient que les images sous licence libre (Wikimedia Commons, iNaturalist, sites d'universités ou d'agences publiques) et écrit `<id>_<composante>_<n>.jpg` dans `<dépôt>-ressources/references/arbres/<id>/`, avec `SOURCES.md` (URL, auteur, licence) à côté. Les photos servent à observer seulement : jamais copiées, découpées ni versionnées dans le dépôt. Une composante absente est signalée, pas inventée.
2. **Module d'essence** : `species/<id>.py` ne contient que des données (charpente dessinée à la main, trous, variantes, budgets, textures) et délègue à `hd_tree` (feuillu) ou `hd_palm` (palmier). En tête du module, 5 lignes de morphologie : port, tronc, charpente, feuille, écorce.
3. **Feuillu** : une branche par touffe, rien ne flotte ; rameaux en cartes hexagonales pliées au contour ajusté (4 triangles en LOD0, quads en LOD1 et LOD2) ; bois simplifié par Douglas-Peucker.
4. **Cartes** : normales mêlant touffe et couronne, identiques des deux côtés ; triangles orientés vers un observateur au sol (sinon le GLB rend gris) ; occlusion et teinte en couleur de sommet `ao`.
5. **Textures** : calculées (numpy, graine fixe, deux exécutions identiques). Plafonds : feuillage ou palmes et leur normale 2048 × 2048 ; écorce et sa normale 1024 × 2048 ; mousse 1024 × 1024.
6. **Matériaux et extras** : matériaux nommés `Bark`, `Leaves`, `Moss` (mousse facultative) ; extras du LOD0 `heightM`, `crownRadiusM`, `trunkRadiusM`.
7. **Variantes** : 3 variantes nettement différentes (miroir, rotation, échelle, suppression d'une charpentière ou de palmes).
8. **Budgets** (triangles LOD0 / LOD1 / LOD2) : à fixer par essence ; dimensions à ±15 % des photos, sinon signaler l'écart.
9. **Registre** : `species.json` garde `id`, rang, `kind` et `foliage` ; ajouter `foliageNormal`, `"fixedCardNormals": true`, `"alphaMipScale": 0.04`. Rang ajouté à la fin, sans réordonner. Ne pas modifier `vegetation.json` ni le shader des autres essences.

Leçons de rendu : sans `alphaMipScale` bas, l'alpha regonflé par les mipmaps rend les cartes rasantes en triangles pleins sombres ; mousse à rétro-éclairage faible (sinon crème) ; feuillage en rugosité 0,85 dans le jeu ; une lumière ambiante saturée bleuit les ombres de la planche.

## Saisons

- `bareVariants` (booléen, `species.json`) : l'essence a des variantes nues `<id>_v<k>_bare.glb` (LOD0 à LOD2, même écorce et mêmes budgets de triangles que la variante feuillue, rameaux fins à la place des cartes) et leurs imposteurs `<id>_v<k>_bare_imp.png`, `_bare_imp_n.png`. Essences : `tulip_poplar`, `sweetgum`, `hickory`, `slender_oak`, `plane_tree`, `lombardy_poplar` (plan 92 ; fichiers `.glb` nus et imposteurs à cuire avec Blender : `-Species plane_tree -State bare`, idem `lombardy_poplar`). Construction : `build-vegetation.ps1 -Species <id> -State bare` (Blender requis).
- `palettes/<id>.png` : palette d'automne 256×1 sRGB, abscisse = luminance du feuillage d'été. Générée par `tools/content/blender/vegetation/make_palettes.py` (`python -I`), sans Blender. Références d'observation (photos d'automne, jamais copiées) : tulipier de Virginie jaune d'or ; liquidambar rouge, pourpre et orangé ; caryer or bronze ; chêne élancé roux brun ; chêne-laurier brun terne ; platane jaune brun ; peuplier d'Italie jaune vif.
- Phénologie : débourrement, plein été, automne et feuillage nu suivent la date et le site ; l'herbe (`grassGreen01`) passe en dormance l'hiver. Contrôle : `python -I tools/content/check_phenology.py`. Plan 92 : variantes de floraison (Long Beach) et bornes de discrétion (changements discrets à Daytona et Sebring) ; `check_phenology.py --site` contrôle en plus le site.
