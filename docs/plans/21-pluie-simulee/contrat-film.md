# Contrat — film eulérien et sillages

Lu par les prompts 09 et 10. Repère, types et ordre du pas : [contrat-api.md](contrat-api.md) ; air local et `g_t` : [contrat-forces.md](contrat-forces.md) (rappel : `U = BoundaryLayerFactor·(a_t.X + m_x a_t.Y, m_y a_t.Y)`).

## Grille

`CellsX × CellsY` (256 × 128) cellules sur `[0 ; W] × [0 ; H]`, `Δx = W/CellsX`, `Δy = H/CellsY`, centre `((i + 0,5)Δx, (j + 0,5)Δy)`, épaisseur `h` (m) ; tableau de travail préalloué pour l'advection. Volume `= Σ h·CellArea` (somme en double).

## Pas du film (une fois par appel de `Step`, après les sous-pas)

`n_f = ceil(dt / (1/60))`, `h_f = dt / n_f`, puis pour chaque sous-pas de film, dans l'ordre :
1. **Spray** : `q = sprayKgPerM2PerS / 1000` (m/s) ; `h += q·h_f·2(1 − η_j)`, `η_j = (j + 0,5)/CellsY` (moyenne 1, plus au bas de la vitre : gouttelettes 0,01-0,3 mm, trop fines pour être suivies une à une).
2. **Séchage** : si `rain < 0,01` et `spray ≤ 0` : `h *= e^(−h_f/DryingSeconds)`.
3. **Advection** : au centre de chaque cellule, `τ = ½ ρ_air C_f |U| U` (Pa, vecteur vitre), `u = h τ/(2μ_eau) + ρ_eau g_t h²/(3μ_eau)` (m/s). Faces : `u_f = ½(u_gauche + u_droite)`, donneur = amont de `u_f`, flux d'épaisseur `u_f·h_donneur·h_a/Δ` retiré au donneur, ajouté au receveur ; calcul depuis l'état de début du sous-pas (tableau de travail). Bords : sortie seule, volume vers `EdgeLostVolume`. Si `max|u|·h_f / min(Δx, Δy) > 0,5`, découper en `n_a = ceil(…/0,5)` sous-pas `h_a = h_f/n_a`.
4. **Perlage** : si `h > BeadUpThicknessMeters` et `Count < Capacity` : `Add(centre, (h − h_perle)·CellArea)`, `h = h_perle` (un film trop épais se rompt en gouttes).

## Sillage d'une goutte qui glisse (dans l'intégration, après le déplacement)

```
si non Pinned et TrailThicknessMeters > 0 :
    dV = min(V, 2a·TrailThicknessMeters·|v|·h) ; V −= dV ; film(cellule(x, y)) += dV / CellArea
    a = ContactRadiusMeters(V, ContactAngleRad)
    si V < V_min = 1,413717e-11 (D = 0,3 mm) : film(cellule) += V / CellArea ; goutte retirée
```
Une goutte suivante sur la trace voit `WetFactor(h)` < 1 (contrat forces) : les filets suivent les chemins déjà mouillés.

## Cas de référence (scénario `pare-brise simulé : film et sillages`)

Air nul et f = (0, 0, g) sauf mention ; « cellule (128, 64) » : centre (0,702734 ; 0,403125).
- Spray 0,01 kg/m²/s, pluie 0, 60 appels `Step(1/60)` : `VolumeOnGlass() + EdgeLostVolume` = 1,12e-5 m³ à 1e-3 près ; moyenne de la ligne 0 > 10 × celle de la ligne 127.
- Séchage : `Film.Fill(1e-5)`, 900 appels `Step(0,1)` sans pluie : cellule (128, 64) = 3,6788e-6 ± 1 %.
- Perlage : vitre sèche, `Set(128, 64, 6e-5)`, 1 appel `Step(1/60)` : cellule = 4e-5 exactement, `Count` = 1, goutte au centre de la cellule (± 1e-6), V ∈ [6,0e-10 ; 6,836e-10].
- Advection : tache 2e-5 m sur les cellules i ∈ [120 ; 136], j ∈ [56 ; 72], 300 appels `Step(1/60)` : air (−30, 0, 0) → centre de gravité du film monté de 10 à 60 mm (attendu ≈ 30 mm, ū ≈ 6,25 mm/s) ; air nul → descendu (< 0).
- Sillage : a = 4 mm en (0,701 ; 0,7), `TrailThicknessMeters` = 5e-6, 120 appels `Step(1/240)` : `Film.Volume()` > 0, `VolumeOnGlass()` conservé à 1e-6 près (relatif), cellule de (0,701 ; 0,6) > 1e-7 m, cellule de (0,75 ; 0,6) = 0.
- Filet : puis goutte a = 3 mm (immobile sur vitre sèche) posée en (0,701 ; 0,62) : Y baisse en 120 appels ; la même en (0,75 ; 0,62) ne bouge pas.
- Bilan : pluie 20 mm/h, air (−20, 0, 0), 600 appels `Step(1/60)`, sans balai : `|VolumeOnGlass() + SplashLostVolume + EdgeLostVolume − ImpactVolume|` ≤ 1e-3·`ImpactVolume`.
