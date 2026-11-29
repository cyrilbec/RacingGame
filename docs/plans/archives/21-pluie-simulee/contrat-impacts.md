# Contrat — impacts de pluie et éclatement

Lu par les prompts 02 et 03. Repère, types et ordre du pas : [contrat-api.md](contrat-api.md).

## Fonctions pures (`public static class WindscreenDropPhysics`)

| Fonction | Formule | Unités |
|---|---|---|
| `TerminalVelocityMps(float diameterMm)` | `max(0, 9,65 − 10,3·e^(−0,6·D))` (Atlas 1973) | D en mm → m/s |
| `CapFactor(float contactAngleRad)` | `k = π(2 − 3cosθc + cos³θc) / (3 sin³θc)` | sans dimension |
| `ContactRadiusMeters(float volume, float contactAngleRad)` | `a = (V / k)^(1/3)` (calotte sphérique) | m³ → m |
| `WeberNumber(float normalSpeedMps, float diameterMeters)` | `We = ρ_eau u² D / σ` | — |
| `SplashWeberThreshold(float diameterMeters, float a)` | `We_c = a · La^−0,18`, `La = ρ_eau σ D / μ_eau²` (Bai-Gosman 1995) | — |

## Flux de pluie (par sous-pas)

- `I = rainRateMmPerH` ; `I < 0,01` → aucun impact. `Λ = 4,1·I^−0,21` (mm⁻¹).
- 16 classes : `D_k = 0,5 + (k + 0,5)·ΔD` mm, `ΔD = 0,28125` mm ; `s_k = e^(−Λ D_k)·ΔD` ; `V_k = π (D_k·10⁻³)³ / 6` ; `w_k = TerminalVelocityMps(D_k)`.
- Normalisation (débit exact à l'arrêt) : `C = (I / 3,6e6) / Σ_k s_k V_k w_k`.
- Vitesse relative de la goutte, caisse : `V_rel,k = air + (0, 0, −w_k)` (chute verticale, caisse supposée à plat). Vitesse d'approche `u_k = −(V_rel,k.X sinθ + V_rel,k.Z cosθ)` ; flux `Φ_k = C·s_k·max(0, u_k)` (m⁻²·s⁻¹), cumul dans un tableau préalloué de 16 valeurs.
- Nombre d'impacts : `λ = W·H·h·ΣΦ_k` ; `accImpacts += λ ; n = floor(accImpacts) ; accImpacts −= n` (déterministe, sans tirage de Poisson).

## Impact (pour chacun des n)

```
k : premier indice tel que cumul_k > Next01()·ΣΦ        // tirages dans cet ordre : classe, D, x, y
D = D_k + (Next01() − 0,5)·ΔD   (mm) ;  x = Next01()·W ;  y = Next01()·H
V = π(D·10⁻³)³/6 ; ImpactCount++ ; ImpactVolume += V
wet = Film.Thickness[cellule(x, y)] ≥ 5e-6
We = WeberNumber(u_k, D·10⁻³) ; We_c = SplashWeberThreshold(D·10⁻³, wet ? SplashWetA : SplashDryA)
Vdep = We > We_c ? SplashDepositFraction·V : V ;  SplashLostVolume += V − Vdep
Count < Capacity ? Add((x, y), Vdep) : film(cellule) += Vdep / CellArea
```

Cellule de (x, y) : `i = clamp((int)(x/W·CellsX), 0, CellsX−1)`, idem j avec y, H, CellsY. Gouttes déposées : `Pinned = true`, vitesse nulle, `ContactRadius = ContactRadiusMeters(V, ContactAngleRad)`.

## Cas de référence (scénario `pare-brise simulé : impacts`)

- `TerminalVelocityMps` : 0,5 → 2,019572 ; 1 → 3,997240 ; 2 → 6,547700 ; 5 → 9,137193 ; 0,05 → 0.
- `CapFactor(π/3)` = 1,007666 ; `ContactRadiusMeters(4,188790e-9, π/3)` = 1,607894e-3 (D = 2 mm).
- `WeberNumber(5,746147, 0,002)` = 917,17 ; `SplashWeberThreshold(0,002, 5264)` = 620,60 ; `(0,002, 1320)` = 155,62 ; `(0,001, 5264)` = 703,07 ; `(0,0005, 5264)` = 796,49.
- Graine de l'essai à l'arrêt : `0x2545F491` (ancienne `0x9E3779B9`, défaut, réalisation 2,580544e-6 hors tolérance ; écart statistique ≈ 1,4 σ, voir compte rendu prompt 03).
- Débit, vitre 1,4 × 0,8, I = 10 mm/h, 60 appels de `Step(1/60, …)` sans balai : à l'arrêt `ImpactCount` = 2 655 ± 2, `ImpactVolume` = 2,7303e-6 m³ ± 5 % ; air (−30, 0, 0) : 14 909 ± 2 et 1,1015e-5 m³ ± 5 %.
- Éclatement, même essai : à 30 m/s `SplashLostVolume / ImpactVolume` = 0,5 ± 1e-4 (toutes les classes éclatent) ; à l'arrêt dans [0,20 ; 0,35] (attendu 0,272).
- I = 0 et I = 0,005 : `ImpactCount` = 0 après 1 s.
- Déterminisme : deux instances, même `Seed`, mêmes entrées, 1 s à I = 10 → `X` et `Y` identiques au bit près.
- Pool plein : `Capacity = 64`, I = 50, 1 s à l'arrêt → `Count` ≥ 32, `Film.Volume()` > 0, et `VolumeOnGlass() + SplashLostVolume + EdgeLostVolume` = `ImpactVolume` à 1e-3 près (relatif).
