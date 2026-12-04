# Contrat — planches de rendu Unreal

Lu par les prompts 05 et 06. `P` = `src/clients/RacingGame.Client.Unreal`.

## Tâche de capture (`-rgcapture=<chemin du JSON>`)

```json
{
  "outDir": "C:/…/captures/rendu-unreal/p06", "prefix": "imola_2024-sec", "quality": 2,
  "width": 1920, "height": 1080, "fovVerticalDeg": 72,
  "settleFrames": 120, "viewFrames": 90, "gpuFrames": 60,
  "cloudCover": null, "rain": null, "heat": 1.0,
  "exec": [], "listCVars": "",
  "views": [ { "name": "depart", "station": "StartStation", "offset": 0, "height": 1.1, "lookAhead": 40, "pitchDeg": 0 } ]
}
```

- `views` : entrées de `tools/godot/capture_track_views.json` pour le circuit, recopiées telles quelles.
- `station` : `"StartStation"` (= `rg_stage_info.start_station_m`), ou un nombre : fraction de `road_length_m` s'il est < 1, mètres sinon.
- `cloudCover`, `rain`, `heat` : `null` = pas de forçage (NaN pour `ARacingEnvironment::SetOverrides`).
- `exec` : commandes console lancées une fois avant la première vue. `listCVars` : préfixe non vide → une ligne `RG_CVAR <nom>=<valeur>` par variable console qui commence par lui (`IConsoleManager::ForEachConsoleObjectThatStartsWith`).

## `ARacingCaptureDirector` (`P/Source/RacingGame/RacingCapture.h` et `.cpp`)

Créé par `ARacingGameMode::StartPlay` si la ligne de commande porte `-rgcapture=`. En mode capture : hôte créé par `CreateHost(nullptr, false)` (ni périphérique exclusif ni audio), HUD masqué, `t.MaxFPS` = 0 et `r.VSync` = 0, qualité `quality` appliquée (prompt 07 ; avant lui, `SetOverallScalabilityLevel`).

Déroulé, une étape par image :

1. Attendre `settleFrames` images après le premier `TickHost` réussi. Lancer `exec`, traiter `listCVars`, appeler `SetOverrides`.
2. Par vue : poser la caméra, attendre `viewFrames` images, moyenner sur `gpuFrames` images le temps GPU (`FPlatformTime::ToMilliseconds(RHIGetGPUFrameCycles())`) et le temps d'image (`FApp::GetDeltaTime() · 1000`), demander `FScreenshotRequest::RequestScreenshot(<outDir>/<prefix>-<vue>.png, false, false)`, attendre le fichier (300 images au plus, sinon échec de la vue).
3. Journal par vue : `RG_CAPTURE <vue> ok gpu_ms=<x> image_ms=<y> taille=<l>x<h> <ARacingEnvironment::Describe()>`. Taille du viewport différente de `width` × `height` : `Error`.
4. Fin : ajouter à `<outDir>/gpu.txt` une ligne `<prefix>-<vue> gpu_ms=<x> image_ms=<y>` par vue, journaliser `RG_CAPTURE fin vues=<n> echecs=<n>`, puis `FPlatformMisc::RequestExitWithStatus(false, echecs > 0 ? 1 : 0)`.

## Pose d'une vue

`RoadFrame` = `URacingHostSubsystem::RoadFrame` (centre en cm, avant unitaire horizontal). Avec `s` la station en mètres :

- `ici = RoadFrame(s)`, `devant = RoadFrame(s + lookAhead)` ;
- `gauche = normaliser(ici.avant.Y, −ici.avant.X, 0)` ;
- `œil = ici.centre + gauche · offset · 100 + (0, 0, height · 100)` ;
- `cible = devant.centre + (0, 0, height · 100)` ;
- rotation = `FRotationMatrix::MakeFromX(cible − œil).Rotator()`, puis `Pitch += pitchDeg` (négatif = vers le bas).

Cas de référence : avant `(1, 0, 0)` → gauche `(0, −1, 0)` ; avant `(0, 1, 0)` → gauche `(1, 0, 0)`.

Caméra : `ARacingCarPawn::SetCameraOverride(const FVector& Location, const FRotator& Rotation, float VerticalFovDeg)` et `ClearCameraOverride()`. Tant que le forçage est actif, `Present` ne pose plus la caméra de l'hôte ; la conversion du champ vertical en champ horizontal reste celle de `Present`.

## Script `tools/unreal/capture-track-render.ps1` (prompt 06)

Paramètres : `-Tag` (requis), `-Stage imola_2024|sebring` (défaut `imola_2024`), `-State sec|couvert|pluie|tous` (défaut `sec`), `-Quality Bas|Moyen|Haut|Ultra` (défaut `Haut`), `-Resolution 1920x1080`, `-Vehicle porsche_992_gt3_cup`, `-Exec <commande console>`, `-ListCVars <préfixe>`, `-Compare <dossier de planches Godot>`.

| État | Requête de session (`conditions`) | Forçages |
|---|---|---|
| `sec` | `preset` 0, `intensity` 0 | `heat` 1,0 |
| `couvert` | `preset` 0, `intensity` 0 | `cloudCover` 0,9 |
| `pluie` | `preset` 1, `intensity` 30 | `rain` 0,6 |

Requête de session (fichier temporaire, passé par `-session=`) :

```json
{"version":1,"vehicleId":"<Vehicle>","stageId":"<Stage>","rubberLevel":0,"opponents":[],
 "conditions":{"preset":0,"intensity":0,"seed":0,"timeScale":1,"initialWater":4,"tireCompound":null}}
```

Lancement, une fois par état : `UnrealEditor.exe <uproject> -game -windowed -ResX=<l> -ResY=<h> -session=<requête> -rgcapture=<tâche> -unattended -nosplash -nosound -log -abslog=<outDir>/journal-<stage>-<etat>.log`. Attente de la fin, 30 min au plus (sinon le processus est tué, code 1).

Sorties dans `captures/rendu-unreal/<Tag>/` : `<stage>-<etat>-<vue>.png`, `gpu.txt`, `stats.txt`, `journal-<stage>-<etat>.log`, et `comparaison-<stage>-<etat>.png` avec `-Compare`.

- `stats.txt` : par image réduite à 192 × 108 (`System.Drawing`), `luma` = moyenne de `(0,2126 R + 0,7152 G + 0,0722 B) / 255`, `noir` = part des pixels de luma < 0,02, `brule` = part > 0,98. Format dans [contrat-outils.md](contrat-outils.md).
- `-Compare` : une ligne par vue, image Godot à gauche (`<dossier>/<stage>-<etat>-<vue>.png`, l'état `pluie` lit `mouille`), image Unreal à droite ; image Godot absente = case grise. Modèle d'assemblage : `tools/godot/capture-track-render.ps1` l.~56-94.
- Code 1 si : code de sortie non nul, PNG manquant, ligne `RG_CAPTURE fin` absente, ou ligne interdite du journal (liste dans contrat-outils.md).
