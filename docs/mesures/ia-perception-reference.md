# Perception (plan 142) : référence sans perception

Sebring, `porsche_992_gt3_cup`, sec, 1 000 Hz, niveau 80, 16 IA sans `Tactics` et le joueur. Produit par `--ai-race-report --reference`.

## 1. `T_seul`

125.208 s (4 relais seuls).

## 2 et 4. Premier virage, graines 1 à 4

| Graine | W (s) | Épisodes dans W | Immobilisées | Pertes |
|---|---|---|---|---|
| 1 | 17.299 | 1 | 0 | 7 |
| 2 | 17.249 | 1 | 0 | 12 |
| 3 | 17.299 | 1 | 0 | 11 |
| 4 | 17.249 | 1 | 0 | 5 |

## 3. Courses de 5 tours

| Graine | Durée réelle (min) | `ContactEpisodes` | dont avec le joueur | `Losses` | `Stopped` | Arrivées | `LapMedian` (s) | `LapMedian` / `T_seul` |
|---|---|---|---|---|---|---|---|---|
| 1 | 24.102 | 67 | 3 | 16 | 11 | 14/17 | 125.575 | 1.003 |
| 2 | 22.873 | 52 | 2 | 17 | 15 | 14/17 | 125.8 | 1.005 |

Épisodes de la graine 1, secondes après le vert : 1.739 ; 22.689 ; 35.796 ; 36.701 ; 46.679 ; 56.159 ; 58.301 ; 59.9 ; 62.401 ; 65.01 ; 66.432 ; 73.735 ; 77.398 ; 78.286 ; 80.708 ; 86.318 ; 88.023 ; 94.286 ; 95.408 ; 97.11 ; 102.94 ; 103.821 ; 107.493 ; 109.367 ; 115.309 ; 120.926 ; 129.924 ; 132.107 ; 133.608 ; 134.712 ; 135.906 ; 140.539 ; 144.373 ; 149.755 ; 151.977 ; 153.563 ; 159.399 ; 160.457 ; 164.36 ; 167.609 ; 170.954 ; 175.808 ; 184.055 ; 187.817 ; 192.299 ; 193.35 ; 202.353 ; 205.249 ; 207.986 ; 214.892 ; 255.764 ; 271.913 ; 281.333 ; 288.693 ; 304.531 ; 310.412 ; 312.784 ; 314.053 ; 315.031 ; 316.431 ; 319.174 ; 319.723 ; 321.991 ; 323.271 ; 330.458 ; 338.919 ; 344.225.

Épisodes de la graine 2, secondes après le vert : 1.739 ; 449.371 ; 464.657 ; 468.393 ; 510.326 ; 514.003 ; 546.967 ; 552.404 ; 560.55 ; 574.948 ; 578.579 ; 586.329 ; 707.322 ; 732.751 ; 734.031 ; 737.531 ; 738.722 ; 896.782 ; 953.347 ; 954.223 ; 955.266 ; 957.222 ; 960.963 ; 962.506 ; 967.965 ; 968.68 ; 969.43 ; 976.966 ; 985.097 ; 987.037 ; 1003.936 ; 1007.964 ; 1017.063 ; 1149.541 ; 1154.609 ; 1157.753 ; 1159.307 ; 1167.622 ; 1184.229 ; 1190.286 ; 1197.549 ; 1198.383 ; 1203.211 ; 1205.025 ; 1207.525 ; 1212.763 ; 1214.829 ; 1216.923 ; 1221.225 ; 1231.154 ; 1236.622 ; 1240.679.

## 5. `PoseFingerprint` (ovale, 8 IA et le joueur, 1 tour, graine 1)

`1162251C4AE36B192B7D4C20B8D3D882B2F6F6D44854563DC46F37C2ADE78940` ; arrivées 5/9, épisodes 29, pertes 5.

## Formules du § 3 appliquées à cette mesure

`R5` = 67, `Rv` = 1, `Rl` = 17 : `C_max` = 4, `V_max` = 1, `L_max` = 1.
Avertissement : IA : pas de ligne apprise à jour pour porsche_992_gt3_cup sur oval (absente) ; ligne de repli, rythme réduit. Régénérer : dotnet run --project src/RacingGame.DevTools -c Release -- --ai-lines --stage oval --vehicle porsche_992_gt3_cup
Avertissement : IA : pas de bloc limit à jour pour porsche_992_gt3_cup sur oval (contenu : absent) ; ligne optimisée calculée sur place (quelques secondes), rythme réduit. Régénérer : dotnet run --project src/RacingGame.DevTools -c Release -- --ai-limit --stage oval --vehicle porsche_992_gt3_cup

## 6. Coût des dispositions « course » (`AdversairesScenarios.CircuitLoad`)

31 adversaires sans `Tactics` ni ligne du contenu, sous la pluie, course de 3 tours après le départ, machine au repos (`-Palier bench -Only RealtimeAdversaire` : 27 tests réussis ; lignes relevées en relançant les dispositions « course » avec `--output Detailed`).

| Fréquence | µs par lot | Part du budget | Octets sur 2 000 lots |
|---|---|---|---|
| 1 000 Hz | 666,8 | 66,7 % | 0 |
| 2 000 Hz | 896,9 | 89,7 % | 0 |

## C3 : humain parmi 8 IA, sans et avec 100 ms de latence (24 décembre 2026)

`-Palier reference -Only HumainCentMs` : `NetworkRig`, Sebring, 1 000 Hz, 90 s, graine 1, humain à 0,7 de la ligne. La mesure est `CarContactCount` du client de l'humain (contacts résolus, et non épisodes).

| IA | 0 ms | 100 ms |
|---|---|---|
| sans perception (référence) | 309 | 156 |
| avec perception | 0 | 0 |

## Comparaison avec les seuils du § 3 (inchangés)

Les seuils déjà fixés ne sont pas issus de cette référence : leurs « mesuré : 0 » viennent de courses avec perception. Ils sont plus stricts que les formules appliquées ici et restent en l'état.

| Seuil | Fixé au § 3 | Selon cette référence |
|---|---|---|
| `C_max` | 1 | 4 |
| `V_max` | 0 | 1 |
| `L_max` | 0 | 1 |
| `W` | 26,4 à 28,1 s | 17,25 à 17,30 s (sans perception) |
| `T_seul` | 124,78 s | 125,21 s (physique révision 22, pilote révision 6) |

- Les deux courses de 5 tours durent moins de 25 min réelles : `C1` reste sur 5 tours.
- Aucune des deux ne se termine (14 arrivées sur 17) : les tours médians ne portent que sur les tours bouclés.
- L'empreinte de C5 en constante dans `IaCourseTests` (`BBEA2438…`) ne correspond plus à la mesure du § 5 (`1162251C…`, 5 arrivées sur 9) : constante non modifiée.

## C1 : où le temps est perdu (24 décembre 2026, avec perception)

Graine 1, `T_seul` 124,91 s, 16 tours seuls de 124,14 à 125,43 s : les voitures ne sont pas en cause.

- Le « joueur » (pilote historique) tourne en 145 à 146 s, les IA (pilote à la limite) en 125 s. Derrière lui, les IA roulent en train à 143 s.
- Sur 3 tours, le mode `Follow` avec plafond actif représente environ 80 % du temps perdu (316 s sur 397). Les dépassements n'aboutissent presque que dans la longue ligne droite, 3 à 4 voitures par tour au mieux.
- Réglages aux bornes du prompt 06, à 450 s après le vert :

| Réglage | Voitures ayant doublé le joueur | Épisodes de contact | Pertes |
|---|---|---|---|
| actuel | 7/16 | 0 | 0 |
| `BrakeShare` 0,8 | 8/16 | 2 | 1 |
| `HeadwayAt*` 0,35 et 0,2, `StandstillGapMeters` 2 | 11/16 | 4 | 3 |
| les deux, et `SideMarginMeters` 0,2 | 11/16 | 4 | 1 |

- Contre-essai sur 5 tours, joueur mené par le pilote à la limite (modification temporaire, non commitée) : 0 contact, 0 perte, tour médian 127,5 s, soit 1,021 × `T_seul`.
