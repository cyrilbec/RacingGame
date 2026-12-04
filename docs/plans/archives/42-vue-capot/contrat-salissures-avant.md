# Contrat — insectes et gomme sur l'avant

Lu par le prompt 08.

## État (`src/RacingGame.Client/Vehicle/VehicleSurfaceState.cs`)

Deux niveaux nouveaux, [0, 1], même cycle de vie que la saleté existante (mêmes remises à zéro) :

```
v = FrameView.Dynamics.SpeedMps ; dx = v · dt
Bugs01          += (1 − Bugs01)          · dx / 150 000   si v > 15 m/s
RubberSpecks01  += (1 − RubberSpecks01)  · dx / 300 000   si v > 15 m/s et aucune roue hors-piste
```

« Hors-piste » : même test que le compteur `off` existant (~l.95 : `Grass`, `Gravel`, `Sand`, `Dirt`).
Référence : 6 km à 50 m/s, pas de 1/60 s → `Bugs01 = 0,03921` ± 1e-4 ; `RubberSpecks01 = 0,01980` ± 1e-4.

## Shader (`CarSurfaceCommon.gdshaderinc`, à côté de `surface_dirt` ~l.49-64)

- Uniformes `bugs` et `rubber_specks` (float, [0, 1], défaut 0), envoyés par `VehicleSurfaceMaterials` (~l.263-280) avec `dirt_*`.
- Masque d'orientation : `facing = dot(N_voiture, avant)` ; `mask = smoothstep(0.2, 0.7, facing)` (surfaces tournées vers l'avant : bord du capot, pare-chocs, rétroviseurs).
- Insectes : cellules procédurales en repère voiture (comme les gouttes, ~l.67-98), taches de 2 à 6 mm, densité `bugs · mask` ; couleur entre ocre clair et brun, rugosité 0,6, vernis atténué dessous.
- Gomme : points noirs de 1 à 3 mm, densité `rubber_specks · mask`, plus forte sous 0,5 m de hauteur en repère voiture ; rugosité 0,9.
- Rôles concernés : `paint` et carbone ; pas les vitres ni les jantes.
