# Prompt 03 — Reflets dynamiques et post-traitement

Modèle : Sonnet, thinking low

- Objectif : la carrosserie du joueur reflète la piste et son environnement, et non plus seulement le ciel. L'image gagne un tonemap AgX, un anticrénelage temporel et des ombres douces.
- **Calques** :
  - voiture du joueur : tous ses `VisualInstance3D` sur le seul calque 11 (`1u << 10`) ;
  - adversaires : calque 12 (`1u << 11`) ;
  - conserver les usages existants (`VehicleMirrors.cs` lignes 21-157, `MirrorLayer`) ;
  - vérifier par grep `Layers`/`CullMask` dans `src/RacingGame.Client` que les caméras (principale, rétroviseurs, cockpit) voient toujours ces calques, et corriger les masques sinon.
- **Sonde** : une `ReflectionProbe` enfant du modèle du joueur (`VehicleView`).
  - `UpdateMode = Always`, `BoxProjection = false`, `Interior = false`, `AmbientMode = Disabled` ;
  - `Size` = AABB du modèle + (4 ; 3 ; 4) m, `OriginOffset` au centre de l'AABB ;
  - `MaxDistance = 300`, `CullMask = 0xFFFFF & ~(1u << 10)`.
  Les adversaires gardent ciel + SSR.
- **Post** (`src/RacingGame.Client/Assembly/WorldEnvironmentBuilder.cs`, `project.godot` lignes 25-33) :
  - `TonemapMode = Agx` ; ajuster `TonemapExposure` pour que la luminosité de la vue `poursuite` reste celle de `00-reference`, par comparaison visuelle ;
  - FSR2 natif : `rendering/scaling_3d/mode` FSR2, échelle 1,0, `msaa_3d = 0`. Si la planche montre des fantômes (roues, rétroviseurs) ou un flou net, repli sur `use_taa = true` avec `msaa_3d = 2` ;
  - `screen_space_roughness_limiter` activé (`amount 0.25`, `limit 0.18`) ;
  - `anisotropic_filtering_level = 16x` ;
  - réflexions du ciel : `ggx_samples = 128` ;
  - soleil : `LightAngularDistance = 0.5` (taille réelle, pénombre douce), dans `WorldEnvironmentBuilder` (lumière ligne ~64).
- Fin : `./tools/capture-car-render.ps1 -Tag 03-reflets -Compare 02-peinture`. Lire la planche (Read, une fois) ; vérifier que la piste se reflète sur les flancs (`profil`) et que la voiture ne se reflète pas elle-même.
- Validation : exception du plan (index).
- Critère de sortie : capture sans erreur ; la piste se reflète sur la carrosserie.
- Acquis à proposer :
  - les calques retenus ;
  - l'anticrénelage retenu (FSR2 ou TAA) ;
  - l'exposition AgX ;
  - le surcoût GPU de la sonde.
