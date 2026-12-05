# Contrat — interrupteurs d'effets graphiques

`enum HostRenderEffect` (`RacingGame.Host`), valeur = rang du bit, jamais réordonnée :

| Bit | Nom | Libellé | Bit | Nom | Libellé |
|---|---|---|---|---|---|
| 0 | AlphaHash | Alpha haché | 11 | FarShadows | Ombres lointaines |
| 1 | AutoExposure | Exposition automatique | 12 | ColorGrade | Étalonnage |
| 2 | VolumetricClouds | Nuages volumétriques | 13 | FilmFinish | Finition pellicule |
| 3 | CloudShadows | Ombres de nuages | 14 | Ssao | Occlusion ambiante |
| 4 | Sdfgi | Éclairage global | 15 | Ssil | Lumière indirecte écran |
| 5 | VolumetricFog | Brouillard volumétrique | 16 | Ssr | Reflets écran |
| 6 | MotionBlur | Flou de mouvement | 17 | WindTrees | Vent : arbres |
| 7 | HeatHaze | Mirage de chaleur | 18 | WindBranches | Vent : branches et feuilles |
| 8 | Scatter | Billes et débris | 19 | WindGrass | Vent : herbe |
| 9 | RoadProbes | Sondes de reflet | 20 | WindImpostors | Vent : arbres lointains |
| 10 | SurfaceFamilies | Familles de surfaces | 21 | WindWake | Souffle des voitures |

- Options : `render.fx.<nom en minuscules>`, Toggle, groupe `render`, activé par défaut, `OptionApply.NextStart`.
- Stockage : `render-settings.json`, entier `DisabledEffects` (0 par défaut) ; bits inconnus conservés.
- `HostSettings.RenderEffects` : masque des effets **actifs**. Natif : `int32_t rg_host_render_effects(rg_host*)`, même masque, négatif = erreur ; `RG_API_VERSION` 12 → 13.
- Un effet est actif si son bit l'est, **quel que soit le préréglage**. Le préréglage ne règle plus que l'intensité.
- Godot : `--fx-off nom1,nom2` (après `--`) coupe des effets pour un lancement.

Planchers Godot quand un effet actif avait une valeur nulle dans le préréglage :

| Réglage | Bas | Moyen |
|---|---|---|
| `CloudSteps` / `CloudLightSteps` | 16 / 3 | 20 / 4 |
| `MotionBlurSamples` | 8 | 10 |
| `ScatterRadius` (m) | 10 | 15 |
| `ReflectionProbeSpacing` (m) | 150 | 120 |
| `FarShadowSteps` | 16 | 20 |

Unreal : appliquer les bits qui ont un équivalent (nuages, ombres de nuages, brouillard, exposition, flou, mirage, finition = grain et vignette, étalonnage, densité d'herbe pour Scatter, occlusion, reflets, vent) ; les autres sont sans effet et listés dans le README du client.
