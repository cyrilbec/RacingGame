# Contrat — balai : bourrelet, transport centrifuge, dépôt, film résiduel

Lu par les prompts 09 et 11. Repère, types, `WindscreenBladeGeometry` et ordre du pas : [contrat-api.md](contrat-api.md). Film : [contrat-film.md](contrat-film.md).

## État

Par balai b : `bead[b, k]` (m³), k ∈ [0 ; 16), classe radiale `r_k = r_in + (k + 0,5)Δr`, `Δr = (r_out − r_in)/16` ; `dir[b]` ∈ {−1, 0, +1} (0 au `Reset`). Lectures : `BladeBeadVolume(b) = Σ_k bead[b, k]`, `internal ReadOnlySpan<float> BeadBins(int blade)`. `V_min = 1,413717e-11` m³.

## Par sous-pas, pour chaque balai (angles φ0 → φ1 du sous-pas, contrat api)

```
s = sign(φ1 − φ0)   (0 si égaux)
si s ≠ 0 :
    lo = min(φ0, φ1) ; hi = max(φ0, φ1) ; dlo = d(lo) ; dhi = d(hi)      // une paire sin/cos par borne
    Dans le secteur (p) : rel = p − P ; r² ∈ [r_in² ; r_out²] et Sense·cross(dlo, rel) ≥ 0 et Sense·cross(rel, dhi) ≥ 0
        (valable si hi − lo < π ; sans atan2 par goutte)
    Gouttes dans le secteur : bead[b, k(r)] += V ; goutte retirée          // k(r) = clamp((int)((r − r_in)/Δr), 0, 15)
    Cellules du film : boîte des 4 points P + {r_in, r_out}·{dlo, dhi}, élargie d'une cellule (si hi − lo > 0,2 : boîte du disque r_out),
        bornée à la grille ; centre c dans le secteur → h_res = WiperResidualMeters·S(|c − P|) ;
        si h > h_res : bead[b, k] += (h − h_res)·CellArea ; h = h_res
    Transport centrifuge (k = 15 → 0) : ω = (φ1 − φ0)/h ; frac = min(1, ω²·r_k·BeadMobilitySeconds·h/Δr) ;
        m = bead[b, k]·frac ; bead[b, k] −= m ; k < 15 → bead[b, k+1] += m ; k = 15 → dépôt(P + r_out·d(φ1), m)
si dir[b] ≠ 0 et s ≠ dir[b] (retournement ou arrêt) :
    pour chaque k, bead[b, k] > 0 : a_k = ContactRadiusMeters(bead, ContactAngleRad) ; δ = (a_k + 1e-3)/r_k ;
        dépôt(P + r_k·d(φ0 + dir[b]·δ), bead[b, k]) ; bead[b, k] = 0        // juste au-delà de la fin de course
dir[b] = s
dépôt(p, V) : p dans la vitre, V ≥ V_min et Count < Capacity → Add(p, V) ; sinon film(cellule(p)) += V/CellArea
              (p hors vitre → EdgeLostVolume)
```

Stries : `S(r) = 1 + 0,6·sin(2πr/0,011)·sin(2πr/0,037)` ∈ [0,4 ; 1,6] (irrégularités de la lèvre, figées).

## Cas de référence (scénario `pare-brise simulé : balai`)

Vitre par défaut, un balai : `PivotGlassMeters` (0,4 ; 0,05), `ZeroDirectionGlass` (1 ; 0), `Sense` +1, r_in 0,15, r_out 0,6. Angle triangulaire 0 → 1,5 rad en 0,5 s puis retour à 0 en 0,5 s (3 rad/s), `Step(1/240, 0, 0, (0, 0, g), [φ], 0)` avec φ à la fin de l'appel. `TrailThicknessMeters = 0`.
- Goutte a = 1,6 mm (V = 4,127401e-9) en polaire (r 0,4 ; φ 0,75) = (0,692676 ; 0,322656) : à t = 0,30 s `Count` = 0 et `BladeBeadVolume(0)` = V à 1e-6 près (relatif) ; à t = 0,51 s `BladeBeadVolume(0)` = 0 et au moins une goutte de φ polaire ∈ ]1,5 ; 1,6[ ; `VolumeOnGlass()` conservé à 1e-6 près sur tout l'essai.
- Gouttes hors couronne (r 0,1 : (0,473169 ; 0,118164) ; r 0,65 : (0,875598 ; 0,493065)) : X, Y inchangés au bit près après 1 s.
- Film : `Film.Fill(2e-5)` au départ ; à t = 0,5 s, cellules de centre r ∈ [0,17 ; 0,58], φ ∈ [0,1 ; 1,4] : h ≤ 4e-6 ; cellule de centre le plus proche de (1,3 ; 0,7) : h ≥ 1,9e-5 ; le long de φ = 0,75, r ∈ [0,2 ; 0,55], max/min des résidus > 2 (stries).
- Arrêt : angle 0 → 0,75 en 0,25 s puis constant, vitre `Fill(2e-5)` : au premier appel à angle constant `BladeBeadVolume(0)` = 0 et `Count` > 0.
- Centrifuge : rotation à 3 rad/s de 0 à 0,9 rad, `Fill(2e-5)` : barycentre des classes `Σ k·bead_k / Σ bead_k` supérieur d'au moins 0,1 à celui du même essai avec `BeadMobilitySeconds = 0`.
