# Lignes apprises : génération `--ai-lines` (plan 141, prompt 03)

Commande : `dotnet run --project src/RacingGame.DevTools -c Release --no-build -- --ai-lines` (défaut : 30 itérations, parallélisme = tous les cœurs). Durée totale : 2 591 s (journal brut hors suivi git, `artifacts/ia-lignes.log`).

Colonnes : circuit, véhicule, statut, tour de recherche (s), tour de validation minimal (s), rythme (`Pace`), marge (1 − `Pace`/`SearchPace`), itérations, secondes écoulées.

| Circuit | Véhicule | Statut | Tour recherche | Tour validation min | Rythme | Marge | Itérations | Secondes |
|---|---|---|---|---|---|---|---|---|
| daytona | 2024_porsche_992_gt3_r | écrit | 118,767 | 118,537 | 0,600 | 0,0 % | 24 | 232 |
| daytona | indycar_2026_road | échec (aucun tour valide) | - | - | - | - | 3 | 37 |
| daytona | mercedes_amg_gt3 | échec (aucun tour valide) | - | - | - | - | 3 | 73 |
| daytona | porsche_992_gt3_cup | échec (aucun tour valide) | - | - | - | - | 3 | 71 |
| long_beach | 2024_porsche_992_gt3_r | écrit | 89,387 | 88,298 | 0,600 | 0,0 % | 22 | 171 |
| long_beach | indycar_2026_road | écrit | 86,139 | 86,139 | 0,850 | 0,0 % | 30 | 147 |
| long_beach | mercedes_amg_gt3 | écrit | 87,548 | 87,196 | 0,600 | 0,0 % | 24 | 182 |
| long_beach | porsche_992_gt3_cup | écrit | 90,611 | 89,853 | 0,600 | 0,0 % | 25 | 169 |
| road_atlanta | 2024_porsche_992_gt3_r | écrit | 89,274 | 88,942 | 0,600 | 0,0 % | 29 | 227 |
| road_atlanta | indycar_2026_road | écrit | 92,223 | 92,223 | 0,600 | 0,0 % | 19 | 111 |
| road_atlanta | mercedes_amg_gt3 | échec (validation : hors limites) | - | - | - | - | 27 | 218 |
| road_atlanta | porsche_992_gt3_cup | échec (validation : hors limites) | - | - | - | - | 27 | 229 |
| sebring | 2024_porsche_992_gt3_r | écrit | 134,110 | 133,372 | 0,600 | 0,0 % | 25 | 279 |
| sebring | indycar_2026_road | échec (aucun tour valide) | - | - | - | - | 3 | 24 |
| sebring | mercedes_amg_gt3 | écrit | 132,124 | 132,203 | 0,588 | 2,0 % | 24 | 235 |
| sebring | porsche_992_gt3_cup | écrit | 149,834 | 151,127 | 0,588 | 2,0 % | 17 | 177 |

## Couples sans fichier

- `imola_2024` (4 couples) : pas de `stage.json` dans `content/stages/imola_2024/`, seulement les fichiers visuels du tracé. L'outil ne le traite pas.
- Échecs « aucun tour valide » : indycar à Daytona et à Sebring, Mercedes et Porsche 992 GT3 R à Daytona, Porsche 992 Cup à Daytona : 3 itérations seulement, la recherche ne donne pas de tour valide.
- Échecs « validation : hors limites » : Mercedes et Porsche Cup à Road Atlanta, après 4 essais de validation à 1 % d'écart.

Bilan : 10 fichiers sur 20 couples.
