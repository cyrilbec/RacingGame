# Rythme de l'IA à Sebring, Porsche 992 GT3 Cup (plan 141, prompt 01)

Mesure générée par `dotnet run --project src/RacingGame.DevTools -c Release -- --ai-rhythm-report docs/mesures/ia-rythme-sebring.md`. Pneus à 20 °C avec couvertures à mi-fenêtre (`TireStartConditions.Optimal`), comme la recherche. « Modèle des adversaires » : brosse à 10 éléments, solveur et pilote à 550 Hz sous une session à 1 000 Hz (cadence de `OpponentScheduler`).

Réglages de la recherche et des pilotes appris : freinage à 85 % de la capacité mesurée (`BrakeFraction`), couloir lissé (historique), rythme de départ de la recherche 0.60 (à 0,85 les tours de départ sortent des limites de piste ou sont perdus : voir le diagnostic).

Capacité : accélération (à 0 m/s) 5.01 m/s², freinage (à 0 m/s) 14.24 m/s², G latéral de base 1.543, par V² -5.988E-006, vitesse max 77.6 m/s.

## 1. IA actuelle (ligne centrée, rythme 0,8, 1 tour d'échauffement, 3 tours lancés)

- IA actuelle, modèle du joueur :  s ; perdu au tour 1 (offline) ; tours hors limites 0 ; écart max à la ligne 0.00 m (2 s de calcul)
- IA actuelle, modèle des adversaires :  s ; perdu au tour 1 (offline) ; tours hors limites 0 ; écart max à la ligne 0.00 m (2 s de calcul)

## Diagnostic : où et pourquoi l'IA perd le contrôle

Relevés détaillés (vitesse, cible, écart, cap, braquage, saturation et dérive des pneus, charges, matériaux, couloir) : `dotnet run --project src/RacingGame.DevTools -c Release -- --ai-rhythm-diagnostic <fichier.md> --pace <p> --brake <f> [--blend <0..1>] [--pinches] [--probe-from <n> --probe-to <n>]`.

| Ligne | Couloir | Freinage | Rythme | Résultat |
|---|---|---|---|---|
| centrée | par défaut | 100 % | 0.80 | perdu au nœud 545 (offline) |
| centrée | par défaut | 90 % | 0.80 | perdu au nœud 1111 (offline) |
| centrée | par défaut | 85 % | 0.80 | perdu au nœud 1110 (spin) |
| centrée | par défaut | 85 % | 0.85 | perdu au nœud 1109 (spin) |
| optimiseur | Curbs, lissé | 85 % | 0.85 | perdu au nœud 1110 (spin) |
| optimiseur | Curbs, étranglements gardés | 100 % | 0.85 | perdu au nœud 538 (offline) |
| optimiseur | Curbs, étranglements gardés | 90 % | 0.85 | perdu au nœud 547 (offline) |
| optimiseur | Curbs, étranglements gardés | 85 % | 0.85 | tour de 141.8 s, écart max 1.82 m, hors limites 1 |

Causes mesurées (relevés de `--ai-rhythm-diagnostic`, Cup, ligne centrée, rythme 0,7 à 0,85, modèles du joueur et des adversaires, résultats identiques) :

1. **Freinage à 100 % de la capacité mesurée (nœuds 521-546 et 773-793, la perte du relais à 0,8 sans correction).** Le rythme ne réduit que la vitesse de virage du profil ; la décélération reste celle mesurée en ligne droite (14,2 m/s² à l'arrêt). Au freinage de 195 à 58 km/h avant l'épingle du nœud 546, les pneus avant sont saturés (saturation de la brosse 1,00) : Fx = -5,2 kN pour Fz = 5,6 kN, force latérale de -0,4 kN pour 2,6° de dérive. Le braquage ne produit plus de force : l'écart à la ligne passe de 0,1 à 1,4 m en 1,2 s (cap -4°), la roue avant gauche touche l'herbe au nœud 534, l'arrière décroche (dérive de 17 à 44°) et la voiture part en tête-à-queue à 62 km/h (t = 77,8 s, braquage de 4,6 rad au volant, en butée de vitesse). Même séquence aux nœuds 773-793 (dérive avant jusqu'à 13° de 187 à 102 km/h). À 90 % de la capacité le nœud 546 passe mais pas le 793 ; à 85 % les deux passent.
2. **Étranglement du couloir au nœud 1110 (mur des stands).** Une sonde de 0,4 m de rayon rencontre un obstacle à 1,55 m à gauche de l'axe, mais la limite du couloir est la moyenne mobile de 7 nœuds du balayage (`DrivableCorridor.Smooth`) : elle laisse le centre de la voiture à -0,90 m alors que la portée brute est de -0,05 m. L'IA suit sa ligne avec 0,5 à 0,9 m d'erreur vers l'extérieur de la longue courbe à droite des nœuds 1070-1108 (135 à 145 km/h, 0,8 g, sans compensation du sous-virage), et heurte le mur (139 à 27 km/h en 0,13 s). Avec `CorridorOptions.KeepPinches` la limite redevient celle de l'obstacle et la ligne de l'optimiseur boucle à 0,85 (tableau).
3. **Suivi de la ligne médiocre à 0,85.** Sur la ligne de l'optimiseur le centre de la voiture est à plus de 0,3 m de la ligne 65 % du temps, à plus de 1 m 20 % du temps (jusqu'à 2,5 m au nœud 84), et sort des limites de 1 m aux nœuds 198-200 et 403-405 : aucune ligne de l'optimiseur n'est valide à 0,6 ou 0,85, seule la ligne centrée l'est, une fois les vitesses apprises. Non corrigé ici.
4. **Ni la physique ni les données du circuit ne sont en cause** : le mur est à sa place, et les mêmes laps passent à 0,5 (206 s) ou avec les deux réglages ci-dessus. Corrections dans le module IA, toutes optionnelles (sans elles `AiDriver`, `SpeedProfile` et `DrivableCorridor` restent identiques au bit près) : `AiDriver(..., brakeFraction)`, `SpeedProfile.Compute/Fill(..., brakeFraction)`, `OptimalLapOptions.BrakeFraction`, `SpeedProfile.RobustBrakeFraction` = 0,85, `CorridorOptions.KeepPinches`.

## 2. Recherche (Learning, 30 itérations, sans plafond de temps, modèle des adversaires)

| Valide | Tour (s) | Tour régulier (s) | Itérations | Évaluations | Arrêt | Durée (s) | Rythme | Écart max à la ligne (m) |
|---|---|---|---|---|---|---|---|---|
| True | 149.834 | 0.000 | 17 | 31 | converged | 137 | 0.600 | 1.66 |

## 3. Pilote appris (1 tour d'échauffement, 10 tours lancés)

- Appris, modèle des adversaires : 149.834 ; 149.317 ; 149.207 ; 149.190 ; 149.199 ; 149.150 ; 149.175 ; 149.180 ; 149.216 ; 149.178 s ; sans perte ; tours hors limites 5 ; écart max à la ligne 1.66 m (37 s de calcul)
- Appris, modèle du joueur : 149.988 ; 149.428 ; 149.314 ; 149.342 ; 149.352 ; 149.341 ; 149.353 ; 149.310 ; 149.320 ; 149.362 s ; sans perte ; tours hors limites 0 ; écart max à la ligne 1.66 m (30 s de calcul)

## 4. Rythme multiplié par f (1 tour d'échauffement, 2 tours lancés, modèle des adversaires)

| f | Meilleur tour T(f) (s) | Perdu | r(f) = T(f)/T(1) |
|---|---|---|---|
| 0.90 | 160.461 | non | 1.0746 |
| 0.92 | 157.920 | non | 1.0576 |
| 0.94 | 155.566 | non | 1.0419 |
| 0.96 | 153.202 | non | 1.0260 |
| 0.98 | 151.236 | non | 1.0129 |
| 1.00 | 149.317 | non | 1.0000 |

Ajustement r(f) = 1 + S·(1 − f), moindres carrés : **S = 0.722**, écart maximal de l'ajustement 0.0029.

## 5. Coût du repli (sans cache)

- Capacité (`CalibrationEnvelope.MeasureEnvelope`) : 1.61 s.
- `LineOptimizer.Optimize` (1162 nœuds) : 7.12 s.
- Total du repli : 8.72 s (1162 décalages).

## 6. Pluie (pilote appris, 3 tours lancés, modèle des adversaires, pluie constante de 50 mm/h, mêmes pneus secs)

- Appris sous la pluie : 263.944 ; 264.063 ; 264.084 s ; sans perte ; tours hors limites 0 ; écart max à la ligne 0.83 m (249 s de calcul)

## 7. Exclusion de Sebring de `VerifyUpToDate`

`git log -S "sebringDirectory"` : introduite par le commit `1d90a295` (« fix perfs », 2026-12-09), sans motif écrit, dans le même commit qui retire de la suite les scénarios du tour optimal à Sebring (recherches de plusieurs minutes) : l'exclusion évite de rendre la suite dépendante de fichiers `sebring/*.optimal.json` non régénérés.
