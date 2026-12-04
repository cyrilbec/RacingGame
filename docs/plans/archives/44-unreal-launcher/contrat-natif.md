# Contrat — API C version 2 et client Unreal lancé par le launcher

Lu par les prompts 01 à 08. Préalable : plans 25 et 43 fusionnés (`SessionRequest`, `HostPaths`, `UserDataLock`, `HostOptions.OwnsUserData` et `LinkName`, `GameHost.NotifyPointer`, `HostKeys`, `HostPauseState`, `HostSettings.RenderQuality` et `DisplayMode`, `EngineLaunch`). Fichiers : `src/RacingGame.Host.Native/`, `include/rg_host.h`, `include/rg_keys.h`, `tools/native/bench/rg_win_keys.h`, `src/RacingGame.Unreal/`.

## Principe

L'hôte natif ne décide de rien de plus que `GameHost` : `NativeHost.Create` traduit `rg_host_options` en `HostOptions` et s'arrête là (requête, verrou, lien, pause et réglages sont dans `Host`). Le client Unreal transmet touches, focus et souris et affiche ce que l'hôte publie, comme Godot.

## `rg_host.h` (version 2)

```c
#define RG_API_VERSION 2
typedef struct rg_host_options {
    uint32_t struct_size;            /* sizeof(rg_host_options) = 104 ; autre valeur -> RG_E_ARGUMENT */
    const char* content_root;        /* requis */
    const char* user_data_dir;       /* NULL -> dossier du moteur (HostPaths.UserDataDirectory(engine)) */
    const char* vehicle_id;          /* NULL avec stage_id NULL -> requete de session */
    const char* stage_id;
    const char* replay_path;         /* non NULL : prioritaire sur celui de la requete */
    void* window_handle;
    uint8_t engine;
    uint8_t audio;
    uint8_t focused;
    uint8_t owns_user_data;          /* ex reserved0 ; 1 = verrou du dossier pris par l'hote */
    int32_t (*is_key_down)(int32_t key_code, void* user);
    void (*log)(int32_t level, const char* message_utf8, void* user);
    void* user;
    const char* session_path;        /* nouveau ; NULL -> derniere partie si vehicle_id et stage_id sont NULL */
    const char* link_name;           /* nouveau ; NULL = partie non liee */
} rg_host_options;

RG_API int32_t rg_session_resolve(const rg_host_options* o, char* vehicle_id, int32_t vehicle_capacity,
                                  char* stage_id, int32_t stage_capacity);   /* sans hote, sans verrou, sans thread */
RG_API int32_t rg_host_notify_pointer(rg_host* h, int32_t kind, float x, float y);   /* HostPointerEvent */
RG_API int32_t rg_host_render_quality(rg_host* h);   /* HostRenderQuality, 0 a 3 ; negatif = erreur */
RG_API int32_t rg_host_display_mode(rg_host* h);     /* HostDisplayMode : 0 fenetre, 1 plein ecran sans bordure */
```

- Les 13 exports de la version 1 gardent leur signature ; 17 exports en tout, liste contrôlée par `tools/native/publish-host.ps1` (~7-11).
- Choix de la partie, dans cet ordre : `session_path` non NULL → `SessionRequest.Load(path).ApplyTo` (identifiants ignorés ; fichier absent ou illisible → `RG_E_DATA`) ; `vehicle_id` et `stage_id` NULL → `SessionRequest.LoadLast(content)` ; les deux donnés → comme la version 1 (essais, banc) ; un seul des deux → `RG_E_ARGUMENT`.
- `rg_session_resolve` : même choix, rend les deux identifiants (UTF-8, 0 final) ; capacité insuffisante → `RG_E_ARGUMENT`.
- `owns_user_data` = 1 → `HostOptions.OwnsUserData` ; verrou déjà tenu → `RG_E_STATE`, message de l'exception dans `rg_last_error`. `link_name` → `HostOptions.LinkName`.
- `rg_host_notify_pointer` → `GameHost.NotifyPointer` ; `kind` hors de 0 à 5 → `RG_E_ARGUMENT`.
- Constantes ajoutées, égales aux énumérations de `Host` : `RG_EVENT_ACTION` 0, `RG_EVENT_NOTICE` 1, `RG_EVENT_COCKPIT` 2, `RG_EVENT_SIMULATION_FAULT` 3, `RG_EVENT_QUIT_REQUESTED` 4 ; `RG_PAUSE_RUNNING` 0, `RG_PAUSE_PAUSED` 1, `RG_PAUSE_RESUMING` 2, `RG_PAUSE_IN_LAUNCHER` 3 ; `RG_POINTER_MOVE` 0, `RG_POINTER_WHEEL` 1, `RG_POINTER_SECONDARY_DOWN` 2, `RG_POINTER_SECONDARY_UP` 3, `RG_POINTER_MIDDLE_DOWN` 4, `RG_POINTER_MIDDLE_UP` 5 ; `RG_QUALITY_LOW` 0 à `RG_QUALITY_ULTRA` 3 ; `RG_DISPLAY_WINDOWED` 0, `RG_DISPLAY_FULLSCREEN` 1.

## Touches (`rg_keys.h`, `rg_win_keys.h`)

- `rg_keys.h` : un `RG_KEY_*` par constante de `HostKeys`, même valeur (les 62 existantes, plus `RG_KEY_PAGE_UP` 4194323, `RG_KEY_PAGE_DOWN` 4194324, `RG_KEY_HOME` 4194317, `RG_KEY_END` 4194318).
- `rg_win_keys.h` : la table associe chaque `RG_KEY_*` au **code de balayage** (jeu 1, préfixe `0xE000` pour une touche étendue) de la touche qui porte ce nom sur un clavier QWERTY américain, et non plus à un code virtuel. `rg_win_vk_from_key(key)` = `MapVirtualKeyW(code, MAPVK_VSC_TO_VK_EX)` : le code virtuel de cette **position** dans la disposition active, lu ensuite par `GetAsyncKeyState`. Les liaisons de Godot (`PhysicalKeycode`) désignent ainsi la même touche physique dans Unreal, en AZERTY comme en QWERTY.
- Références : `A` 0x1E, `Q` 0x10, `W` 0x11, `Z` 0x2C, `M` 0x32, `Space` 0x39, `Escape` 0x01, `F1` 0x3B, `Up` 0xE048, `Home` 0xE047, `PageUp` 0xE049, `End` 0xE04F, `PageDown` 0xE051.

## Client Unreal

- Ligne de commande : `-session=<chemin>`, `-link=<nom>` (`FParse::Value`), passés tels quels. `URacingHostSettings` : `VehicleId` et `StageId` vides par défaut (non vides : essais et automatisation, comme la version 1) ; `UserDataDir` vide par défaut → `user_data_dir` NULL ; `owns_user_data` = 1 quand une fenêtre existe.
- Carte : avant de créer l'hôte, `rg_session_resolve` ; carte du circuit = `/Game/Maps/<premier mot de stage_id, initiale en capitale>` (règle de `tools/unreal/import_content.py`, `build_map` ~92 : `imola_2024` → `Imola`). Autre que la carte ouverte → `OpenLevel`, l'hôte se crée au `StartPlay` suivant. Carte ou `Content/Imported/Vehicles/<id>/nodes.json` absent → aucun hôte, message à l'écran : « Contenu non importé : `<id>` — tools/unreal/import-content.ps1 -Stage `<circuit>` -Vehicle `<véhicule>` ».
- Affichage, après la création de l'hôte : `rg_host_display_mode` → `UGameUserSettings::SetFullscreenMode` (`WindowedFullscreen` ou `Windowed`, jamais `Fullscreen`) ; `rg_host_render_quality` → `SetOverallScalabilityLevel` (0 à 3) ; `ApplySettings(false)`. `DefaultInput.ini` (~64-65) : bascules Alt+Entrée et F11 désactivées.
- Souris : par image, déplacement relatif (`GetInputMouseDelta`, pixels), crans de molette, fronts des boutons droit et milieu → `rg_host_notify_pointer`. Aucun sens donné dans le client.
- Événements (`TickHost` ~120-124) : `RG_EVENT_QUIT_REQUESTED` → `FPlatformMisc::RequestExit(false)` ; `RG_EVENT_NOTICE` → texte gardé 2 s pour le HUD.
- HUD (`ARacingHud`, `DrawText`) : vitesse (existant) ; notice ; `pause_state` : 1 « Pause — Échap : reprendre · Maj+Échap : quitter », 2 décompte (`resume_countdown` arrondi au-dessus), 3 « Pause — réglages dans le launcher » (textes du plan 25 et du plan 43).
- Création refusée (`RG_E_STATE`, verrou) : message de `rg_last_error` à l'écran, aucun hôte.

## Launcher

- Moteur « Unreal » ajouté au choix ; dossier `HostPaths.UserDataDirectory(HostEngine.Unreal)` : à sa création, les commandes de Godot y sont copiées (`SeedControls`, plan 25).
- `EngineLaunch.FindUnrealEditor()` (`string?`, `Host`) : `RACINGGAME_UNREAL` s'il contient `Engine/Binaries/Win64/UnrealEditor.exe` ; sinon le `UE_5.x` de plus haute version, 5.5 au moins, sous `%ProgramFiles%\Epic Games` puis `%USERPROFILE%\Epic Games` (règle de `tools/unreal/find-unreal.ps1`). Surcharge interne à racines données pour les scénarios.
- Défaut de développement : exécutable trouvé ci-dessus ; arguments `"<racine>/src/RacingGame.Unreal/RacingGame.uproject" -game -session={session} -link={link}` ; contenu `<racine>/src/RacingGame.Client`.

## Scénarios

| Nom | Vert au prompt | Vérifie |
|---|---|---|
| `natif : API C` (existant, mis à jour) | 02 | version 2 ; `struct_size` 88 (version 1) → -1 ; 17 exports |
| `natif : requête de session` | 02 | `session_path` → véhicule et circuit de la requête dans `rg_host_session_info` ; identifiants NULL sans chemin → dernière partie ; un seul identifiant → -1 ; fichier absent → -3 ; `rg_session_resolve` rend les mêmes identifiants, sans verrou ni thread résiduel ; capacité 1 → -1 |
| `natif : dossier et verrou` | 02 | `user_data_dir` NULL, moteur 1 → dossier Unreal sous `RACINGGAME_USERDATA`, commandes de Godot copiées ; `owns_user_data` : seconde création → -2 et message ; après `rg_host_destroy` → 0 |
| `natif : lien` | 02 | `link_name` sur un `LauncherLink` du processus : `hello` (`unreal`) ; Échap par `rg_host_notify_key` → `paused`, `pause_state` 3 ; `resume` → 2 puis 0 |
| `natif : souris et affichage` | 02 | `kind` 6 → -1 ; même caméra libre qu'avec `GameHost.NotifyPointer` pour la même suite de gestes ; qualité et mode lus = réglages écrits par le catalogue avant la création |
| `natif : constantes` | 02 | chaque constante de `rg_host.h` (lu comme un texte) = valeur de l'énumération de `Host` |
| `natif : positions physiques` | 03 | `rg_keys.h` = `HostKeys` (66 lignes, mêmes valeurs) ; `rg_win_keys.h` : une ligne par `RG_KEY_*`, aucun code de balayage en double, références ci-dessus |
| `options : moteur Unreal` | 06 | `FindUnrealEditor` : variable prioritaire, plus haute version, 5.4 ignorée, rien → null ; `Build` : `-session="…" -link="…"` |

Test Unreal (prompt 04) : `RacingGame.Host.SessionPath` : requête écrite dans un dossier temporaire, hôte créé par `-session`, véhicule de `rg_host_session_info` = celui de la requête.
