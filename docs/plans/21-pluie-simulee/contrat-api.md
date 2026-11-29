# Contrat — repère, types et ordre du pas

Lu par tous les prompts de code (02 à 11). Un prompt peut ajouter un membre, jamais en renommer un. Namespace `RacingGame.Physics.Presentation`, projet `RacingGame.Physics`, sans Godot, 500 lignes au plus par fichier (classes partielles si besoin).

## Repère vitre

- Vitre plane, rectangle `[0 ; W] × [0 ; H]` (m). x vers la droite du conducteur (= −Y caisse), y vers le haut de la pente, origine en bas à gauche. θ = inclinaison au-dessus de l'horizontale, bornée comme `WindscreenWaterSpecs.InclinationRad` ([0,05 ; π/2 − 0,05], non fini → 0,5).
- Vecteur caisse v (ISO, X avant, Y gauche, Z haut) → vitre : `t(v) = (-v.Y, -v.X cosθ + v.Z sinθ)` ; composante normale extérieure `v_n = v.X sinθ + v.Z cosθ`.
- Air relatif caisse `air` (`airVelocityBodyMps`) ; force spécifique `f` ((0, 0, g) au repos, g = 9,80665). Charge `L = −f`, plafonnée à 60 m/s² en norme (comme `WindscreenWater`). Pesanteur apparente vitre `g_t = t(L)`.
- Valeurs θ = 0,5 : sinθ = 0,4794255, cosθ = 0,8775826. Repos : `g_t = (0 ; −4,70155)`.

## Types

```csharp
public readonly record struct WindscreenBladeGeometry(Vector2 PivotGlassMeters, Vector2 ZeroDirectionGlass, float Sense,
    float InnerRadiusMeters, float OuterRadiusMeters);
// direction du balai à l'angle φ (rad, angle affiché de VehicleWiper) : d(φ) = Rot(Sense·φ)·ZeroDirectionGlass,
// Rot(α)(x, y) = (x cosα − y sinα, x sinα + y cosα). Point p : r = |p − P|, φ = Sense·atan2(cross(d0, p − P), dot(d0, p − P)),
// cross(a, b) = a.X b.Y − a.Y b.X.

public sealed record WindscreenGlass {
    float WidthMeters = 1.4f; float HeightMeters = 0.8f; float InclinationRad = .5f;
    float ParkLineMeters = .08f;                 // hauteur du sillage des balais parqués
    WindscreenBladeGeometry[] Blades = [];       // init ; au plus 4
}

public sealed record WindscreenDropSpecs {        // défauts ; le prompt 01 peut abaisser Capacity
    int Capacity = 4096; float SubstepSeconds = 1f / 240f; uint Seed = 0x9E3779B9;
    float ContactAngleRad = 60°; float AdvancingAngleRad = 70°; float RecedingAngleRad = 40°;
    float DynamicAdhesionRatio = .6f; float ViscousCoefficient = 60f; float DragCoefficient = 1f;
    float BoundaryLayerFactor = .5f; float SplashDryA = 5264f; float SplashWetA = 1320f; float SplashDepositFraction = .5f;
    float MaxContactRadiusMeters = .008f; float TrailThicknessMeters = 5e-6f;
    int FilmCellsX = 256; int FilmCellsY = 128; float BeadUpThicknessMeters = 40e-6f; float DryingSeconds = 90f;
    float WiperResidualMeters = 2e-6f; float BeadMobilitySeconds = .01f;
}
```

Constantes physiques (`WindscreenDropPhysics`, `const`) : ρ_eau 1 000 kg/m³, σ 0,072 N/m, μ_eau 1,0e-3 Pa·s, ρ_air 1,2 kg/m³, C_f 0,005, g 9,80665.

## `WindscreenDrops` (sealed class, nouveau fichier `WindscreenDrops*.cs`)

```csharp
public WindscreenDrops(WindscreenGlass glass, WindscreenDropSpecs specs);   // tout est alloué ici
public void Reset();                                                       // état vide, RNG = Seed, compteurs à 0
public void Step(float dt, float rainRateMmPerH, in Vector3 airVelocityBodyMps, in Vector3 specificForceBodyMps2,
    ReadOnlySpan<float> bladeAnglesRad, float sprayKgPerM2PerS);
public int Count { get; }
public ReadOnlySpan<float> X, Y, VelocityX, VelocityY, Volume, ContactRadius { get; }   // [0 ; Count), m, m/s, m³
public ReadOnlySpan<bool> Pinned { get; }
public WindscreenFilm Film { get; }
public float BladeBeadVolume(int blade);            // m³, 0 hors bornes
public long ImpactCount { get; }                    // impacts depuis Reset
public double ImpactVolume, SplashLostVolume, EdgeLostVolume { get; }   // m³ cumulés
public double VolumeOnGlass();                      // gouttes + film + bourrelets (double)
internal int Add(Vector2 positionGlass, float volume);   // crochet de test : −1 si plein ; Pinned = true, vitesse nulle
```

`WindscreenFilm` (sealed class) : `CellsX`, `CellsY`, `CellArea` (= W/CellsX · H/CellsY), `ReadOnlySpan<float> Thickness` (m, ligne j = y croissant, index `j·CellsX + i`), `double Volume()`, `internal void Fill(float h)`, `internal void Set(int i, int j, float h)`, `internal float ThicknessAt(float x, float y)`, `internal void AddVolume(float x, float y, float volume)` (`h += V / CellArea` à la cellule `i = clamp((int)(x/W·CellsX), 0, CellsX − 1)`, idem j).

`WindscreenWater` : nouveau constructeur `(WindscreenWaterSpecs specs, int bladeCount, WindscreenGlass glass, WindscreenDropSpecs dropSpecs)` ; propriété `public WindscreenDrops? Drops` (null avec l'ancien constructeur) ; la surcharge de `Step` à force spécifique appelle `Drops?.Step(...)` en dernier avec ses arguments ; `Reset` appelle `Drops?.Reset()`. Ancien constructeur : comportement identique au bit près.

## Ordre de `Step`

1. `dt` non fini ou ≤ 0 → retour ; `dt = min(dt, 0,1)`. Entrées non finies → 0 (force spécifique non finie → (0, 0, g)).
2. Sous-pas h = `SubstepSeconds` : `acc += dt ; n = (int)floor(acc/h + 1e-3) ; acc = max(0, acc − n·h)`. Angles de balai du sous-pas k (0..n−1) : `φ_prev + (φ_now − φ_prev)·(k+1)/n` (premier appel : `φ_prev = φ_now`).
3. Par sous-pas, dans l'ordre : entrées vitre (`g_t`, vibrations) → impacts → forces et intégration (sillages compris) → balai → coalescence → retrait des gouttes sorties (x ∉ [0 ; W] ou y ∉ [0 ; H] : volume vers `EdgeLostVolume`) et compactage (échange avec la dernière).
4. Après les sous-pas, une fois par appel : pas du film avec `dt` (contrat film).

Tableaux en structure de tableaux, taille `Capacity` ; RNG xorshift32 (`x ^= x << 13; x ^= x >> 17; x ^= x << 5`), `Next01 = (x >> 8) · 2^−24`. Aucune allocation, LINQ, fermeture ni interface dans `Step` et les lectures.

## Scénarios

Fichier `src/RacingGame.Physics.Headless/WindscreenDropScenarios.cs`, enregistrés dans `Program.cs` après la ligne 489, un `Run` par libellé exact : `pare-brise simulé : impacts`, `pare-brise simulé : adhérence et gravité`, `pare-brise simulé : traînée et écoulement`, `pare-brise simulé : inertie et vibrations`, `pare-brise simulé : coalescence`, `pare-brise simulé : budget`, `pare-brise simulé : film et sillages`, `pare-brise simulé : balai`. Tolérances : relatives 1e-4 sur les fonctions pures sauf mention contraire.

`pare-brise simulé : budget` (écrit au prompt 02, vert dès lors et à chaque prompt) : vitre par défaut avec le balai du contrat balai (pivot (0,4 ; 0,05), direction (1 ; 0), sens +1, r 0,15-0,6) ; 4 096 gouttes a = 1 mm posées par `Add` sur une grille 64 × 64 (`x = (i + 0,5)·W/64`, `y = (j + 0,5)·H/64`) ; pluie 50 mm/h, air (−30, 0, 0), f = (0 ; 0 ; g + 2,5·sin(2π·20·t)), angle triangulaire 0 ↔ 1,5 rad à 3 rad/s ; 60 appels `Step(1/60)` de chauffe, puis 600 appels avec lectures (`X`, `Film.Thickness`, `VolumeOnGlass()`) : 0 octet alloué (`GC.GetAllocatedBytesForCurrentThread`), temps moyen par appel ≤ 1,5 ms (`Stopwatch`, Release), ligne `INFO` avec `Count` et le temps. Vitre d'essai : défauts de `WindscreenGlass` (1,4 × 0,8 m, θ = 0,5).
