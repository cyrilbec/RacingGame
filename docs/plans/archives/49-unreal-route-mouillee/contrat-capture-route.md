# Contrat — planches de la route

Complète le contrat de capture du plan 46 (`docs/plans/archives/46-unreal-lumiere/contrat-capture.md`, inchangé pour le reste) et le script `tools/unreal/capture-track-render.ps1`.

## États ajoutés (tableau `$etats`, l.~32-36)

| État | `preset` | `intensity` | `initialWater` | `rubberLevel` | Forçage |
|---|---|---|---|---|---|
| `sec`, `couvert`, `pluie` | inchangés | inchangés | 4 (inchangé) | 0 | inchangés |
| `gomme` | 0 | 0 | 0 (Dry) | 1 | `rain` = 0,0 |
| `humide` | 0 | 0 | 1 (Damp) | 1 | `rain` = 0,0 |
| `mouille` | 1 | 60 | 3 (Soaked) | 1 | `rain` = 1,0 |

- Chaque état porte ses clés `initialWater` et `rubberLevel`, reportées dans la requête de session (l.~114-117) à la place des valeurs fixes.
- `-State` accepte `gomme`, `humide`, `mouille` et `route` (= `gomme`, `humide`, `mouille`, dans cet ordre). `tous` reste `sec`, `couvert`, `pluie`.

## Diagnostic

- Paramètre `-RoadDebug <0|1>` (défaut 0) : ajoute `-rgroaddebug=<n>` à la ligne de commande du client.
- Client : `ARacingRoadSurface` lit `-rgroaddebug=` (`FParse::Value`) et règle le paramètre `DebugMode` de ses matériaux (contrat-calque.md).

## Journal attendu (préfixe `RG_ROAD`, catégorie `LogRacingRender`)

- `RG_ROAD calque blocs=<n> sommets=<n> triangles=<n> station_max=<m>` : une fois, à la construction.
- `RG_ROAD textures gomme=<W>x<H> eau=<W>x<H> rev_gomme=<n> rev_eau=<n>` : à chaque envoi d'une texture, au plus une fois par seconde dans le journal.
- `RG_ROAD traces points=<n> rubans=<n> quads=<n>` : toutes les 5 s quand le nombre de quads a changé.

## Critère d'une planche `route`

Les critères de `stats.txt` du plan 46 valent toujours (noir, brûlé). En plus, le journal de chaque état contient `RG_ROAD calque`, et `RG_ROAD textures` avec `rev_gomme` > 0 (tous les états `route`) et `rev_eau` > 0 (`humide`, `mouille`).
