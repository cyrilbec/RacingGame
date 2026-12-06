# Contrat — flore des lieux

Lu par les prompts 11 à 14.

## Essences autorisées par circuit

Flore du lieu réel ; l'essence emblématique domine. Chêne de Californie (Quercus agrifolia) et chênes du Piémont : représentés par les chênes existants (même genre).

| Circuit | Lieu | Autorisées |
|---|---|---|
| `sebring` | Floride centrale | `live_oak`, `laurel_oak`, `slender_oak`, `slash_pine`, `sabal`, `saw_palmetto`, `scrub` |
| `daytona` | Floride (côte est) | `live_oak`, `laurel_oak`, `slender_oak`, `slash_pine`, `sabal`, `saw_palmetto`, `scrub` |
| `long_beach` | Californie du Sud, front de mer | `washingtonia`, `canary_palm`, `ficus`, `jacaranda`, `eucalyptus`, `live_oak`, `scrub` |
| `road_atlanta` | Géorgie, Piémont (Braselton) | `loblolly_pine`, `laurel_oak`, `slender_oak`, `tulip_poplar`, `sweetgum`, `hickory`, `scrub` |

`imola_2024` : hors périmètre (plan 66, `plane_tree`, `lombardy_poplar`, `italian_cypress`).

## Remplacement par `remap_species.py`

`tools/content/assetto_corsa/remap_species.py --stage content/stages/<id> --config tools/content/assetto_corsa/vegetation/<id>.json` lit la clé `remap` de la configuration et réécrit `vegetation.json` en place. Idempotent : une seconde exécution ne change rien. `extract_card_trees.py` applique la même fonction (`remap_trees(trees, rules, seed)`) avant l'écriture, pour qu'un réimport donne le même résultat.

`remap` : liste de règles `{"from": [essences], "maxHeightM": h ou absent, "to": [[essence, poids], ...]}`. Pour chaque arbre, dans l'ordre du fichier, la première règle dont `from` contient son essence (et dont `maxHeightM` est respecté) tire sa nouvelle essence avec `random.Random(67 * 1_000_003 + rang)` et les poids normalisés. Un arbre sans règle est inchangé. Seul `species` change, plus `heightM` ramené dans `[0,6 ; 1,25] × hauteur type` de la nouvelle essence (tableau de `contrat-essences.md`, `live_oak` 14,6, `washingtonia` 17,0, `sabal` 8,7, `scrub` inchangé) ; `variant` est retiré de nouveau au même tirage ; `x`, `y`, `z`, `yawDeg`, `rMaxM` ne bougent pas.

## Règles initiales

Daytona et Sebring : `{"from": ["washingtonia"], "to": [["sabal", 1]]}`.

Long Beach :
- `{"from": ["washingtonia"], "maxHeightM": 14, "to": [["canary_palm", 0.5], ["washingtonia", 0.5]]}`
- `{"from": ["sabal"], "to": [["canary_palm", 1]]}`
- `{"from": ["laurel_oak"], "to": [["ficus", 0.4], ["eucalyptus", 0.25], ["jacaranda", 0.2], ["live_oak", 0.15]]}`
- `{"from": ["slender_oak"], "to": [["jacaranda", 0.5], ["ficus", 0.5]]}`
- `{"from": ["saw_palmetto"], "to": [["scrub", 1]]}`

Road Atlanta :
- `{"from": ["slash_pine"], "to": [["loblolly_pine", 1]]}`
- `{"from": ["live_oak", "laurel_oak"], "to": [["laurel_oak", 0.35], ["tulip_poplar", 0.25], ["sweetgum", 0.2], ["hickory", 0.2]]}`
- `{"from": ["slender_oak"], "to": [["slender_oak", 0.3], ["sweetgum", 0.4], ["tulip_poplar", 0.2], ["hickory", 0.1]]}`

## Contrôle `check_flore.py`

`tools/content/check_flore.py [--stage <id>]` : pour chaque circuit du tableau, toute valeur `species` de `content/stages/<id>/vegetation.json` et des fichiers `tools/content/trackside/dressing/<id>*.json` doit être autorisée et présente dans `content/vegetation/species.json` ; code 1 et liste `circuit : essence : nombre` sinon. Sortie : une ligne par circuit (`OK <id> <n> arbres` ou `ECHEC …`). Test : `tools/content/test_check_flore.py` (essence interdite détectée, essence autorisée acceptée).
