# Prompt 02 — API C : cycle de vie, image et événements

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-api-c.md](contrat-api-c.md), [contrat-composition-native.md](contrat-composition-native.md).

- Objectif : les exports du contrat sauf `rg_host_session_info` (prompt 03) et `rg_diag_solver_hash` (prompt 04), l'en-tête `rg_host.h` et `rg_keys.h`. Pas encore de publication NativeAOT : tout se teste en JIT dans le headless.
- Fichiers de départ :
  - `src/RacingGame.Host.Native/NativeHost.cs`, `NativeHostOptions.cs`, `NativeKeys.cs` (prompt 01) ;
  - `src/RacingGame.Host/HostEvents.cs` (`TryDequeueEvent`, `HostEvent`), `src/RacingGame.Host/HostCommands.cs` (`Send(HostAction)`), `src/RacingGame.Host/FrameView.cs` ;
  - `src/RacingGame.Physics.Headless/NativeHostScenarios.cs` (prompt 01).
- Découpage : `Exports.cs` (cycle de vie, tick, touches, actions, événements), `ExportErrors.cs` (`[ThreadStatic]` message, conversion d'exception en code, `rg_last_error`), `RgHostOptions.cs` (struct miroir et conversion vers `NativeHostOptions`). 500 lignes au plus par fichier.
- `rg_host.h` : en attendant le prompt 04, inclut `rg_frame_view.h` s'il existe. Sinon, déclarer `typedef struct rg_frame_view rg_frame_view;` et `typedef struct rg_host_event rg_host_event;`, à retirer au prompt 04. Prototypes `__declspec(dllimport)` sous `#ifdef _WIN32`, `extern "C"` sous `__cplusplus`.
- Le journal de l'hôte (`log`) est appelé depuis le thread qui journalise, pas seulement celui du moteur : le noter dans le commentaire de `rg_host.h`.
- Scénario « natif : API C » (même fichier, appel des exports par pointeurs de fonctions `&Exports.Methode` vers `delegate* unmanaged[Cdecl]<…>`, comme le ferait du C) :
  - `rg_api_version() == 1` ; `rg_frame_view_size() == Unsafe.SizeOf<FrameView>()` ;
  - options Porsche 992 Cup sur Imola, `audio = 0`, `engine = 1`, `is_key_down` et `log` en fonctions `UnmanagedCallersOnly` du scénario ; `create`, `start`, 240 `tick` séparés de 8 ms (tick final > 0), `send_action` d'une action neutre (choisir une `HostAction` sans effet sur la conduite et la nommer), `notify_key(RG_KEY_C)`, `next_event` vidé, `destroy` ;
  - erreurs : `struct_size` faux → `-1` ; `vehicle_id = "inconnu"` → `-3` et `rg_last_error` non vide ; second `start` → `-2` ; `tick` sur poignée nulle → `-1` ; `destroy(NULL)` sans effet ;
  - au moins une ligne du `log` reçue pendant le cycle.
- Scénarios d'itération : `RG_ONLY="natif :|architecture"` ; fin de prompt : headless complet (`AGENTS.md`).
- Critère de sortie : « natif : API C » passe ; aucun export ne laisse sortir d'exception (relire chaque méthode) ; rien de modifié dans `src/RacingGame.Client`.
- Acquis à proposer : liste des exports faits ; action neutre retenue ; forme du `rg_host.h` provisoire.
