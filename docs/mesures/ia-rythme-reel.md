# Rythme réel de l'IA contre la pole (chantier IA, branche `feature/ia-rythme-reel`)

Outil : `dotnet run --project src/RacingGame.DevTools -c Release -- --ai-pace-lab <fichier.md> [options]` (`AiPaceLabTool`). Tour de l'IA sur une ligne et des réglages donnés, ventilé par zone contre le tour quasi-statique (QSS) du pilote de référence `LapDriver` (`--lap`, `LAP_QSS_ONLY=1`) et contre le profil de vitesse de la ligne de l'IA. Modèle des adversaires (brosse à 10 éléments, 550 Hz), pneus à 20 °C avec couvertures à mi-fenêtre, 1 tour d'échauffement, 3 tours lancés, couloir `TrackLimits.Curbs` avec étranglements gardés (`--pinches`). Les sorties brutes sont sous `artifacts/ia-rythme-reel/` (hors suivi git).

## 1. Références et circuits

| Couple | Pole réelle | QSS (`LapDriver`) | IA actuelle (contenu) | Écart IA / pole |
|---|---|---|---|---|
| Porsche 992 GT3 Cup, Sebring | 121,667 s (qualification 2023) | 2:00.085 (1,54 g, 279 km/h) | 151,2 s (ligne apprise, 5 tours de validation : 151,13 à 151,69 s) | +24,3 % |
| IndyCar 2026 route, Long Beach | 66,192 s (pole Kirkwood 2025, Grand Prix de 3,167 km) | 1:08.018 (1,45 g + 2,44e-4 v², 300 km/h) | 86,14 s (rythme 0,85) | +30,1 % |
| IndyCar, Sebring | - | 1:45.372 | aucun tour valide | - |

- Le chiffre QSS de 1:08.018 de la tentative précédente est celui de **Long Beach** (le même outil donne 1:45.372 à Sebring avec la même enveloppe). Longueur du couloir de `long_beach` : 3 157 m (631 nœuds de 5 m) pour 3 167 m au Grand Prix officiel : le tracé correspond (écart 0,3 %). Sebring : 5 808 m (1 162 nœuds).
- Le QSS de référence reste **plus lent que la pole de l'IndyCar** (+2,7 %) et plus rapide que celle de la Cup (-1,3 %) : pour tenir « 1 % de la pole » à Long Beach, la voiture simulée devrait battre ce QSS de 1,7 %.
- Les lignes apprises du contenu : Cup/Sebring = rythme de départ 0,588 × coefficients par nœud (moyenne 1,254), soit **0,737 de la vitesse limite de virage en moyenne** ; IndyCar/Long Beach = **ligne centrée, coefficients à 1, rythme 0,85** : la recherche n'a rien trouvé de mieux que le tour régulier (`searchLapSeconds` = `regularLapSeconds` = 86,139 s).

## 2. Le QSS et le pilote existant

- Le QSS est le profil de vitesse de `LapDriver` : ligne de courbure minimale dans la largeur roulable (bord à 0 m, le centre de la voiture peut aller au bord), enveloppe mesurée sur le solveur (accélération et décélération par vitesse, adhérence latérale de base et par v²), ellipse de frottement, pente. L'IA du jeu utilise `SpeedProfile` (même formule) sur **sa** ligne, dans un couloir `Curbs` rétréci de la demi-largeur de la voiture (0,97 m Cup) : ce couloir et la ligne coûtent déjà du temps avant toute question de conduite.
- Il existe bien un pilote qui roule la physique près du QSS : `LapDriver.Calibrate`. Il a la même loi de conduite que `AiDriver` (anticipation de courbure, cap, écart latéral, amortissement du lacet) plus une garde de dérive avant lue dans la télémétrie du solveur, et il apprend un coefficient de vitesse par nœud. Il sert à calibrer la voiture, pas à rouler en course (hors du module IA, lit des données internes du solveur). **Mesure** (`--lap`, 300 essais d'apprentissage chacun, journaux `artifacts/ia-rythme-reel/lapdriver-*.log`) : `LapDriver` ne boucle **aucun** tour réel, ni à Sebring avec la Cup (sortie à 4 649 m) ni à Long Beach avec l'IndyCar (sortie à 1 821 m). Il n'existe donc aucun pilote qui roule la physique près du QSS ; le QSS n'est atteint par aucun pilote.
- Écart de la ligne seule (QSS de la ligne de l'IA à rythme 1 contre QSS de référence) :

| Couple | QSS référence | ligne centrée (couloir Curbs) | ligne de l'optimiseur (Curbs) | ligne de référence recopiée dans le couloir Curbs |
|---|---|---|---|---|
| Cup, Sebring | 120,09 s | 125,19 s (+4,2 %) | - | 136,66 s (le couloir rétréci la déforme) |
| IndyCar, Long Beach | 68,02 s | 74,29 s (+9,2 %) | 72,28 s (+6,3 %) | 77,05 s |

## 3. Ventilation de l'écart de l'IA actuelle (ligne apprise du contenu)

Cup, Sebring (151,69 s au premier tour lancé) : **+31,6 s contre le QSS de référence, dont 26,5 s contre le QSS de sa propre ligne** (profil à rythme 1). Les dix virages perdent 2,0 à 3,8 s chacun, uniformément :

- vitesse minimale en courbe : **74 à 76 % du profil** (104 contre 142 km/h au virage 1, 57 contre 76 km/h à l'épingle 4) ; a_y de 1,0 à 1,3 g contre 1,54 g disponible ;
- freinage : l'IA freine à 1,0-1,7 g (la capacité mesurée est de 1,2 à 1,5 g) ; ses points de freinage ne sont pas en retard (zones de 65 à 280 m comme le QSS), c'est la vitesse d'arrivée qui est basse ;
- sortie : vitesse 60 m après le sommet 80 à 90 % du QSS, gaz moyen de 0,2 à 0,76.

IndyCar, Long Beach, ligne centrée à 0,85 (86,14 s) : **+18,1 s contre le QSS de référence, +11,9 s contre le QSS de sa ligne**. Les huit zones perdent 0,8 à 2,8 s ; vitesse mini à 84 % du QSS partout (le rythme multiplie la limite de virage), vitesse de sortie à 76-90 %.

Cause principale commune : le rythme. L'IA n'est jamais menée à la limite de la voiture parce que **le pilote ne tient pas sa ligne au-delà de 0,75-0,85 du rythme** (sections 4 et 5) ; la recherche hors ligne ne peut donc pas monter les coefficients.

## 4. Expériences (ligne centrée sauf mention, rythme p, freinage b, modèle des adversaires, couloir `Curbs` avec étranglements)

Résultat : tours chronométrés (s) ou « perdu au nœud n » (sortie de ligne de plus de 4 m ou tête-à-queue ; nœuds de 5 m).

### 4.1 Pilote historique (sans option) : le plafond est la tenue de ligne

| Couple | p / b | Résultat |
|---|---|---|
| Cup | 0,85 / 0,85 | perdu au nœud 1109 (tête-à-queue, mur des stands) |
| Cup | 0,95 / 0,85 | perdu au nœud 848 |
| Cup | 1,0 / 0,85 ; 1,0 / 1,0 | perdu au nœud 794 ; perdu au nœud 544 |
| IndyCar | 0,85 / 0,85 | 86,14 ; 86,34 ; 86,42 (le tour du contenu) |
| IndyCar | 0,95 / 0,85 | perdu au nœud 182 (épingle 2, 895 m) |
| IndyCar | 1,0 / 1,0 | tours de 177 à 226 s (pertes et reprises) |

(b) Le rythme 1,0 avec freinage 0,85 puis 1,0 est donc impossible pour le pilote historique ; le freinage à 1,0 le perd encore plus tôt (pneus avant saturés en freinant, voir le plan 141). (a) La vitesse cible du QSS sur la ligne de `LapDriver` (rythme 1, freinage 1, bord 0 m) est perdue partout : Cup au nœud 183 (couloir libre : 395), IndyCar au nœud 130-146, avec ou sans les options du § 4.3.

Tenue de ligne du pilote historique sur l'IndyCar à 0,95 : le centre de la voiture est à plus de 0,3 m de la ligne 59 % du temps et à plus de 1 m 19 % du temps ; sur un grand virage à 245 km/h (nœuds 10-16) il garde 1,2 m d'écart constant.

### 4.2 Cause mesurée : le pilote ne compense pas le sous-virage

`AiDriver` braque `atan(L·κ)` plus un terme de cap et un amortissement du lacet : il n'a aucun terme pour le braquage supplémentaire que la voiture demande quand elle charge ses pneus avant (gradient de sous-virage). La voiture reste à 1 à 2 m de l'extérieur de la ligne dans tout virage rapide, et les corrections tardives la lancent au-delà du pic des pneus. Option `AiDriverTuning.UndersteerRadPerMps2` (braquage supplémentaire = k · v² · κ) :

| Couple | p | k (rad par m/s²) | Tours |
|---|---|---|---|
| Cup | 0,85 | 0,004 | 139,14 ; 138,54 ; 138,48 (contre perdu) |
| Cup | 0,95 | 0,003 à 0,008 | 132,6 à 134,1 sur 3 tours, sans perte pour 0,003 ; 0,005 ; 0,006 ; 0,008 (perdu pour 0,010 et 0,013) |
| Cup | 1,0 | 0,005 | 132,70 ; 133,16 ; 133,18 (contre perdu au nœud 794) |
| IndyCar | 0,85 | 0,002 | 85,99 ; 86,06 ; 86,08 |
| IndyCar | 0,85 / 0,95 | 0,004 ; 0,006 ; 0,008 | perdu au nœud 25-27, ou 88-90 s : instable, la valeur dépend de la voiture et de la vitesse |

Le gradient dépend de la voiture (la Cup et l'IndyCar n'ont pas le même, l'appui de l'IndyCar le fait varier avec la vitesse) : l'estimation en ligne `UndersteerLearnSeconds` (braquage observé moins l'angle cinématique, par accélération latérale, constante de temps 2 s) donne un résultat du même ordre sans réglage par voiture.

### 4.3 Autres pistes du diagnostic (Cup ; lignes « historique » : pilote sans k à p = 0,85 ou 0,95 ; lignes « k » : avec k = 0,005 à p = 1,0, b = 0,85)

| Option | Réglage | Résultat |
|---|---|---|
| sous-virage seul (k) | k = 0,005 | 132,70 ; 133,16 ; 133,18 s |
| intégrale de l'écart latéral (historique) | gain 0,3 | perdu au nœud 79 (instable) |
| gain de cap / amortissement du lacet / anticipation (historique) | 0,4 ; 0,1 et 0,4 ; 0,2 s | perdu (nœuds 401-402, 848-850, 1110-1111) |
| garde de dérive avant, avec ou sans lever le pied au sous-virage (historique) | 0,5° ; 0,5/s | pas de gain : perdu en 848-850 et 1109-1110, un tour de 145,66 s à p = 0,95 |
| freinage dégressif en entrée (trail braking, `TrailBraking`), k | exposant 1 | 132,82 ; 132,81 ; 132,71 s : neutre (+0,1 s) |
| couple régulé par le patinage (régime moteur contre vitesse des roues), `WheelspinTolerance`, k + garde arrière | 0,06 ; 0,12 ; 0,2 | 0,2 gagne 0,2 s (133,24 contre 133,46) ; 0,12 perdu |
| garde de dérapage arrière estimé (`RearSlipLimitDegrees`) | 2° avec gain 30 | 131,6 à 132,0 s sur 3 tours (le meilleur, sans l'ellipse) |
| retrait de l'ellipse de frottement sur les gaz, k | `ThrottleEllipse = false` | perdu au nœud 402 seul ; tenu avec la garde de dérapage arrière |
| retrait de la coupure des gaz sur erreur de lacet, k | `YawThrottleCut = 1` | perdu (nœuds 207-230) |

### 4.4 Ligne (c) : centrée contre optimiseur et ligne de référence, pilote avec sous-virage, p = 1,0, b = 0,85

| Ligne | QSS de la ligne (s) Cup / IndyCar | Cup | IndyCar |
|---|---|---|---|
| centrée | 125,19 / 74,29 | 132,87 ; 132,79 ; 133,00 | 82,14 ; 82,84 ; 82,80 |
| optimiseur × 0,3 | 124,42 / 73,67 | 132,51 ; 132,65 puis perdu (nœud 233) | perdu (tête-à-queue, nœud 508) |
| optimiseur × 0,6 | 123,80 / 73,12 | perdu (nœud 233) | perdu (nœud 509) |
| optimiseur × 1,0 | 123,18 / 72,44 | perdu (nœud 848) | perdu (nœud 180) |
| optimiseur × 1,0, marge 0 m | 122,88 / 72,16 | perdu (nœud 187) | perdu (nœud 173) |
| ligne de `LapDriver`, marge 0 m, b = 1,0 | 125,76 / 78,54 | perdu (nœud 99) | perdu (nœud 146) |

Une ligne plus rapide au QSS (2 à 3 %) ne se roule pas : le pilote la perd à des endroits fixes (vibreurs près de la ligne, épingles). La ligne de `LapDriver` recopiée dans le couloir de 14 m par côté est déformée par le rétrécissement du couloir et le profil de l'IA la juge plus lente que la ligne centrée (125,76 contre 125,19). La marge de bord (0,3 m ou 0 m) ne change rien à la ligne centrée.

### 4.5 Apprentissage par nœud avec le pilote réglé

`OptimalLapSearch` avec `OptimalLapOptions.Tuning` (départ à p = 1,0, ligne centrée, limites `Free`, 25 itérations, 10 itérations utiles) : Cup 132,04 → 131,34 s sur le tour de recherche (échelle moyenne 1,032) puis 131,34 ; 131,59 ; 131,55 et perte au nœud 100 au tour 4. IndyCar : le tour régulier n'est pas valide (limites ou pertes), la recherche s'arrête sans gain. L'apprentissage par nœud n'apporte donc que 0,5 % une fois le pilote corrigé : la perte est dans la conduite, plus dans les coefficients.

## 5. Prototype : pilote avec sous-virage et garde de dérapage arrière

Options facultatives (`AiDriver.Tuning = new AiDriverTuning { ... }`, `OptimalLapOptions.Tuning` ; sans elles le pilote est identique au bit : le tour de la ligne apprise donne 151,69 ; 151,21 ; 151,15 s à Sebring et 86,14 ; 86,34 ; 86,42 s à Long Beach avant et après le changement). Ligne centrée, b = 0,85, 10 tours lancés après 1 tour d'échauffement, modèle des adversaires.

| Couple | Réglage | Tours (s) | Pertes | Hors limites `Curbs` | Écart à la pole | Écart au QSS de référence | Contre le niveau 100 actuel |
|---|---|---|---|---|---|---|---|
| Cup, Sebring | p = 0,95, k = 0,005 | 133,70 ; 133,15 ; 133,04 ; 133,02 ; 133,01 ; 132,99 ; 132,96 ; 132,95 ; 132,93 ; 132,90 (moyenne 133,07) | aucune | 10 tours sur 10 | **+9,4 %** | +10,8 % | -12,0 % (151,2 s) |
| Cup, Sebring | p = 0,95, k = 0,005, `RearSlipLimitDegrees` 2°, gain 30 | 134,71 puis 134,39 à 134,13 (moyenne 134,2) | aucune | **0 tour sur 10** (tour valide pour la règle `Curbs`) | +10,3 % | +11,7 % | -11,2 % |
| Cup, Sebring | p = 1,0, k = 0,005, garde arrière 2°/30, sans ellipse, `WheelspinTolerance` 0,2 | 131,80 ; 131,62 ; 131,74 | perdu au nœud 93 au tour 4 | 3 sur 3 | +8,3 % | +9,7 % | -12,9 % mais non tenu |
| IndyCar, Long Beach | p = 1,0, b = 0,85, `UndersteerLearnSeconds` 2 s (départ k = 0,004), garde arrière 3°/30, sans ellipse, `WheelspinTolerance` 0,2 | 82,14 ; 82,84 ; 82,80 ; 82,89 ; 82,68 ; 82,88 ; 82,79 ; 82,85 ; 83,11 ; 83,23 (moyenne 82,82) | aucune | 10 sur 10 | **+25,1 %** | +21,8 % | -3,9 % (86,14 s) |

Lecture des écarts restants (Cup, 133 s ; référence QSS 120,09 s ; pole 121,67 s) :

- ligne (couloir `Curbs`, ligne centrée, rythme 1) : 125,19 - 120,09 = **5,1 s (4,2 %)** ; 1,6 s de plus à gagner avec la ligne de l'optimiseur, qui n'est pas encore roulable (§ 4.4) ;
- conduite : 133,0 - 125,2 = **7,8 s (6,3 %)**, dont la sortie de virage (vitesse 60 m après le sommet à 80 - 90 % du QSS, gaz moyen de 0,4 à 0,5 : le pilote ne peut pas ouvrir les gaz en sortie sans que l'arrière parte) et le freinage à 0,85 de la capacité (0,85 s) ;
- le QSS lui-même est 1,3 % plus rapide que la pole de la Cup (la voiture simulée est un peu trop rapide ou la pole d'un pilote qui n'est pas à la limite), mais 2,7 % plus lent que celle de l'IndyCar.

IndyCar (82,8 s ; QSS 68,02 s ; pole 66,19 s) : ligne centrée 6,3 s au-dessus du QSS (9,2 %) ; la conduite perd 8,5 s sur le QSS de sa ligne (74,29 s, 11 %), presque toute à la sortie des virages lents et aux épingles. Les zones perdent chacune 0,5 à 1,4 s, sauf l'épingle 2 (895 m) : +2,8 s. Le tour de l'IndyCar contient à chaque tour un choc de 25 g au nœud 181-183 (sortie de l'épingle 2 : la voiture arrive 7 km/h trop vite, passe à 38 km/h au lieu de 63 km/h contre le mur extérieur) ; le tour tient quand même, il perd 3 s.

## 6. Recommandation, dans l'ordre (niveau 100 à 1 % de la pole)

1. **Intégrer le braquage de sous-virage appris en ligne et la garde de dérapage arrière dans `AiDriver` par défaut** (au lieu d'options), puis ré-apprendre les lignes du contenu avec le pilote réglé. Gain mesuré : -12 % (Cup) et -4 % (IndyCar). À faire avec des essais de non-régression sur tous les couples et un contrôle de cadence (le calcul ajoute un produit par pas).
2. **Rendre le pilote robuste aux vibreurs et aux épingles** avant d'ouvrir le rythme : les pertes restantes sont à des nœuds fixes (Cup 92-100, 233, 249, 848 ; IndyCar 172-183, 506-545), et le choc à l'épingle 2 de Long Beach est répété à chaque tour. Pistes : écarter la ligne des vibreurs (marge de ligne près des matériaux `Curb`, surtout sur les épingles), un freinage dégressif réel à l'entrée des épingles (mesuré neutre sur la Cup, à tester sur l'IndyCar), une consigne de vitesse réduite quand l'écart à la ligne dépasse 1 m (levée au sous-virage, mesurée sans gain seule).
3. **Ouvrir les gaz en sortie par une régulation de patinage fondée sur ce que le pilote observe** : le régime moteur contre la vitesse des roues (`WheelspinTolerance`, gain 0,2 s seulement) ne suffit pas. Il faut le glissement mesuré des roues motrices dans `DriverObservation` (contrat de frontière à étendre, avec les mêmes aides que la voiture réelle) pour un couple régulé en sortie ; c'est la plus grande part des 6 à 8 % de conduite qui restent (gaz de 0,4 à 0,5 en sortie).
4. **Passer à la ligne de l'optimiseur** (1,6 à 2,5 % de QSS) une fois le suivi de ligne robuste (point 2) ; et élargir le couloir de l'IA (marge de bord 0 à 0,3 m au lieu de la demi-largeur de voiture) pour les courses, où la règle de limites de piste du chrono n'a pas lieu d'être ; ligne centrée dans un couloir de 14 m : 4 à 9 % de QSS d'écart avec la ligne de référence.
5. **Ne plus passer par des coefficients par nœud pour monter le rythme** : avec le pilote réglé, 25 itérations apportent 0,5 % (§ 4.5). Garder la recherche pour valider une ligne (tour valide) et caler `LapTimeSensitivity` (0,722 mesuré avec l'ancien pilote) sur le nouveau pilote : la relation niveau - temps au tour doit être remesurée après le point 1.
6. **Resserrer le QSS de référence de l'IndyCar** : à Long Beach il est 2,7 % plus lent que la pole. Pour tenir 1 % de la pole il faudrait que la voiture simulée batte son QSS de 1,7 %, ce qui indique soit un défaut de l'enveloppe mesurée (adhérence latérale, appui, freinage), soit une ligne QSS de moindre qualité que celle de la pole réelle ; à vérifier avec un journal enregistré (référence rF2 de l'utilisateur) avant d'ajuster le pilote.

Estimation (non mesurée) : les points 1 à 4 amènent la Cup à environ 4 % de la pole (133 s -> 127 s environ) et l'IndyCar à 12 % ; la dernière marge demande la régulation de patinage en sortie et la vérification du QSS (points 3 et 6).

## 7. Fichiers

- `src/RacingGame.AI/AiDriverTuning.cs`, `AiDriver.Tuning.cs`, `AiDriver.cs` (propriétés `Tuning`, `ThrottleCommand`, `BrakeCommand`, `UndersteerFactor`, `SlipGuardActive`, `FrontSlipRad`), `OptimalLapSearch.cs` (`OptimalLapOptions.Tuning`).
- `src/RacingGame.DevTools/AiPaceLabTool.cs`, `Program.cs` (`--ai-pace-lab`), `src/RacingGame.Harness/LapDriver.cs` (`LineOffsets`, `NodeSpacing`).
- Sorties brutes : `artifacts/ia-rythme-reel/` (journaux `batch*.log`, `tune-*.log`, `out/*.md|csv`, hors suivi git).
