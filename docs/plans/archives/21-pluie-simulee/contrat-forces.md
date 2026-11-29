# Contrat — forces sur une goutte et intégration

Lu par les prompts 02, 04, 06 et 07. Repère, types et ordre du pas : [contrat-api.md](contrat-api.md). Constantes : ρ_eau, σ, μ_eau, ρ_air de `WindscreenDropPhysics`.

## Fonctions pures (`WindscreenDropPhysics`, suite)

| Fonction | Formule |
|---|---|
| `AdhesionForceN(float contactRadius, float advancingRad, float recedingRad, float wetFactor)` | `σ·2a·(cosθ_R − cosθ_A)·wetFactor` (Furmidge) |
| `WetFactor(float filmMeters)` | `1 − 0,5·min(1, max(0, h) / 10e-6)` (vitre déjà mouillée : hystérésis réduite) |
| `FrontalAreaFactor(float contactAngleRad)` | `k_f = (θc − sinθc cosθc) / sin²θc` (aire frontale = k_f a²) |
| `DragForceN(float contactRadius, Vector2 relativeAirMps, float dragCoefficient, float frontalFactor)` | `½ ρ_air C_d k_f a² |U| U` (vecteur vitre, N) |
| `AirflowFactors(float x, float y, float width, float height, float parkLine)` | `(m_x, m_y)` ci-dessous |

Carte d'écoulement (ξ = 2x/W − 1, η = y/H, y_p = `ParkLineMeters`) :
- `m_x = 0,4·ξ·η` (évasement vers les montants, croissant vers le haut) ;
- `m_y = (1 − e^(−y/0,15))·(1 + 0,15(1 − ξ²))·(1 + 0,3η²)·(1 − 0,5 e^(−((y − y_p)/0,04)²))` (stagnation en bas, accélération au centre, aspiration en haut, sillage des balais parqués).

`internal sealed class WindscreenAirflow` : `(65 × 33)` nœuds `x_i = i·W/64`, `y_j = j·H/32`, calculés au constructeur ; `Vector2 Sample(float x, float y)` bilinéaire, bornée aux bords. Air local à la hauteur des gouttes : `a_t = t(air)`, `U = BoundaryLayerFactor·(a_t.X + m_x·a_t.Y, m_y·a_t.Y)`.

## Vibrations (par sous-pas, avant les gouttes)

- Premier sous-pas après `Reset` : `f_lp = f`, `a_vib = 0`.
- `f_lp += (f − f_lp)·(1 − e^(−h/0,05))` ; `e = |(f − f_lp)·n|`, `n = (sinθ, 0, cosθ)` (seules les vibrations normales à la vitre dépiègent la ligne de contact ; les tangentielles sont déjà dans `g_t`).
- `a_vib = max(e, a_vib·e^(−h/0,2))` ; lecture `internal float VibrationMps2`.

## Intégration d'une goutte (sous-pas h)

```
m = ρ_eau·V ; a = ContactRadius ; wet = WetFactor(film de la cellule de la goutte)
Fs = AdhesionForceN(a, AdvancingAngleRad, RecedingAngleRad, wet) ; Fs_eff = max(0, Fs − m·a_vib)
Fd = DynamicAdhesionRatio·Fs ; U = air local (x, y)
si Pinned : si |m·g_t + Drag(a, U)| ≤ Fs_eff → rien ; sinon Pinned = false
v = (VelocityX, VelocityY) ; Fdr = m·g_t + Drag(a, U − v)
dir = |v| > 1e-6 ? v/|v| : Fdr/|Fdr| ;  F = Fdr − Fd·dir
c = ViscousCoefficient·μ_eau·a ;  v = (v + h·F/m) / (1 + h·c/m)      // semi-implicite, stable pour les petites gouttes
x += h·v.X ; y += h·v.Y ; sillage (contrat film, prompt 10)
si |v| < 1e-3 et |m·g_t + Drag(a, U)| ≤ Fs_eff → Pinned = true, v = 0
```

Prompt 04 : `Drag` et `a_vib` valent 0 (U = 0) ; prompt 06 branche `Drag` ; prompt 07 branche `a_vib` et la charge plafonnée (`g_t` de la force spécifique ; avant 07, `g_t = (0, −g sinθ)`).

## Cas de référence

Toutes les dynamiques : vitre par défaut, `TrailThicknessMeters = 0`, une goutte posée par `Add`, appels `Step(1/240, 0, air, f, [], 0)` (un sous-pas par appel), f = (0, 0, g) sauf mention.

`pare-brise simulé : adhérence et gravité`
- `AdhesionForceN(1,6e-3, 70°, 40°, 1)` = 9,769520e-5 ; facteur 0,5 → 4,884760e-5. `WetFactor` : 0 → 1 ; 5e-6 → 0,75 ; 2e-5 → 0,5.
- a = 3,0 mm (V = 2,720699e-8) en (0,7 ; 0,5) : 480 appels → X, Y inchangés au bit près, `Pinned`.
- a = 4,0 mm (V = 6,449064e-8) en (0,7 ; 0,7) : 120 appels → `VelocityY` = −0,549762 ± 1 %, `VelocityX` = 0 (vitesse terminale −0,652766, τ = 0,268711 s).
- Vitre mouillée (`Film.Fill(2e-5)`), a = 3,0 mm : Y baisse de plus de 1 mm en 120 appels.

`pare-brise simulé : traînée et écoulement`
- `FrontalAreaFactor(π/3)` = 0,818913 ; `DragForceN(1,6e-3, (0 ; 9,648609), 1, 0,818913)` = (0 ; 1,171004e-4).
- `AirflowFactors(…, 1,4, 0,8, 0,08)` : (0,7 ; 0,4) → (0 ; 1,150351) ; (1,4 ; 0,8) → (0,4 ; 1,293724) ; (0,7 ; 0,0125) → (0 ; 0,0892899) ; m_y(0,7 ; 0,08) = 0,238391. `WindscreenAirflow.Sample` aux nœuds = formule à 1e-5 près.
- a = 1,6 mm (V = 4,127401e-9) en (0,7 ; 0,4) : air (−17, 0, 0), 240 appels → immobile, `Pinned` ; air (−21, 0, 0), 24 appels → `VelocityY` > 0 (seuil calculé : 19,115 m/s).
- Même goutte, air (−30, 0, 0), 24 appels : en (1,2 ; 0,6) `VelocityX` > 0 ; en (0,2 ; 0,6) `VelocityX` < 0 ; en (0,7 ; 0,0125) immobile (stagnation).

`pare-brise simulé : inertie et vibrations` (a = 3,0 mm en (0,7 ; 0,4))
- Freinage 1 g, f = (−9,80665 ; 0 ; 9,80665) : g_t = (0 ; −13,30770), 12 appels → `VelocityY` < 0.
- Accélération 1,5 g, f = (14,709975 ; 0 ; 9,80665) : g_t = (0 ; 8,207659) → `VelocityY` > 0.
- Virage à gauche 1,5 g, f = (0 ; 14,709975 ; 9,80665) : g_t = (14,709975 ; −4,701558) → `VelocityX` > 0 (extérieur).
- Charge plafonnée, f = (−200 ; 0 ; 9,81) : sorties finies, `VelocityY` < 0.
- Vibrations, f = (0 ; 0 ; g + 2,5·sin(2π·20·k·h)) au sous-pas k : après 240 appels `VibrationMps2` ∈ [1,5 ; 2,3] ; après 480 appels |ΔY| > 5 mm. f constant : ΔY = 0 et `VibrationMps2` = 0.
