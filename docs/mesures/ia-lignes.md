# Lignes apprises : génération `--ai-lines` (plan 141, prompt 03 ; régénérées à la révision 19, 22 décembre 2026)

Commande : `dotnet run --project src/RacingGame.DevTools -c Release --no-build -- --ai-lines` (défaut : 30 itérations, parallélisme = tous les cœurs). Durée totale : 3 109 s (journal brut hors suivi git, `artifacts/ia-lignes.log`).

Colonnes : circuit, véhicule, statut, tour de recherche (s), tour de validation minimal (s), rythme (`Pace`), marge (1 − `Pace`/`SearchPace`), itérations, secondes écoulées.

| Circuit | Véhicule | Statut | Tour recherche | Tour validation min | Rythme | Marge | Itérations | Secondes |
|---|---|---|---|---|---|---|---|---|
| daytona | 2024_porsche_992_gt3_r | écrit | 118,767 | 118,537 | 0,600 | 0,0 % | 24 | 286 |
| daytona | indycar_2026_road | échec (aucun tour valide) | - | - | - | - | 3 | 48 |
| daytona | mercedes_amg_gt3 | échec (aucun tour valide) | - | - | - | - | 3 | 89 |
| daytona | porsche_992_gt3_cup | échec (aucun tour valide) | - | - | - | - | 3 | 90 |
| long_beach | 2024_porsche_992_gt3_r | écrit | 89,387 | 88,298 | 0,600 | 0,0 % | 22 | 211 |
| long_beach | indycar_2026_road | écrit | 85,731 | 85,731 | 0,850 | 0,0 % | 24 | 177 |
| long_beach | mercedes_amg_gt3 | écrit | 87,548 | 87,196 | 0,600 | 0,0 % | 24 | 239 |
| long_beach | porsche_992_gt3_cup | écrit | 90,611 | 89,853 | 0,600 | 0,0 % | 25 | 224 |
| road_atlanta | 2024_porsche_992_gt3_r | écrit | 89,274 | 88,942 | 0,600 | 0,0 % | 29 | 270 |
| road_atlanta | indycar_2026_road | échec (validation : offline au tour 4) | - | - | - | - | 5 | 82 |
| road_atlanta | mercedes_amg_gt3 | échec (validation : hors limites) | - | - | - | - | 27 | 278 |
| road_atlanta | porsche_992_gt3_cup | échec (validation : hors limites) | - | - | - | - | 27 | 274 |
| sebring | 2024_porsche_992_gt3_r | écrit | 134,110 | 133,372 | 0,600 | 0,0 % | 25 | 315 |
| sebring | indycar_2026_road | échec (aucun tour valide) | - | - | - | - | 3 | 22 |
| sebring | mercedes_amg_gt3 | écrit | 132,124 | 132,203 | 0,588 | 2,0 % | 24 | 278 |
| sebring | porsche_992_gt3_cup | écrit | 149,834 | 151,127 | 0,588 | 2,0 % | 17 | 213 |

## Couples sans fichier

- `imola_2024` (4 couples) : pas de `stage.json` dans `content/stages/imola_2024/`, seulement les fichiers visuels du tracé. L'outil ne le traite pas.
- Échecs « aucun tour valide » : indycar à Daytona et à Sebring, Mercedes et Porsche Cup à Daytona : 3 itérations seulement, la recherche ne donne pas de tour valide.
- Échecs « validation : hors limites » : Mercedes et Porsche Cup à Road Atlanta, après 4 essais de validation à 1 % d'écart.
- Régression de la révision 19 : indycar à Road Atlanta échoue (« validation : offline au tour 4 », deux essais), alors que la révision 18 l'écrivait (92,223 s, rythme 0,600). Le fichier `road_atlanta/ai/indycar_2026_road.line.json` n'est pas réécrit : il garde la signature `m18` et est périmé.
- Long Beach, indycar : tour de recherche 86,139 s (révision 18) vers 85,731 s (révision 19), rythme 0,850 inchangé.
- Les blocs `limit` de `long_beach/indycar_2026_road` et `sebring/porsche_992_gt3_cup` sont effacés par l'outil ; ils seront réimportés après la fusion.

Bilan : 9 fichiers sur 20 couples (10 à la révision 18).
