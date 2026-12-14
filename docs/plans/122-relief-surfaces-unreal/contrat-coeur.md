# Contrat — cœur : amplitudes et hauteur brute des dents

Lu par les prompts 03, 05, 06, 07, 09. Un prompt peut ajouter, pas renommer.

## Constantes (`PresentationConstants`, `src/RacingGame.Host.Contract/SceneConstants.cs`)

| Nom | Valeur | Usage |
|---|---|---|
| `SurfaceReliefGravelMeters` | 0.015f | gravier (Unreal, Godot gravier) |
| `SurfaceReliefDirtMeters` | 0.020f | terre (Unreal), sable (Godot) |
| `SurfaceReliefGrassMeters` | 0.030f | herbe rase du sol (Unreal) |
| `SurfaceReliefWallMeters` | 0.010f | joints des murs `MF_RgWallBlocks` (Unreal) |
| `KerbMeshEdgeMeters` | 0.0375f | arête maximale des triangles de vibreur subdivisés (λ/8 pour λ = 0,3 m) |

Publiées dans `rg_host.h` comme les autres constantes (lu par `tools/unreal/rg_constants.py`). Aucun client ne recopie ces littéraux.

## `KerbTeethField.SurfaceHeight(Vector2 positionXY) : float`

Hauteur brute (m) de la surface des dents au point, repère ISO 8855, sans empreinte : `TrySample(positionXY, (1, 0), 0, 0, out s) ? s.HeightMeters : 0f`. Avec une empreinte nulle, `TrySample` prend déjà la couverture ponctuelle (|d| ≤ W) et k = sinc(0)² = 1, soit :

h = e · H / 2 · (1 − cos(2π (s + φ) / λ)), e = Smooth(s / λ) · Smooth((L − s) / λ) (`KerbTeethField.Smooth`).

`TrySample` n'est pas modifié : la méthode ajoutée est une enveloppe d'une ligne, et tout chemin physique reste identique au bit.

Cas de référence (bande droite (0,0) → (10,0), W = 0,3, λ = 0,3, H = 0,008, φ = 0) :

| Point | h attendu (± 1e-6 m) |
|---|---|
| (5.1, 0) | 0 |
| (5.15, 0) | 0.002 |
| (5.25, 0.29) | 0.008 |
| (5.25, 0.31) | 0 |
| (0.15, 0) | e · 0.004 · (1 − cos π) avec e = smoothstep(0.5) = 0.5 → 0.004 |

## Export `rg_content_kerb_heights`

`int32_t rg_content_kerb_heights(const char* content_dir, const char* stage_id, const float* xy, int32_t count, float* heights)` : `xy` = `count` couples ISO (m), `heights` = `count` valeurs de `SurfaceHeight`. Spéciale sans `kerbs.json` : zéros et succès. Erreurs : codes existants de `rg_host.h`, message par `rg_last_error`. Sans hôte, comme `rg_content_describe_stage` (`Exports.Content.cs`). `RG_API_VERSION` 27 → 28.

## Repère

ISO (x, y, z) m ↔ Unreal (100x, −100y, 100z) cm ; inverse : (U.x / 100, −U.y / 100, U.z / 100).
