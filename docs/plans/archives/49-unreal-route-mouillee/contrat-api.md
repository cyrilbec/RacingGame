# Contrat — API C version 3 : état de la route

## En-tête `src/RacingGame.Host.Native/include/rg_host.h`

`RG_API_VERSION` passe à **3**. `rg_frame_view` ne change pas (`RG_FRAME_VIEW_VERSION` reste 7). Ajouts, après `rg_session_info` et ses `static_assert` :

```c
#define RG_ROAD_TEXTURE_RUBBER 0   /* RGB8 : gomme R, billes G, debris B ; stations repliees par blocs de 16 384 au plus */
#define RG_ROAD_TEXTURE_WATER  1   /* R8 : octet v, profondeur h = 0,005 * (v / 255)^2 m */

#define RG_TEXTURE_R8   0          /* = HostTextureFormat.R8 */
#define RG_TEXTURE_RGB8 1          /* = HostTextureFormat.Rgb8 */

typedef struct rg_road_overlay_info {
    uint32_t struct_size;            /* sizeof(rg_road_overlay_info) = 104, a remplir par l'appelant ; autre valeur -> RG_E_ARGUMENT */
    int32_t ready;                   /* 1 = maillage construit ; 0 = construction en cours, rappeler a une image suivante */
    int32_t vertex_count;            /* 0 si ready = 0 */
    int32_t index_count;             /* multiple de 3 ; 0 si ready = 0 */
    const rg_vec3* positions;        /* repere du moteur (Unreal : cm) ; NULL si ready = 0 ; valable jusqu'a rg_host_destroy */
    const rg_vec3* normals;          /* unitaires, repere du moteur */
    const rg_vec2* uvs;              /* (station m, decalage lateral m) */
    const int32_t* indices;          /* triangles, ordre de l'hote */
    float road_length_m;
    int32_t rubber_station_cells;    /* 0 = pas d'etat de gomme (les 6 champs rubber_* valent alors 0) */
    int32_t rubber_lateral_cells;
    float rubber_half_width_m;
    int32_t rubber_width, rubber_height, rubber_format;    /* texture repliee, RG_TEXTURE_* */
    int32_t water_station_cells;     /* 0 = pas d'eau (les 7 champs water_* valent alors 0) */
    int32_t water_lateral_cells;
    float water_half_width_m;
    float water_wetness_reference_m; /* H0 de w = 1 - exp(-h / H0) */
    int32_t water_width, water_height, water_format;
} rg_road_overlay_info;

typedef struct rg_skid_point {       /* miroir de SkidPointView (Pack 4) */
    rg_vec3 position;                /* repere du moteur (Unreal : cm) */
    rg_vec3 normal;                  /* unitaire */
    float width;                     /* unites du moteur (Unreal : cm) */
    float intensity01;
    uint32_t ribbon_id;              /* compteur * 4 + roue ; un nouveau ruban commence quand il change */
} rg_skid_point;
```

`static_assert` (même forme que ceux de `rg_session_info`, plateforme 64 bits) : `sizeof(rg_road_overlay_info) == 104`, `sizeof(rg_skid_point) == 36`. Décalages : `positions` 16, `road_length_m` 48, `water_station_cells` 76, `water_format` 100.

Exports ajoutés, après `rg_host_road_frame` (21 déclarations `RG_API` au total) :

```c
/* Superposition de la route : maillage, grilles et textures. Meme pointeurs a chaque appel une fois ready = 1. */
RG_API int32_t rg_host_road_overlay(rg_host* h, rg_road_overlay_info* out);
/* Copie la texture kind (RG_ROAD_TEXTURE_*) de la derniere image (apres rg_host_tick).
   dst NULL et capacity 0 : renvoie la taille requise. Renvoie les octets ecrits ; 0 = texture absente. */
RG_API int32_t rg_host_copy_road_texture(rg_host* h, int32_t kind, uint8_t* dst, int32_t capacity);
/* Copie les points de traces du dernier rg_host_tick (vides a chaque tick : appeler apres chaque tick).
   dst NULL et capacity 0 : renvoie le nombre disponible. Renvoie le nombre copie = min(capacity, disponible). */
RG_API int32_t rg_host_skid_points(rg_host* h, rg_skid_point* dst, int32_t capacity);
```

## Règles des exports (`src/RacingGame.Host.Native/Exports.cs`)

- `ApiVersionValue` = 3. Même forme que `RoadFrame` (l.244-261) : `try`, `Resolve(handle)`, `ExportErrors.Fail`.
- `rg_host_road_overlay` : `out` NULL ou `struct_size` ≠ 104 → `-1`. Grilles et textures remplies depuis `Host.Info.Stage` (`Rubber`, `Water`, `RubberTexture`, `WaterTexture`, `RoadLengthMeters`), absent → zéros. `OverlayMesh` : `IsFaulted` ou `IsCanceled` → `-3` (« maillage de la superposition en échec ») ; pas terminé → `ready = 0`, pointeurs NULL, retour 0. Terminé : à la première demande, copie des quatre tableaux dans une mémoire native (`NativeMemory.Alloc`) tenue par `NativeHost`, libérée dans `NativeHost.Dispose`. Les appels suivants rendent les mêmes pointeurs.
- `rg_host_copy_road_texture` : `kind` ∉ {0, 1} → `-1`. Taille = `width·height·3` (gomme) ou `width·height` (eau), à partir de `Stage.RubberTexture` / `Stage.WaterTexture` ; info absente → retour 0. `dst` NULL et `capacity` 0 → taille. `dst` NULL avec `capacity` > 0, ou `capacity` < taille → `-1`. Sinon copie de `Host.Buffers.RubberTexture` / `WaterTexture` (les `taille` premiers octets), retour taille.
- `rg_host_skid_points` : `capacity` < 0, ou `dst` NULL avec `capacity` > 0 → `-1`. Disponible = `Host.Buffers.SkidPoints.Length`. Copie octet à octet de `SkidPointView` vers `rg_skid_point` (même disposition, 36 octets).
- Appels depuis le thread du moteur, après `rg_host_tick` (règle de l'en-tête, l.3).

## Scénario « natif : état de route » (`src/RacingGame.Physics.Headless/NativeHostScenarios.Api2.cs`)

Nom dans `Program.cs`, après la ligne de « natif : repère de route » (l.381) :
`Run("natif : état de route (rg_host_road_overlay, textures, traces ; égalités au bit près)", NativeHostScenarios.VerifyRoadState);`

Hôte créé par une requête de session (même méthode que `VerifySessionRequest`) : Porsche 992 Cup, `imola_2024`, `rubberLevel` 1, conditions `preset` 1 (Constant), `intensity` 30, `initialWater` 3 (Soaked), `timeScale` 1. Vérifications :

1. `rg_host_road_overlay` appelé avant le premier tick : retour 0 et `ready` ∈ {0, 1}. Après `Host.Info.Stage.OverlayMesh.Wait()` (hôte résolu comme dans `Exports.Resolve`, rendu `internal` si besoin) : `ready` = 1, `vertex_count` = `Positions.Length`, `index_count` = `Indices.Length`, les quatre tableaux égaux au bit près (`MemoryMarshal.AsBytes` comparé). Deuxième appel : mêmes pointeurs.
2. Champs de grille égaux à `Stage.Rubber`, `Stage.Water`, `Stage.RubberTexture`, `Stage.WaterTexture`, et `road_length_m` égal à `RoadLengthMeters`. `rubber_format` = 1, `water_format` = 0.
3. 120 appels de `rg_host_tick` (dt 1/60) : taille demandée (`dst` NULL, 0) = `W·H·3` et `W·H` ; octets copiés égaux à `Host.Buffers.RubberTexture` et `WaterTexture`. Au moins un octet de gomme > 0, au moins un octet d'eau > 0.
4. Après chaque tick : disponible = `view.ground.skid_point_count` ; points copiés égaux au bit près à `Host.Buffers.SkidPoints`.
5. Refus (`-1`) : `struct_size` 100, `out` NULL, `kind` 2, `capacity` trop petite, poignée nulle (trois exports).

Contrôle des exports : `RequireEighteenExports` devient `RequireTwentyOneExports` (21 exports, 21 déclarations `RG_API`, les trois nouveaux présents). Table des constantes (l.~427) : `("RG_API_VERSION", 3)`, plus `RG_ROAD_TEXTURE_RUBBER` 0, `RG_ROAD_TEXTURE_WATER` 1, `RG_TEXTURE_R8` 0, `RG_TEXTURE_RGB8` 1.

## Liaison Unreal (`src/clients/RacingGame.Client.Unreal/Source/RacingGame/`)

- `RacingHostApi.h/.cpp` : trois pointeurs `RoadOverlay`, `CopyRoadTexture`, `SkidPoints`, résolus par `GetDllExport` comme `RoadFrame`, tous requis. Contrôle de version (l.66) inchangé : il compare à `RG_API_VERSION`, qui vaut maintenant 3.
- `URacingHostSubsystem` :
  - `bool GetRoadOverlay(rg_road_overlay_info& Out) const;` : faux sans hôte ou si le retour est < 0 (journal `LogRacingHost` Error, une fois).
  - `int32 CopyRoadTexture(int32 Kind, TArray<uint8>& Out) const;` : demande la taille, `SetNumUninitialized`, copie ; renvoie les octets (0 = absente, < 0 = erreur).
  - Traces : dans `TickHost` (`RacingHostSubsystem.cpp` l.173-182), après un tick réussi, si `View->ground.skid_point_count` > 0, ajout des points à `PendingSkidPoints` (`TArray<rg_skid_point>`, plafond 65 536 : au-delà, les plus anciens sont retirés). `void TakeSkidPoints(TArray<rg_skid_point>& Out);` déplace le tableau et le vide.
- `tools/native/publish-host.ps1` : liste des exports (l.7-12) complétée par les trois noms.
