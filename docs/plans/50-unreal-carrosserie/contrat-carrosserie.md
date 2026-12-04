# Contrat — matériaux de la voiture

## Vues de capture de la voiture

- Fichier `tools/unreal/capture_car_views.json` : `{ "<stage>": [ { "name": "...", "car": { "yawDeg": a, "distanceM": d, "heightM": h, "pitchDeg": p } } ] }`. Vues : `avant34` (a 35, d 5,5, h 1,2, p −8), `profil` (90 ; 5 ; 0,9 ; −4), `arriere34` (215 ; 5,5 ; 1,3 ; −10), `roue` (70 ; 1,8 ; 0,45 ; −5), `toit` (20 ; 3 ; 3,2 ; −45).
- `ARacingCaptureDirector` : une vue qui porte `car` se pose relativement à la voiture. Lacet `a` mesuré depuis l'avant de la voiture, sens trigonométrique vu de dessus. Caméra à `centre + R(a)·(d·100, 0, 0) + (0, 0, h·100)` en cm, tournée vers `centre + (0, 0, 40)`, puis tangage `p`.
- Script : paramètre `-Views track|car` (défaut `track` : `tools/godot/capture_track_views.json`, inchangé).
- Forçages ajoutés au JSON de tâche : `discC` (température de disque imposée, °C, les quatre roues) et `dirt` (0-1, saleté imposée) ; NaN ou absent = pas de forçage.

## Maîtres générés (`build_materials.py`), dossier `/Game/Generated/Materials/Car/`

| Rôle | Maître | Contenu (Substrate) |
|---|---|---|
| `paint` | `M_RgCarPaint` | Couche de base métallique (couleur = texture ou paramètre `BaseColor`, rugosité 0,35) ; paillettes par la brillance de Substrate (densité `FlakeDensity` 0,6, taille `FlakeSize`) ; vernis = couche verticale fine (rugosité 0,03, IOR 1,5, épaisseur 0,05 mm) |
| `carbon` | `M_RgCarCarbon` | Base texture importée, anisotropie 0,6, même vernis |
| `metal` | `M_RgCarMetal` | Métallique 1, rugosité 0,25 |
| `rim` | `M_RgCarRim` | Métallique 1, rugosité 0,2, assombri par `BrakeDust` |
| `brakeDisc` | `M_RgCarDisc` | Métallique 1, rugosité 0,35, émission `GlowColor · GlowEnergy` |
| `glass` | `M_RgCarGlass` | Surface fine translucide, rugosité 0,02, IOR 1,52, teinte (0,92 ; 0,95 ; 0,95), opacité 0,15 |
| `lampLens` | `M_RgCarLens` | Comme le verre, émission conservée depuis l'instance importée |
| `trim` | `M_RgCarTrim` | Base importée, rugosité importée |

Communs à tous les maîtres : paramètres `Dirt` (0-1), `Wet` (0-1), `FilmTex` (texture du film d'eau) : saleté = `lerp(couleur, (0,23 ; 0,2 ; 0,16), Dirt · 0,6)`, rugosité `lerp(r, 0,8, Dirt)` ; eau = rugosité `lerp(r, 0,05, max(Wet, film))`, couleur `·(1 − 0,25·film)` (sauf verre).

## Re-parentage à l'import (`tools/unreal/import_content.py`)

Pour chaque instance importée d'un matériau listé dans `visual.materials.<rôle>` du `vehicle.json` : nouveau parent = maître du rôle ; copie des paramètres de texture (`BaseColorTexture`, `NormalTexture`, `MetallicRoughnessTexture`, `EmissiveTexture`, `OcclusionTexture` ; noms Interchange relevés sur une instance au prompt 05) et des facteurs de couleur. Journal : `RG_IMPORT voiture role=<r> materiaux=<n> textures=<n> manquants=<liste>`. Un matériau sans rôle garde son parent.

## État de surface (`Source/RacingGame/RacingCarSurface.h/.cpp`)

Portage de `VehicleSurfaceState.cs` (l.65-113, saleté, mouillé, poussière de frein, rayures ; l.152-164, incandescence) en structure pure `FRacingCarSurfaceState` avec `Step(const rg_frame_view&, float Dt)`. Mêmes constantes, mêmes entrées. Incandescence par roue : `g = smoothstep(450, 900, T)`, énergie `6·g²`, couleur selon la rampe de Godot. Test `RacingGame.Car.Surface` : valeurs attendues calculées par le prompt à partir des formules de Godot (T = 400, 675, 900, 1000 °C ; saleté après 60 s à 30 m/s sous pluie 0,5 ; etc.), à 1e-5 près, écrites avant le code.

## Film d'eau (`Source/RacingGame/RacingCarWaterFilm.h/.cpp`)

Portage de `WaterFilm.cs` et `WaterFilmStep.gdshader` : deux cibles de rendu 256² (R16F) en alternance, matériau `M_RgCarWaterFilmStep` (domaine interface utilisateur ou cible de rendu) appliqué par `UKismetRenderingLibrary::DrawMaterialToRenderTarget`. Paramètres : pluie, accélération (m/s², repère de la voiture), pas `min(Dt, 1/30)`. Gains 0,25, 0,6, 0,15, décroissance 0,97^dt sous 0,8 mm. Même canal UV que Godot (lu dans `WaterFilm.cs`). `FilmTex` = cible courante.
