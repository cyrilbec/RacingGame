# Contrat — film eulérien et sillages

Lu par les prompts 09 et 10. Repère, types, ordre du pas : [contrat-api.md](contrat-api.md) ; air local et `g_t` : [contrat-forces.md](contrat-forces.md) (`U = BoundaryLayerFactor·(a_t.X + m_x a_t.Y, m_y a_t.Y)`).

Version unique (réécriture du 2026-11-29, décisions utilisateur) : grille 128 × 64, bridage de vitesse à la place du cap de sous-pas, perlage en aire de cellule, épaisseur de trace 8e-6 m, scénarios en coordonnées physiques, séchage compté dans le bilan.

## 1. Grille

- `CellsX × CellsY` = **128 × 64** (`WindscreenDropSpecs.FilmCellsX/Y`). `Δx = W/CellsX` (10,94 mm), `Δy = H/CellsY` (12,5 mm), `CellArea = Δx·Δy` (1,367e-4 m²), centre `((i + 0,5)Δx, (j + 0,5)Δy)`, épaisseur `h` (m).
- Volume du film `= Σ h·CellArea` (somme en double). Tableaux préalloués : épaisseur, travail, vitesses, facteurs d'air par cellule (calculés une fois à la construction).
- Les scénarios repèrent une cellule par ses coordonnées physiques et la grille via `Film.CellsX/Y` ; aucun indice de cellule n'est codé en dur.

## 2. Pas du film (une fois par appel de `Step`, après les sous-pas)

Au début de l'appel, avant les sous-pas : marquer les cellules candidates au perlage (`h > BeadUpThicknessMeters`).

`n_f = ceil(dt / (1/60))`, `h_f = dt / n_f`. Pour chaque sous-pas de film, dans l'ordre :

1. **Spray** : `q = sprayKgPerM2PerS/1000` (m/s) ; `h += q·h_f·2(1 − η_j)`, `η_j = (j + 0,5)/CellsY`.
2. **Séchage** : si `rain < 0,01 mm/h` et `spray ≤ 0` : `h *= e^(−h_f/DryingSeconds)` ; l'eau retirée s'ajoute à `DryingLostVolume`. Même règle que `WindscreenWater.cs`.
3. **Vitesses** : `τ = ½ ρ_air C_f |U| U`, `u = h τ/(2μ) + ρ g_t h²/(3μ)` (μ = 1e-3, vecteur vitre). **Bridage** : chaque composante est bornée, `|u_x| ≤ 0,25·Δx/h_f`, `|u_y| ≤ 0,25·Δy/h_f` (à 60 Hz : 0,164 et 0,1875 m/s). Un film épais s'écoule à vitesse bornée au lieu d'exploser en h².
4. **Advection amont, un sous-pas par pas de film** : flux aux faces `u_f = ½(u_g + u_d)`, donneur amont, flux d'épaisseur `u_f·h_donneur·h_f/Δ`, depuis l'état de début de sous-pas ; bords en sortie seule (`EdgeLostVolume`). Avec le bridage, les quatre flux sortants d'une cellule valent au plus son contenu : pas d'épaisseur négative, aucune eau créée ni écartée.
5. **Perlage** : pour les seules cellules marquées au début de l'appel (l'excédent apporté pendant l'appel, par la coalescence ou les impacts, se perle à l'appel suivant) et encore `> h_perle` : `Add(centre, (h − h_perle)·CellArea)` si `Count < Capacity`, puis `h = h_perle`.

## 3. Sillage d'une goutte qui glisse (dans l'intégration, après le déplacement)

L'épaisseur de trace ne dépend pas de la résolution : la bande déposée a au moins la largeur d'une cellule perpendiculairement au mouvement, donc une traversée de cellule laisse `TrailThicknessMeters` dans la cellule.

```
si non Pinned et TrailThicknessMeters > 0 :
    n = perpendiculaire unitaire à v ; Δperp = Δx·|n.x| + Δy·|n.y|
    w = max(2a, Δperp)
    dV = min(V, w·TrailThicknessMeters·|v|·h) ; V −= dV ; film(cellule(x, y)) += dV / CellArea
    a = ContactRadiusMeters(V, ContactAngleRad)
    si V < V_min = 1,413717e-11 (D = 0,3 mm) : film(cellule) += V / CellArea ; goutte retirée
```

`TrailThicknessMeters` = **8e-6 m** (défaut de `WindscreenDropSpecs` et scénarios).

### Filet (calcul)

Goutte V30 : a = 3,0 mm ; rétention sèche `F = σ·2a·(cos40° − cos70°) = 1,83e-4 N` ; pesanteur le long de la vitre `m·g·sin(0,5) = 1,28e-4 N`. Elle glisse si `WetFactor < 0,70`, soit `h_cellule ≥ 6,0 µm` (`WetFactor = 1 − ½·min(1, h/10 µm)`). Hors trace : sèche, immobile.

## 4. Bilan de masse

```
VolumeOnGlass = Σ V_gouttes + Σ h·CellArea
VolumeOnGlass + SplashLost + EdgeLost + DryingLost = ImpactVolume + SprayVolume + volume initial posé (Fill/Set/Add)
```

Les scénarios à pluie nulle (sillage, plafond) ajoutent `DryingLostVolume`. Pas de compteur de volume écarté.

## 5. Budget

4 096 gouttes, pluie 50 mm/h, air (−30 ; 0 ; 0), vibrations, un balai, 600 appels `Step(1/60)` : 0 octet alloué, ≤ 1,5 ms par appel. Un sous-pas d'advection par appel ; coût du film : vitesses (bridage compris), advection, marquage et perlage sur 8 192 cellules.

## 6. Scénarios (`pare-brise simulé : film et sillages`, plafond, budget)

Coordonnées physiques ; seuils inchangés hormis ceux listés ci-dessous.

- Spray : 0,01 kg/m²/s, pluie 0, 60 appels : `VolumeOnGlass + EdgeLost = 1,12e-5` (1e-3) ; moyenne ligne 0 > 10 × ligne haute.
- Séchage : `Fill(1e-5)`, 900 × `Step(0,1)` : cellule du point (0,705 ; 0,406) = 3,6788e-6 (1 %).
- Perlage : vitre sèche, cellule du point (0,705 ; 0,406) à 6e-5, 1 appel : cellule = 4e-5 exactement, Count = 1, goutte au centre de la cellule (± 1e-6), **V ∈ [0,878 ; 1,0] × 2e-5 × CellArea**.
- Advection : tache de 2e-5 sur 0,09 × 0,11 m centrée en (0,705 ; 0,40), 300 appels : air (−30 ; 0 ; 0) → centre de gravité monté de 10 à 60 mm ; air nul → descendu.
- Sillage : a = 4 mm en (0,701 ; 0,7), `TrailThicknessMeters` = 8e-6, 120 × `Step(1/240)` : `Film.Volume() > 0` ; `VolumeOnGlass + DryingLost` conservé à 1e-6 relatif ; cellule (0,701 ; 0,6) > 1e-7 ; cellule (0,75 ; 0,6) = 0.
- Filet : goutte a = 3 mm sur la trace en (0,701 ; 0,62) : Y baisse en 120 appels ; la même en (0,75 ; 0,62) ne bouge pas.
- Plafond : 2 gouttes V70 à 5 mm l'une de l'autre : Count = 1 (perlage différé), rayon 8 mm, `Film.Volume() > 0`, `VolumeOnGlass + DryingLost` = avant à 1e-6.
- Bilan : pluie 20 mm/h, air (−20 ; 0 ; 0), 600 appels, sans balai : `|VolumeOnGlass + Splash + Edge − Impact| ≤ 1e-3·Impact`.

## 7. Valeurs de grille transposées (2026-11-29)

Scénarios : indices de cellule `64·256 + 128` → repérage par point physique ; centre X `0,702734` → `0,705469` et Y `0,403125` → `0,40625` (centre de la cellule (64 ; 32) de la grille 128 × 64, remplacé par le calcul depuis la grille) ; bande de volume de perlage `[6,0e-10 ; 6,836e-10]` (2e-5 × aire 3,418e-5 de 256 × 128) → `[0,878 ; 1,0] × 2e-5 × CellArea` ; tache d'advection `i ∈ [120 ; 136], j ∈ [56 ; 72]` → repérage par coordonnées (0,66–0,75 ; 0,345–0,455).

Seuil modifié : épaisseur de trace du scénario sillage et du défaut `WindscreenDropSpecs` : `5e-6` → `8e-6` (le filet exige `h_cellule ≥ 6 µm`).
