# Contrat : contenu saisonnier et application

## Fichiers

- Variantes nues : `content/vegetation/<essence>/<essence>_v<k>_bare.glb` (LOD0 à LOD2, mêmes conventions que les variantes feuillues), et imposteurs nus suivant la convention de nommage des imposteurs existants, avec le suffixe `_bare`. Produits par `tools/content/blender/vegetation/build-vegetation.ps1` (paramètre d'état ajouté : `-State bare`) ; rameaux fins visibles en LOD0 ; écorce identique à la variante feuillue.
- `species.json` : champ `bareVariants` (booléen) par essence ; les rangs ne bougent pas.
- Palettes d'automne : `content/vegetation/palettes/<id>.png`, 256×1, sRGB ; abscisse = luminance du feuillage d'été (0 à 1), couleur d'automne. Palettes du plan 91 : `tulip_poplar` (jaune d'or), `sweetgum` (rouge, pourpre et orangé), `hickory` (or bronze), `slender_oak` (roux brun), `laurel_oak` (brun terne).

## Application (identique dans les deux moteurs)

- Variation par instance : `h` = hachage de la position de l'arbre, de 0 à 1 ; `Leaf'` = clamp(`Leaf` + 0,15·(h − 0,5)) ; `Autumn'` = clamp(`Autumn` + 0,2·(h − 0,5)).
- Feuillage : carte gardée si `hash(carte) < Leaf'` ; couleur = mix(été, palette(luminance), `Autumn'`) ; pousse : mix vers (0,75 ; 0,85 ; 0,45) avec le poids 0,5·`SpringFlush` ; floraison : mix vers `bloomColor` de l'essence (`phenology.json`, transmis dans la description de spéciale) avec le poids 0,6·`Bloom` (texture de floraison propre à l'essence au plan 92).
- Maillage : variante nue si `Leaf` < 0,1 et `bareVariants`, choisie au chargement de la spéciale ; sinon feuillue.
- Herbe : couleur = mix(teinte jaunie (0,62 ; 0,55 ; 0,36), teinte actuelle, `GrassGreen01`) ; même facteur sur les surfaces d'herbe des textures AC (classe herbe de `MaterialClasses`).
