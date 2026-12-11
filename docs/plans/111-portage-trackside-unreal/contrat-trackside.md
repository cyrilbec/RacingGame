# Contrat — table de liaison des objets de bord de piste

Figé par le prompt 01 ; référence des prompts suivants. Ce fichier ne modifie aucun code : le bump d'API et l'export sont faits au prompt 03.

## Règles

- Nouvel export C `rg_host_trackside_bindings`, à côté de `rg_host_trackside_objects` (inchangé).
- Une entrée par élément de `SessionInfo.TracksideObjects`, dans le même ordre. `binding_index` d'une entrée = son rang = `rg_trackside_object.binding_index`. Un identifiant ne change pas de rang pendant la session.
- Aucune logique : l'export copie la table construite par `GameHost.Compose.cs` (`BuildTracksideObjects`). La table est figée à la création de la session.
- Texte : pas de nouveau type. Convention déjà en place pour `rg_session_info` et `rg_vehicle_info` : `const char*` UTF-8 terminé par NUL, mémoire de l'hôte, valable jusqu'à `rg_host_destroy`, jamais libérée par le client. Le client ne copie ni n'alloue rien pour lire la table.
- Les liaisons visuelles sont des clés de `visuals` du manifeste, reçues en texte (`visual_keys`, tableau de `visual_count` pointeurs), dans l'ordre de `TracksideObjectInfo.VisualBindings`.

## Struct (miroir de `TracksideObjectInfo`, à ajouter à `rg_host.h` au prompt 03)

```c
/* API 25 : table de liaison statique, un element par SessionInfo.TracksideObjects. Miroir de TracksideObjectInfo. */
typedef struct rg_trackside_binding {
    uint32_t binding_index;            /* offset  0, 4 o : rang = rg_trackside_object.binding_index */
    int32_t  parent_index;             /* offset  4, 4 o : binding_index du parent, -1 si aucun (corps racine) */
    uint8_t  family;                   /* offset  8, 1 o : 1 = barriere de pneus, 2 = mobile */
    uint8_t  reserved[3];              /* offset  9, 3 o : zero */
    int32_t  visual_count;             /* offset 12, 4 o : nombre de cles dans visual_keys, >= 0 */
    rg_vec3  clip_center_m;            /* offset 16, 12 o : centre du clip, metres, repere du moteur (comme rg_trackside_object.pose) */
    rg_vec3  clip_half_size_m;         /* offset 28, 12 o : demi-dimensions du clip, metres, >= 0 */
    const char* const* visual_keys;    /* offset 40, 8 o (aligne 8) : visual_count chaines UTF-8 NUL ; NULL si visual_count == 0 */
} rg_trackside_binding;
RG_STATIC_ASSERT(sizeof(rg_trackside_binding) == 48, "rg_trackside_binding");
RG_STATIC_ASSERT(offsetof(rg_trackside_binding, clip_center_m) == 16, "rg_trackside_binding.clip_center_m");
RG_STATIC_ASSERT(offsetof(rg_trackside_binding, visual_keys) == 40, "rg_trackside_binding.visual_keys");
```

- Alignement du type : 8 (le pointeur) ; `rg_vec3` = 3 `float`, alignement 4, taille 12. Cible 64 bits uniquement (comme le reste de l'API) : la taille 48 n'est pas valable en 32 bits.
- Les `reserved` sont écrits à zéro par l'hôte ; le client les ignore.
- Pas de `struct_size` : le tableau est écrit par l'hôte dans un tampon du client, comme `rg_trackside_object`. Tout changement de layout suit la règle de bump ci-dessous.
- Le côté géré porte un `[StructLayout(LayoutKind.Sequential)]` miroir (types blittables) ; `visual_keys` pointe vers une mémoire native fixée, allouée une fois à la création de la session et libérée à `rg_host_destroy`.
- Les champs `HalfSizeMeters`, `PositionMeters`, `Forward`, `Up`, `LocalOffsetMeters` de `TracksideObjectInfo` ne sont pas exposés : le client lit les poses par `rg_host_trackside_objects`.

## Signature

```c
RG_API int32_t rg_host_trackside_bindings(rg_host* h, rg_trackside_binding* dst, int32_t capacity);
```

Même convention que `rg_host_trackside_objects` :

- `dst == NULL` : retourne le nombre d'entrées (`capacity` ignoré s'il vaut 0).
- Sinon copie `min(capacity, n)` entrées et retourne ce nombre.
- `capacity < 0`, ou `dst == NULL` avec `capacity > 0` : `RG_E_ARGUMENT` (négatif).
- Handle invalide : erreur négative habituelle. Aucune allocation côté appelant hors son tampon.
- Valide dès que la session existe ; le retour égale `rg_trackside_objects` count (`SessionInfo.TracksideObjects.Count`) et ne change pas pendant la session.

## Règle de bump

- `RG_API_VERSION` passe de 24 à 25 (`rg_host.h:15` et la constante gérée correspondante), dans le prompt 03 uniquement. Raison : nouvel export + nouvelle struct publique.
- Toute modification ultérieure de `rg_trackside_binding` (ajout, retrait, réordonnancement, changement de type) impose un nouveau bump et une mise à jour du `static_assert`.
- Le prompt 03 met aussi à jour les `static_assert` côté C et la vérification de tailles côté géré (scénario headless d'architecture) ; ce prompt-ci ne touche à aucun fichier de `src/`.

## Valeurs de test (session de référence, `MobileObjectScenarios.cs:39-67`)

Session : une barrière de pneus, deux cônes mobiles (`alpha`, `zeta`) et un panneau (`Board`) avec ses pièces ; 7 entrées publiées triées par identifiant stable (les identifiants exacts des pièces viennent des helpers `Cone`/`Board`/barrière du scénario).

| Contrôle | Attendu |
|---|---|
| nombre d'entrées de `rg_host_trackside_bindings` (`dst == NULL`) | 7 = `TracksideObjectCount` |
| `bindings[i].binding_index` pour i = 0..6 | i (rang = `rg_trackside_object.binding_index`) |
| `bindings[0].family` | 2 (mobile `alpha`) ; `parent_index == -1` |
| `bindings[1].family` | 1 (barrière de pneus) ; `parent_index == -1` |
| `bindings[2]` (panneau) | `family == 2`, `parent_index == -1` |
| `bindings[3..]` correspondant à des pièces du panneau | `parent_index == 2` |
| toute entrée racine | `parent_index == -1` ; toute pièce : `parent_index` < nombre d'entrées et ≠ son propre rang |
| `visual_count` / `visual_keys` | `visual_count == VisualBindings.Count` ; `visual_keys == NULL` ssi `visual_count == 0` ; chaque clé égale la chaîne gérée à même rang |
| `clip_half_size_m` | chaque composante >= 0 ; égale `ClipHalfSizeMeters` ; `clip_center_m` égale `ClipCenterMeters` |
| `sizeof(rg_trackside_binding)` | 48 (C et géré) |
| appel avec `capacity = 3` | retourne 3, copie les 3 premières entrées |
| appel avec `capacity = -1` | `RG_E_ARGUMENT` |
| second appel après `rg_host_session_info` d'une nouvelle partie (reset de la session) | mêmes rangs, mêmes `binding_index` : rien ne change de rang |
| allocations côté appelant lors de 1000 lectures | 0 octet (aucune copie de texte, pointeurs de l'hôte) |

Les valeurs de position (`clip_center_m`, `clip_half_size_m`) se comparent à celles de `TracksideObjectInfo` de la session de référence, sans conversion de repère propre à l'export : le contrat de repère est celui de `rg_trackside_object` (repère du moteur).
