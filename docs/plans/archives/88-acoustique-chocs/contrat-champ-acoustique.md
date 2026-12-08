# Contrat — champ acoustique précalculé

Deux fichiers par circuit, `content/stages/<id>/acoustics.json` (en-tête) et `acoustics.bin` (couches, compressées zlib). Produits par `tools/content/acoustics/bake_acoustics.py`, lus par `RacingGame.Audio.AcousticField`.

## En-tête

```json
{ "version": 1, "cellSizeMeters": 2.0, "originX": -812.0, "originY": -604.0, "width": 812, "height": 655,
  "compression": "zlib", "layers": ["open", "meanDist", "meanHeight", "cover", "coverHeight", "material"],
  "generator": "bake_acoustics.py 1", "sourceGlb": "imola_circuit_2024_layout.glb" }
```

Repère ISO 8855 du jeu (x, y horizontaux, z haut, m). Cellule `(ix, iy)` = carré de coin `(originX + ix·taille, originY + iy·taille)`. `acoustics.bin` décompressé = 6 couches de `width·height` octets, couche après couche, rangée `iy` puis `ix`.

## Couches (un octet par cellule)

| Couche | Sens | Codage | Hors couloir |
|---|---|---|---|
| open | part des 16 rayons horizontaux (pas 22,5°) sans obstacle à moins de 40 m | × 255 | 255 |
| meanDist | distance moyenne des rayons touchés | 0,25 m par unité, 255 = aucun | 255 |
| meanHeight | hauteur moyenne au-dessus du sol des obstacles touchés | 0,25 m par unité, plafond 254 | 0 |
| cover | part des 25 cellules (5 × 5) centrées ayant une couverture | × 255 | 0 |
| coverHeight | hauteur au-dessus du sol de la couverture la plus basse de la cellule | 0,25 m par unité, 255 = aucune | 255 |
| material | matière de l'obstacle de la cellule (`ImpactMaterial`) | 0 None, 1 Concrete, 2 Armco, 3 Tyres, 4 Fence, 5 Building, 6 Grandstand, 7 Ground | 0 |

## Précalcul (2,5D)

- Couloir : cellules à moins de 40 m de l'axe de `route.json` ; sol d'une cellule = z du point d'axe le plus proche.
- Sources, toutes ramenées en ISO : triangles du `.glb` (repère d'écriture de `write_visual_glb`, `import_ac_track.py` ~l.441, à inverser), boîtes d'`obstacles.json` (matière Concrete), objets de `trackside.json` (tyre → Tyres h 1,0 m ; armco_rail, armco_post → Armco h 0,75 m ; fence_post → Fence h 2,5 m ; pole, street_lamp → ignorés), tribunes et bâtiments de `dressing.json` (Grandstand ou Building, hauteur d'après l'emprise connue ; type inconnu → ignoré et compté).
- Triangles échantillonnés tous les 1 m (barycentrique) ; point de hauteur `h = z − sol` : `0,4 ≤ h ≤ 25` et triangle quasi vertical (`|nz| < 0,5`) ou `h ≤ 3` → obstacle (`hauteurMax` de la cellule) ; triangle horizontal ou tourné vers le bas et `h ≥ 3` → couverture (`coverHeight` = plus petit h). Matière d'un triangle du `.glb` : Concrete, sauf cellule déjà marquée par trackside ou dressing.
- Rayons : pas d'une demi-cellule jusqu'à 40 m ; premier obstacle de `hauteurMax ≥ 0,6 m` = touché.
- **Contrôle d'alignement obligatoire** : sous au moins 95 % de 200 points d'axe tirés régulièrement, le `.glb` a de la géométrie à moins de 0,5 m en z ; sinon l'outil échoue (repère faux).
- Rapport imprimé : temps, cellules, tronçons couverts (abscisse de début et de fin le long de l'axe, en m, `cover ≥ 0,5` sur l'axe), part de l'axe avec `open < 0,5`.

## Lecture (`AcousticField`)

```csharp
public sealed class AcousticField : IImpactMaterialLookup
{
    public static AcousticField? Load(string stageDirectory, Action<string>? log); // absent → null ; version ≠ 1 ou taille fausse → null + message
    public AcousticSample Sample(Vector3 isoPosition);                             // bilinéaire sur 4 cellules ; hors grille → ouvert
    public ImpactMaterial MaterialAt(Vector3 isoPosition);                          // cellule, sinon plus proche non-None en 3×3 puis 5×5, sinon None
}
public readonly record struct AcousticSample(float Open01, float MeanDistMeters, float MeanHeightMeters, float Cover01, float CoverHeightMeters);
```

Bilinéaire : `meanDist` « aucun » vaut 40 m, `coverHeight` « aucune » vaut 0 avec un poids nul pour la moyenne de hauteur. Ouvert = `(1, 40, 0, 0, 0)`.
