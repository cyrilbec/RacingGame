# Contrat — matrice de couleur publiée

Lu par les prompts 05, 06, 07, 08, 09. Un prompt peut ajouter, pas renommer.

## Clés d'auteur (`content/stages/<circuit>/materials_look.json`)

| Emplacement | Clés | Bornes | Défaut |
|---|---|---|---|
| calque `RoadTone` de `layers` | `albedo` (existant, sert de gain), `saturation`, `tint` | `albedo` 0,3 à 1,5 ; `saturation` 0 à 1,5 ; `tint` = `[r, v, b]`, chaque terme 0,5 à 1,5 | 1 ; 1 ; `[1, 1, 1]` |
| `vegetation.grass` (herbe : sol herbeux et brins) | `gain`, `saturation`, `tint` | `gain` 0,3 à 1,5 ; les deux autres comme ci-dessus | idem |
| `vegetation.foliage` (feuilles des arbres et buissons) | `gain`, `saturation`, `tint` | idem | idem |

Valeur hors bornes : ramenée à la borne, comme `Bounded` de `StageVocabulary`. `roughness` de `RoadTone` et `vegetation.alphaCutoffFloor` ne changent pas. Les multiplicateurs sont perceptuels : 0,78 assombrit l'image d'environ 22 %.

## Formule (cœur seul)

Avec `G = gain^2,2`, `T_i = tint_i^2,2`, `s = saturation`, `w = (0,2126 ; 0,7152 ; 0,0722)` :

`M[i][j] = G × T_i × (s × δ_ij + (1 − s) × w_j)` (`δ_ij` = 1 si `i = j`, sinon 0), calcul en `double`, publication en `float`.

Les trois clés absentes, ou toutes à leur défaut : pas de matrice (`null`), le client ne fait rien et l'image reste celle d'avant. `SoilDetail.tintScale` suit la même convention : valeur publiée = `tintScale^2,2`.

Cas de référence (à 1e-4 près) :

| Entrée | Matrice (lignes) |
|---|---|
| `albedo` 1, rien d'autre | `null` |
| `albedo` 0,78 | diagonale 0,57891 |
| `albedo` 0,72 | diagonale 0,48544 |
| `gain` 0,9, `saturation` 0,5 | `[0,48086 ; 0,28362 ; 0,02863]`, `[0,08431 ; 0,68017 ; 0,02863]`, `[0,08431 ; 0,28362 ; 0,42519]` |
| `tint` `[0,9 ; 1 ; 1,1]` | diagonale `0,79311 ; 1 ; 1,23329` |
| `tintScale` 0,78 | `TintScale` publié 0,57891 |

Contrôle du quatrième cas : appliquée à la couleur linéaire `(0,10 ; 0,20 ; 0,04)`, elle donne `(0,10596 ; 0,14561 ; 0,08216)`.

## Types et noms

- Cœur : `ColorTone.Matrix(float? gain, float? saturation, (float R, float G, float B)? tint)` rend un `ColorMatrix?`, dans `src/RacingGame.Frontend/Scene/ColorTone.cs` (nouveau).
- Contrat (`src/RacingGame.Host.Contract/StageLook.cs`) : `public readonly record struct ColorMatrix(float M00, float M01, float M02, float M10, float M11, float M12, float M20, float M21, float M22)` ; `SurfaceLayer.Color` (`ColorMatrix?`, calque `RoadTone`) remplace `SurfaceLayer.Albedo`, qui disparaît ; `VegetationLook(float? AlphaCutoffFloor, ColorMatrix? Grass = null, ColorMatrix? Foliage = null)`, publié dès qu'un des trois est présent. `SurfaceLayer.TintScale` garde son nom et porte le facteur linéaire.
- JSON natif (`SceneDescriptionJson.cs`) : `look.layers[].color`, `look.vegetation.grass`, `look.vegetation.foliage` = tableau de neuf nombres, ligne par ligne (`M00, M01, M02, M10…`), clé omise si `null` ; la clé `albedo` des calques disparaît.

## Application dans un client

`c' = max(M × c, 0)` : `c'_i = M[i][0] × c_r + M[i][1] × c_v + M[i][2] × c_b`. `c` est la couleur de base linéaire du matériau, après sa texture et ses autres teintes (`SlabTint`, teinte et plafond du sol, palette de saison), avant l'éclairage. Aucune autre formule, aucun littéral : les neuf nombres viennent du contrat.

| Matrice | Matériaux |
|---|---|
| `SurfaceLayer.Color` | ceux que désigne le `match` du calque `RoadTone` (à la place du facteur d'albédo actuel, sans puissance côté client) |
| `VegetationLook.Grass` | sol herbeux (matériaux qui reçoivent `GroundLook`) et brins d'herbe |
| `VegetationLook.Foliage` | feuillage de la spéciale et végétation plantée, cartes et imposteurs compris : les matériaux qui reçoivent déjà `AlphaCutoffFloor` |

## Scénario de contrôle (prompt 05)

« frontière : matrices de couleur (cas de référence, bornes, clés absentes, quatre circuits) », méthode `FrontiereSceneScenarios.VerifyColorMatrices`, enregistré à côté de `VerifyRenderLook`. Il vérifie : chaque cas de référence à 1e-4 près ; le retour aux bornes ; `null` pour les clés absentes ; et, sur le contenu des quatre circuits, sans valeur recopiée (le contenu changera aux prompts 08 et 09), que chaque calque `RoadTone` publie la matrice de `ColorTone.Matrix` pour ses clés relues dans le JSON, et que `VegetationLook.Grass` et `VegetationLook.Foliage` sont publiés si et seulement si leur bloc d'auteur existe.

## Étape du prompt 05

En attendant les prompts 06 et 07, les clients suivent seulement le changement de contrat : Godot lit la diagonale de `SurfaceLayer.Color` (`M00`, `M11`, `M22`) comme facteur de `albedo_color` ; Unreal reçoit `color` et `tintScale` déjà linéaires, donc `MF_RgRoadTone` et le détail de sol perdent leur puissance 2,2 et `layer_road_tone` pose la diagonale.

## Cuisson et effet attendu

Unreal cuit ces valeurs à l'import (`rg_look_import.py`, comme `GroundLook.Tint`) : chaque matrice devient trois paramètres vectoriels du matériau (une ligne chacun, identité par défaut : `(1,0,0)`, `(0,1,0)`, `(0,0,1)`), le matériau fait trois produits scalaires sur la couleur de base, et la table de `rg_look_import.py` gagne les entrées `("VegetationLook", "Grass")` et `("VegetationLook", "Foliage")`. La fonction de matériau de la chaussée remplace son facteur d'albédo par la matrice. Godot pose un uniforme `mat3` (identité par défaut) au chargement. Avec le contenu actuel, l'image d'Unreal ne doit pas changer ; celle de Godot fonce là où `albedo` ou `tintScale` diffèrent de 1 (Daytona, Road Atlanta).
