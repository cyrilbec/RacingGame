# Contrat — API C de l'hôte

Lu par les prompts 02, 03, 06, 08. En-tête écrit à la main : `src/RacingGame.Host.Native/include/rg_host.h` (il inclut `rg_frame_view.h`, généré au prompt 04, et `rg_keys.h`). Exports en C# dans `src/RacingGame.Host.Native/Exports*.cs`, `[UnmanagedCallersOnly(EntryPoint = "<nom>", CallConvs = [typeof(CallConvCdecl)])]`.

## Règles

- Version : `#define RG_API_VERSION 1` ; `rg_api_version()` la rend.
- Chaînes : UTF-8 terminées par 0. Entrées copiées pendant l'appel ; sorties valables jusqu'à `rg_host_destroy`.
- Retour `int32_t` : `0` succès, `< 0` erreur (`RG_E_ARGUMENT = -1`, `RG_E_STATE = -2`, `RG_E_DATA = -3`, `RG_E_INTERNAL = -4`). Chaque export attrape **toute** exception (aucune ne traverse la frontière), mémorise son message dans un `[ThreadStatic]` et rend le code. `ArgumentException` → `-1` ; `InvalidOperationException` → `-2` ; `InvalidDataException`, `FileNotFoundException`, `DirectoryNotFoundException` → `-3` ; autre → `-4`.
- Poignée : `rg_host*` opaque = `GCHandle.ToIntPtr` d'un `NativeHost` (contrat de composition). Poignée nulle ou libérée → `-1`.
- Thread : tous les appels d'une poignée viennent d'un même thread (celui du moteur), sauf `rg_last_error`, qui lit le thread appelant.

## Options

```c
typedef struct rg_host_options {
    uint32_t struct_size;            /* sizeof(rg_host_options) ; autre valeur -> RG_E_ARGUMENT */
    const char* content_root;        /* requis */
    const char* user_data_dir;       /* NULL -> dossier Godot (réglages partagés) */
    const char* vehicle_id;          /* requis, ex. "porsche_992_gt3_cup" */
    const char* stage_id;            /* requis, ex. "imola_2024" */
    const char* replay_path;         /* NULL = conduite */
    void* window_handle;             /* HWND ; NULL = sans périphérique exclusif */
    uint8_t engine;                  /* HostEngine : 0 Godot, 1 Unreal, 2 Unity */
    uint8_t audio;                   /* 0 aucun, 1 FMOD */
    uint8_t focused;                 /* 0 ou 1 */
    uint8_t reserved0;
    int32_t (*is_key_down)(int32_t key_code, void* user);               /* NULL = aucune touche */
    void (*log)(int32_t level, const char* message_utf8, void* user);   /* NULL = rien ; level = HostLogLevel */
    void* user;
} rg_host_options;
```

Côté C# : struct miroir `RgHostOptions` (`StructLayout Sequential`), pointeurs de fonctions `delegate* unmanaged[Cdecl]<int, nint, int>` et `delegate* unmanaged[Cdecl]<int, byte*, nint, void>`, enveloppés en `Func`/`Action` pour `NativeHostOptions`.

## Exports

| Signature C | Effet |
|---|---|
| `int32_t rg_api_version(void)` | `RG_API_VERSION` |
| `int32_t rg_frame_view_size(void)` | `Unsafe.SizeOf<FrameView>()` ; le client compare à `sizeof(rg_frame_view)` |
| `int32_t rg_host_create(const rg_host_options* o, rg_host** out)` | `NativeHost.Create` (compose) ; `*out` = poignée |
| `int32_t rg_host_start(rg_host* h)` | `Start` ; second appel → `RG_E_STATE` |
| `int32_t rg_host_tick(rg_host* h, double real_dt, rg_frame_view* view)` | `Tick(real_dt, ref *view)` ; `view` nul → `-1` |
| `int32_t rg_host_notify_key(rg_host* h, int32_t key_code)` | appui de touche (codes `rg_keys.h`) |
| `int32_t rg_host_set_focused(rg_host* h, int32_t focused)` | focus de la fenêtre |
| `int32_t rg_host_send_action(rg_host* h, int32_t action)` | `Host.Commands.Send((HostAction)action)` ; valeur hors énumération → `-1` |
| `int32_t rg_host_next_event(rg_host* h, rg_host_event* out)` | `1` si un événement est sorti de la file, `0` sinon |
| `int32_t rg_host_session_info(rg_host* h, const rg_session_info** out)` | prompt 03 ([contrat-session-info.md](contrat-session-info.md)) |
| `void rg_host_destroy(rg_host* h)` | `Dispose`, libère la poignée et la mémoire native ; nul accepté |
| `int32_t rg_last_error(char* buffer, int32_t capacity)` | copie le dernier message (tronqué, terminé par 0) ; rend sa longueur en octets |
| `int32_t rg_diag_solver_hash(const char* content_root, const char* vehicle_id, const char* stage_id, int32_t steps, uint64_t* out)` | prompt 04 |

`rg_host_event` est `HostEvent` (généré dans `rg_frame_view.h`).

## `rg_keys.h` (écrit à la main au prompt 02)

`#define RG_KEY_<NOM> <code>` pour chaque ligne de la table `NativeKeys` de [contrat-composition-native.md](contrat-composition-native.md) (`RG_KEY_A` … `RG_KEY_Z`, `RG_KEY_0` … `RG_KEY_9`, `RG_KEY_F1` … `RG_KEY_F12`, `RG_KEY_ESCAPE`, etc., noms en majuscules avec `_` : `RG_KEY_KP_ADD`).
