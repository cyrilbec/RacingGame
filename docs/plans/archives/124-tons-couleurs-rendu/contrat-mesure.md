# Contrat — mesure et calage

Lu par les prompts 03, 04, 06, 07, 08, 09, 10. Outil : `tools/look/render_compare.py` (commandes `stats`, `zones`, `targets`, `compare`, `albedo` ; aide par `--help`), données `tools/look/render_reference.json`.

## Photos

- Dossier hors dépôt : `../RacingGame-ressources/references/<circuit>/rendu/` (depuis la racine du dépôt ou du worktree), avec `SOURCES.md`. Jamais copiées dans le dépôt ; seules les zones et les cibles chiffrées y entrent.
- Un fichier `utilisateur_*` est une photo de l'utilisateur : elle fixe aussi la lumière (centiles de l'image).
- Familles : `asphalte`, `beton`, `herbe`, `feuillage`, `ciel`. Obligatoires par circuit : `asphalte`, `herbe`, `feuillage`.

## Captures (un seul moteur à la fois, jamais deux captures en parallèle)

| Client | Commande | Sorties |
|---|---|---|
| Unreal | `./tools/unreal/prepare.ps1` (jamais `-Force`), puis `./tools/unreal/capture-track-render.ps1 -Tag <tag> -Stage <circuit> -State sec` | `captures/rendu-unreal/<tag>/<circuit>-sec-<vue>.png`, `stats.txt`, `gpu.txt` |
| Godot | `./tools/godot/capture-track-render.ps1 -Tag <tag> -Stage <circuit> -State sec` | `captures/rendu-piste/<tag>/<circuit>-sec-<vue>.png` |

- Étiquette : `p124-<étape>-<circuit>`, une par circuit (le script d'Unreal vide son dossier à chaque lancement). Étapes : `etat0`, `albedo`, `godot`, `unreal`, `sols`, `vegetation`, `final`, `pluie`.
- Qualité `Haut` et 1920×1080 (défauts des scripts). Pluie : `-State pluie` sous Unreal, `-State mouille` sous Godot.
- `prepare.ps1` réimporte seul une spéciale dont le contenu ou les scripts d'import ont changé (environ 4 minutes par spéciale).
- Godot : le script rend le code 1 si le journal porte une ligne `ERROR:`. Admis quand ces lignes se limitent à `Resource file not found: res://res:`, `Error loading resource: 'res:` et `Can't open file from path 'res://fonts/dashboard.ttf'` (préexistantes) ; toute autre erreur = `Bloqué`.
- `captures/` est ignoré par git : rien n'y est à commiter. Tableaux de comparaison : `--out captures/p124/<étape>-<client>-<circuit>.txt`.

## Comparaison et seuils

`python -I tools/look/render_compare.py compare --client <unreal|godot> --tag p124-<étape>-<circuit> --circuit <circuit>` ; dernière ligne `RESULTAT <circuit> <client> : OK` ou `ECHEC (n)`.

| Grandeur | Seuil |
|---|---|
| luminance d'une famille | écart ≤ 0,05 |
| saturation d'une famille | écart ≤ 0,08 |
| teinte de l'herbe et du feuillage | écart ≤ 15° |
| `p2`, `p50`, `p98` de l'image (circuits ayant une photo `utilisateur_*`) | écart ≤ 0,04 |
| `p2`, `p50`, `p98` et luminance du ciel, road_atlanta (décision de l'utilisateur, plan 124 prompt 06) | écart ≤ 0,05 au lieu de 0,04 |
| `p50` de l'image, sebring et daytona (décision de l'utilisateur, plan 124 prompt 06) | écart ≤ 0,04 à la médiane d'Unreal de l'état initial du même circuit ; la photo ne sert plus de cible pour ce seul point |
| pixels noirs, pixels brûlés | ≤ 0,5 % chacun |
| albédo (`albedo --tag p124-albedo-<circuit> --circuit <circuit>`) | dans la plage de la famille |

## Règle de calage (prompts 06, 08, 09)

1. Trois passes au plus par circuit. Une passe : modifier les valeurs, capturer le ou les clients concernés, comparer.
2. Correction d'une famille : `gain` (ou `albedo`) × `cible / mesure` de la luminance ; `saturation` × `cible / mesure` de la saturation ; teinte trop jaune (mesure inférieure à la cible, pour un vert) : baisser le rouge de `tint` de 0,05 par pas, trop bleue : baisser le bleu. Toujours dans les bornes de [contrat-couleur.md](contrat-couleur.md).
3. Une valeur de contenu sert aux deux clients : retenir celle qui rend le plus petit le plus grand écart absolu des deux clients. Ce qui reste propre à un moteur ne se corrige que par `look.render.<moteur>`.
4. L'albédo prime sur la photo : après le calage d'un circuit, relancer la capture d'albédo d'Unreal (commande inscrite par le prompt 04 dans « Acquis ») ; une famille sortie de sa plage est ramenée dans la plage, et l'écart restant face à la photo est consigné dans le compte rendu, sans bloquer.
5. Hors du cas 4, un verdict `ECHEC` après trois passes : `Bloqué (échec : <circuit> <famille> <client> écart=…)`.

## Échecs préexistants admis

- `./tools/unreal/test.ps1` : `RacingGame.Host.CameraAnchors`, `RacingGame.Host.Wipers`, `RacingGame.Verification.Presentation.Rubber`, `.TireShape`, `.Water`, `RacingGame.Verification.Cockpit`, `RacingGame.Verification.SimulatedControls`.
- `python -I tools/check_docs.py` : six erreurs de symbole (`IFramePublisher`, `TireCamberScenarios`).
- Tout autre échec se vérifie par `git stash` (`AGENTS.md`).
