# Contrat — en-tête généré et empreinte du solveur

Lu par le prompt 04.

## Génération de `src/RacingGame.Host.Native/include/rg_frame_view.h`

- Commande : `dotnet run --project src/RacingGame.Physics.Headless -c Release -- --write-native-header` (écrit le fichier, puis quitte avec 0). Code dans `src/RacingGame.Physics.Headless/NativeHeaderWriter.cs` (réflexion permise : le headless n'est pas AOT).
- Racines : `FrameView`, `HostEvent`. Toutes les structs atteintes sont émises une fois, dépendances d'abord, dans l'ordre de première rencontre (déterministe).
- Correspondances :

| C# | C |
|---|---|
| `float`, `double` | `float`, `double` |
| `sbyte`, `byte`, `short`, `ushort`, `int`, `uint`, `long`, `ulong` | `int8_t` … `uint64_t` |
| `bool` | `uint8_t` (erreur si `Unsafe.SizeOf` ≠ 1) |
| enum | type entier sous-jacent ; constantes émises en `#define RG_<ENUM>_<MEMBRE> <valeur>` |
| `Vector2`, `Vector3`, `Vector4`, `Quaternion` | `rg_vec2`, `rg_vec3`, `rg_vec4`, `rg_quat` (`float x, y, z, w`) |
| struct `[InlineArray(N)]` d'élément `T` | `typedef struct rg_<nom> { T items[N]; } rg_<nom>;` |
| autre struct | `typedef struct rg_<nom> { … } rg_<nom>;` |
| référence, pointeur managé, champ statique | erreur de génération (message : type et champ) |

- `rg_<nom>` : nom C# en snake_case (`FrameView` → `rg_frame_view`, `HubWheels4` → `rg_hub_wheels4`, `HostEvent` → `rg_host_event`). Champs : nom C# en snake_case (champ ou propriété auto `<X>k__BackingField` → `x`).
- Disposition : séquentielle, `Pack = 4` : alignement d'un champ = min(4, alignement naturel) ; alignement d'une struct = max de ses champs ; taille arrondie à son alignement. Le générateur calcule chaque décalage par cette règle et vérifie la taille totale de chaque struct avec `Unsafe.SizeOf<T>()` (via `MakeGenericMethod`) ; écart = erreur de génération.
- En-tête : `#pragma once`, `#include <stdint.h>`, `#pragma pack(push, 4)` … `#pragma pack(pop)`, `#define RG_FRAME_VIEW_VERSION <FrameView.CurrentVersion>`, puis pour chaque struct `static_assert(sizeof(rg_x) == <n>, "rg_x");` et `static_assert(offsetof(rg_x, champ) == <n>, "rg_x.champ");` (C11 : `_Static_assert` si `__cplusplus` n'est pas défini). Fin de ligne `\n`, aucun horodatage.

## Scénario « natif : en-tête à jour »

Régénère le texte en mémoire et le compare au fichier versionné. Écart → échec avec « relancer --write-native-header ». Le procédé d'ajout d'un champ à `FrameView` (`src/RacingGame.Host/README.md`, « Ajouter un champ à FrameView ») gagne une étape : relancer `--write-native-header`.

## Empreinte du solveur

- `public static class HostDiagnostics` dans `src/RacingGame.Host/HostDiagnostics.cs` : `public static ulong SolverHash(HostContent content, string vehicleId, string stageId, int steps)`.
  - Compose une session par `SessionComposer.Compose` (même chemin que `GameHost.Compose`), sans adversaire, sans audio, sans périphérique, pilote injecté (`IDriverCommandSource`) qui rend au pas `n` (t = n × pas) : accélérateur `0,6` si `n < steps / 2`, sinon `0,3` ; frein `0` ; volant `0,05 · sin(2π · t / 4 s)` rad ; rapport `1` si `t < 3 s`, sinon `2` ; le reste à 0.
  - Appelle `PhysicsSession.Advance()` `steps` fois, sans démarrer la boucle temps réel.
  - Hache (FNV-1a 64 bits, base `14695981039346656037`, premier `1099511628211`) à chaque pas les octets bruts de la position et de l'orientation de la caisse de la publication, puis rend le hachage.
- Export `rg_diag_solver_hash` ([contrat-api-c.md](contrat-api-c.md)) : `DirectoryHostContent(content_root, Path.GetTempPath(), HostEngine.Godot)`, puis `SolverHash`.
- Scénario « natif : empreinte du solveur » : Porsche 992 Cup, Imola, 20 000 pas ; l'appel direct et l'appel par l'export (pointeur de fonction) rendent la même valeur ; deux appels successifs aussi. Si `RG_NATIVE_HASH_OUT` est défini, la valeur y est écrite en hexadécimal sur 16 chiffres, minuscules, sans retour à la ligne.
