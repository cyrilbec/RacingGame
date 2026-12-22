# IndyCar simulée : enveloppe mesurée et rythme de la pole (Long Beach)

Étude du 2026-12-22, branche `feature/indycar-enveloppe`. Aucune physique ni aucun manifeste modifié. Question : `indycar_2026_road` peut-elle tenir le rythme de la pole réelle de Long Beach (66,192 s, Kirkwood, 2025, 3,167 km), sinon quelle grandeur est en cause ?

Outil de diagnostic ajouté : `dotnet run --project src/RacingGame.DevTools -c Release -- --envelope-study probe|hold|ramp|audit|brake|qss|sens [--tires cold|hot] [--compound alternate] [--fuel kg] [--margin m] [--clearance m] [--pedals full|mod]` (`src/RacingGame.DevTools/EnvelopeStudyTool.cs`). Deux paramètres optionnels, défauts inchangés, ont été ajoutés : `LapDriver(…, edgeMarginMeters = 0, wallClearanceMeters = 0.4)` et `MeasureEnvelope(…, modulatePedals = false)`. Sorties brutes : `artifacts/indycar-enveloppe/` (non versionné).

Étiquettes : **[réel]** donnée publique, **[rF2]** référence de simulation (journal enregistré par l'utilisateur, jamais une mesure réelle), **[jeu]** mesure du jeu.

## Réponse courte

1. Le tour de 68,018 s n'est pas celui de la voiture qualifiée : il combine le composé primaire, des pneus à 20 °C au départ de la sonde, un demi-plein (27,7 kg de carburant) et une ligne qui s'approche des murs à 0,4 m du centre de la voiture (demi-largeur de la voiture : 1,02 m).
2. Avec la configuration de qualification (gomme alternative, pneus chauds, carburant 10 kg, centre de la voiture à 1,05 m des murs), le QSS vaut **66,81 s** (+0,9 % sur la pole). Avec 1 m de plus gardé au bord : **67,60 s** (+2,1 %). La ligne la plus libre (0,4 m des murs, impossible physiquement) donne 66,13 s.
3. L'enveloppe mesurée est bien la limite de la voiture, pas celle de la sonde (essai de rampe de braquage et régimes établis concordent à ±4 %). Le biais de la sonde est ailleurs : pneus froids, composé primaire, carburant, freinage pédale à fond.
4. Verdict : la voiture ne peut pas atteindre 66,2 s avec marge ; elle approche 66,8 s au mieux du QSS, ce qui laisse un pilote (IA) à 100 % de la limite pour tenir la pole. Un objectif réaliste est 67,5 à 68 s (+2 à +3 %).

## 1. La mesure elle-même

`CalibrationEnvelope.MeasureEnvelope(specs)` (`src/RacingGame.Harness/CalibrationEnvelope.cs`) :

| Élément | Valeur dans la mesure utilisée par `--lap` et `CalibrationQss` |
|---|---|
| Composé | `slick` (primaire), pas l'alternatif |
| Pneus au départ | air 20 °C, sans couverture : bande à 20 °C, fenêtre 65-100 °C, plancher à froid 0,90 ; la gomme chauffe pendant la rampe |
| Pression | nominale du modèle (1,65 bar), thermique à trois nœuds |
| Carburant / masse | demi-plein 27,66 kg, 921,2 kg avec pilote de 80 kg |
| Aéro | carte à 45/65 mm de garde au sol, aucun réglage cockpit |
| Pas | 400 Hz (`Dt = 1/400`) |
| Accélération | gaz à fond, sans antipatinage, passages à 97 % du régime limite |
| Freinage | depuis la vitesse maximale moins 1 m/s, pédale à fond, sans ABS, point mort |
| Latéral | `Circle` à R = 40 m (départ 17 m/s) et R = 160 m (départ 38 m/s), rampe de 0,25 m/s², pic de v²/R tenu à 3 % du rayon, arrêt si l'écart dépasse max(3 m, 6 % R) ; ajustement `g = base + k·v²` sur ces deux points |

Les deux points donnent 1,60 g à 25,3 m/s (R 40) et 2,35 g à 60,8 m/s (R 160) ; au-delà de 61 m/s (219 km/h) l'enveloppe est extrapolée en v² (3,0 g à 300 km/h).

### Est-ce la limite de la voiture ?

Pneus chauds (couverture au milieu de la fenêtre), régime établi 10 s par bissection, comparé à l'enveloppe et à une rampe de braquage en boucle ouverte à vitesse tenue (0,35 °/s aux roues) [jeu] :

| km/h | enveloppe chaude (g) | rampe, pic (g) | régime établi (g, rayon) |
|---|---|---|---|
| 60 | 1,60 | 1,54 | 1,58 (R 25 m, 71 km/h) |
| 100 | 1,71 | 1,70 | 1,62 (R 40 m, 91 km/h) |
| 130 | 1,81 | 1,84 | 1,74 (R 60 m, 116 km/h) |
| 160 | 1,95 | 2,00 | 1,90 (R 90 m, 148 km/h) |
| 200 | 2,19 | 2,26 | 2,14 (R 130 m, 189 km/h) |
| 250 | 2,55 | 2,66 | 2,78 (R 200 m, 266 km/h) |

L'enveloppe latérale décrit donc la voiture à ±4 %. Elle ne sous-estime pas par artefact de pilotage.

Biais réels de la sonde :

- **Pneus froids** : lat. à 100 km/h 1,63 g (froid) contre 1,71 g (chaud) ; tour QSS 68,70 contre 68,11 s (ligne à 1,05 m des murs).
- **Composé** : l'alternatif est +5 % en latéral ; tour 68,11 → 67,07 s.
- **Carburant** : 10 kg au lieu de 27,7 kg : 67,07 → 66,81 s.
- **Freinage pédale à fond sans ABS** : à 100 km/h les roues avant sont bloquées (κ ≈ -0,75) et la décélération vaut 1,59 g ; la meilleure pédale constante (0,4 à 0,6) donne 1,65 à 1,72 g, à 140 km/h 2,0 à 2,15 g contre 1,89 g, à 180 km/h 2,55 g contre 2,32 g, à 220 km/h 3,18 g contre 3,11 g. Sous-estimation de 3 à 10 % entre 100 et 180 km/h ; effet QSS : -0,17 s pour +7 %, -0,34 s pour +15 %. La répartition avant (+/- 5 points) ne change pas ce plafond. L'essai à pédale « dosée » du banc (`modulatePedals`) donne pire (1,21 g à 40 km/h) : son régulateur de glissement n'est pas un pilote, il ne sert pas de borne haute.
- **Accélération** : identique en dosé (0,73 g à 40 km/h, 1,2 g à 100 km/h) : limitée par la boîte et le moteur, pas par la sonde.

Écart entre enveloppe à froid et à chaud : +0,6 s de tour. À R 160 le banc surchauffe les pneus (bande extérieure 145 à 190 °C en 10 s), ce qui tire la pente en v² vers le bas : à 266 km/h on tient 2,78 g contre 2,69 g prévus.

## 2. QSS à Long Beach

Couloir : 631 nœuds de 5 m, longueur 3 155 m (officiel 3 167 m, -0,4 %). Largeur moyenne 14,0 m avec la sphère de 0,4 m devant les murs, 12,8 m avec 1,05 m ; la largeur des murs est limitante partout (réduction de 0,6 m par côté sur 100 % des nœuds). La ligne par défaut est donc à 0,4 m des murs (centre de la voiture), soit 0,62 m de moins que la demi-largeur : la voiture toucherait le mur.

| Configuration (carburant, pneus, composé) | marge bord | dégagement murs | Tour QSS (s) |
|---|---|---|---|
| 27,7 kg, froids, primaire (défaut du jeu) | 0 | 0,40 m | 68,018 |
| idem | 0 | 1,05 m | 68,704 |
| 27,7 kg, chauds, primaire | 0 | 0,40 | 67,411 |
| idem | 0 | 1,05 | 68,106 |
| idem | 0,6 m | 0,40 | 68,052 |
| idem | 1,0 m | 1,05 | 68,945 |
| 27,7 kg, chauds, alternatif | 0 | 0,40 | 66,386 |
| idem | 0 | 1,05 | 67,067 |
| **10 kg, chauds, alternatif** | 0 | 0,40 | 66,132 |
| **idem** | **0** | **1,05** | **66,810** |
| idem | 1,0 | 1,05 | 67,599 |
| idem | 2,0 | 1,05 | 68,545 |
| idem | 3,0 | 1,05 | 69,635 |

Le tour à 1,05 m des murs coûte +0,7 s ; 1 m de marge au bord en coûte encore +0,8.

Détail par virage, configuration « 10 kg, chauds, alternatif, 1,05 m des murs, marge 1 m » (67,565 s). Stations de la ligne QSS, minima locaux de vitesse ; vitesse du tour 5 du journal rF2 (70,72 s) recalée par corrélation (0,99) à titre de comparaison [rF2] :

| Virage | Station (m) | v QSS (km/h) | v rF2 (km/h) | Rayon mini (m) | g latéral | Décalage / bornes (m) |
|---|---|---|---|---|---|---|
| 1 | 725 | 114,9 | 107,5 | 56 | 1,85 | -4,3 / [-4,3 ; 10,8] |
| 2 | 880 | 104,7 | 78,5 | 48 | 1,81 | 7,7 / [-6,2 ; 10,9] |
| 3 | 1036 | 114,3 | 113,6 | 56 | 1,85 | 4,4 / [-5,3 ; 4,7] |
| 4 | 1161 | 121,7 | 119,3 | 62 | 1,88 | 5,7 / [-0,8 ; 6,4] |
| 5 | 1591 | 104,2 | 110,0 | 47 | 1,81 | -2,5 / [-2,6 ; 11,0] |
| 6 | 1906 | 108,1 | 105,8 | 51 | 1,82 | 3,9 / [-6,7 ; 4,3] |
| 7 | 2516 | 111,5 | 118,9 | 53 | 1,83 | 5,3 / [-9,5 ; 5,5] |
| 8 | 2686 | 107,3 | 109,0 | 50 | 1,82 | -3,6 / [-5,7 ; 7,4] |
| 9 (épingle) | 2786 | 54,5 | 47,3 | 14 | 1,67 | -7,6 / [-7,6 ; 4,6] |

Les numéros sont l'ordre des minima de la ligne QSS, pas ceux du circuit réel. Temps par tronçon (QSS / rF2) : 4,05 / 4,57 ; 4,12 / 5,24 ; 3,46 / 3,45 ; 9,18 / 9,63 ; 7,86 / 7,99 ; 11,54 / 11,73 ; 4,81 / 4,82 ; 3,74 / 4,19 ; 18,80 / 19,35 s. Le pilote du journal est à moins de 6 % de la ligne QSS presque partout ; il perd entre les virages 1 et 3 (+13 % et +27 %) et à l'épingle.

Freinage au virage 1 : de 268 à 122 km/h en 110 m (2,04 g de moyenne), contre 101 m (2,23 g) d'après l'article iRacing cité plus bas (simulation, confiance basse).

## 3. Références du projet

- `src/RacingGame.Harness/targets/indycar_2026_road.json` : toutes les cibles sont `estimate`. D1 a_y R 40 m 1,5 à 1,8 g, D2 a_y 150 km/h 1,7 à 2,1 g (journal rF2 du 2026-12-15, **ramenés à la gomme primaire froide (-5 %) et à 921 kg (-4 %)**, soit -9 % par rapport à la valeur rF2 de 1,8 g à 93 km/h). D5 freinage 200-0 km/h 65 à 85 m, mesure 94,4 m (pédale à fond sans ABS). P2 vitesse de pointe 270 à 310 km/h (300 km/h annoncés dans la fiche UI du mod). Aucune cible de temps au tour.
- `content/vehicles/indycar_2026_road/SPECIFICATIONS.md` : masse minimale réglementaire 809,66 kg hors pilote, 80 kg de pilote, lest 3,9 kg, 921,2 kg au demi-plein ; moteur ramené à 520 kW (697 hp) à 11 500 tr/min, sans push-to-pass ni hybride dans le manifeste de base ; appui « environ 4 200 lb à 200 mph » (SCz 3,78 à 3,91 m²), SCx 1,32 m², balance 37 % ; grip latéral AV/AR 1,58/1,62 (primaire) et 1,66/1,67 (alternatif).
- Journal rFactor 2 de l'utilisateur [rF2] : `E:\Projets\RacingGame\artifacts\rf2-journal\20261215-203707` (Dallara IR18, Long Beach, gomme alternative, 5 tours : 79,0 ; 72,3 ; 72,2 ; 72,0 ; 70,7 ; 71,2 s, pilote humain à rythme normal, aucun tour limite).

### Le tour 5 du journal [rF2] comparé au jeu

Accélérations par vitesse (90e centile de |a_y| sur la ligne de rF2 ; décélération au frein ≥ 0,9 hors virage ; accélération gaz à fond hors virage), rF2 contre enveloppe du jeu (alternatif, chaud) :

| km/h | a_y rF2 (p90) | a_y jeu (limite) | freinage rF2 (p90) | freinage jeu (pédale à fond) | accélération rF2 (moy.) | accélération jeu |
|---|---|---|---|---|---|---|
| 40-60 | 1,70 à 1,74 | 1,66 | - | 1,35 à 1,40 | - | 0,73 à 1,09 |
| 100-120 | 2,05 à 2,19 (compressions comprises) | 1,78 à 1,86 | - | 1,59 à 1,73 | 1,18 (100) | 1,21 |
| 120-150 | 1,9 environ (cible D2) | 1,94 | - | 1,73 à 1,89 | 0,87 à 0,90 | 0,99 à 1,14 |
| 160 | - | - | 2,55 | 2,08 | 0,70 | 0,82 |
| 200 | - | - | 3,01 | 2,69 | 0,47 | 0,48 |
| 240 | - | - | 3,15 | 3,18 | 0,25 | 0,28 |

Aéro de rF2 (appui total et traînée lus dans le journal, hors freinage) : SCz 3,87 à 3,94 m² de 60 à 240 km/h, **SCx 1,13 à 1,14 m²**, balance avant 36 à 37 %, masse environ 867 à 877 kg. Le jeu : SCz 3,78 à 3,91, SCx 1,32, 921 kg. Le jeu a donc le même appui que rF2, 16 % de traînée en plus, 5 % de masse en plus.

Mêmes limites que rF2 ? Sur la ligne humaine de rF2, le QSS du jeu donne 70,3 à 71,3 s (primaire, 27,7 kg, chaud) et **69,0 à 69,6 s (alternatif, 10 kg)**, pour 70,7 à 72,0 s au chrono de l'utilisateur : il est à 101,5 à 102,5 % du QSS de la voiture du jeu sur sa propre ligne. Le jeu est donc au niveau de rF2, à quelques pour cent près, sur ce circuit. Le rejeu en boucle fermée (`--rf2-replay`, tour 5, marge 0,95) boucle en 74,09 s contre 70,74 s : c'est une limite du pilote automatique de rejeu (cible abaissée sur 1 645 m), pas de la voiture.

## 4. Données publiques

| Grandeur | Valeur et URL | Confiance |
|---|---|---|
| Poles Long Beach | 2022 : 1:05,3095 Herta, record 1:06,2254 de 2017 (https://www.indycar.com/news/2022/04/04-09-lb-quals). 2023 : 1:06,2878 Kirkwood (https://www.indycar.com/news/2023/04/04-15-longbeach-quals). 2024 : 1:06,0172 Rosenqvist (https://www.racefans.net/2024/04/20/rosenqvist-beats-penske-pair-at-long-beach-to-give-meyer-shank-first-pole/). 2025 : 1:06,1921, 107,034 mph (https://www.indycar.com/news/2025/04/04-12-lb-quals). 2026 : 1:07,4635, un seul tour par pilote en Fast Six (https://www.indycar.com/news/2026/04/04-18-nics-longbeach-quals) | élevée (2022, 2025), moyenne (2023, 2024), élevée mais format différent (2026) |
| Gomme en qualification | Fast Six 2025 sur deux jeux d'alternatifs neufs (https://racer.com/2025/04/12/kirkwood-tops-andretti-teammate-herta-for-long-beach-pole/, https://racer.com/2025/04/13/indycar-drivers-ponder-long-beach-unknowns-over-cliffy-tires/) | moyenne |
| Masse minimale | 1 785 lb (809,7 kg) route/rue 2025, hors carburant, pilote, lest d'équivalence (https://www.sportskeeda.com/indycar/weight-of-indycar, https://www.motorsportweek.com/2024/03/06/indycar-clarifies-blocking-rules-sets-new-minimum-weights-for-2024) ; avec pilote et équivalence 185 lb : 893,6 kg + carburant | élevée |
| Puissance | 650 à 700 hp selon la pression de suralimentation ; hybride jusqu'à +60 hp (https://hondanews.com/en-US/releases/release-5d7c4d59cde18d8d430ae3254a051a73-honda-indycar-collaborate-on-new-hybrid-energy-recovery-system-debuting-at-honda-indy-200-at-mid-ohio, https://indycar.com/Fan-Info/INDYCAR-101/Car-Technology) ; push-to-pass : gain non publié (une source indique 150 hp pour l'ensemble hybride + push-to-pass, contradictoire) ; usage en qualification non confirmé | moyenne |
| Appui | 6 500 lb à 200 mph (kits 2015-2017, configuration maximale) puis environ 5 200 lb avec le kit universel de 2018 (Road & Track, https://autos.yahoo.com/track-test-2018-dallara-dw-143000218.html, page lue seulement par résumé : accès refusé) ; le kit retire « plus de 2 000 lb, peut-être 2 400 » en route/rue (https://www.motorsport.com/indycar/news/how-pfc-stepped-up-braking-performance-for-2018-indycar-976865/) ; baisse d'au moins 15 % annoncée (Racer, 2017) ; un tiers de moins que la voiture de 2017 (https://www.indycar.com/news/2017/08/08-01-new-car-test-midohio-final) | faible à moyenne ; les sources se contredisent (4 100 à 4 500 lb par soustraction, 5 200 lb direct, 5 500 lb à -15 %) |
| Accélération latérale | Charge latérale soutenue maximale à Mid-Ohio : 4,2 g avant, 3,6 g avec le kit de 2018 (même article PFC) ; Carousel de Road America : 3,0 g (2022), 3,4 g (2023) (https://racer.com/2023/06/17/where-road-americas-new-speed-is-coming-from-by-the-numbers/, lu par résumé) | moyenne ; vitesse de passage non publiée, mesure siège du pilote, virages rapides seulement : inutilisable pour Long Beach |
| Freinage | 3,5 à 4 g à haute vitesse (PFC, même article) | moyenne ; aucune valeur à basse vitesse |
| Vitesses à Long Beach | Ligne droite : environ 185 mph (298 km/h). Virage 1 : de 167 à 76 mph en 332 ft ; virage 9 85 mph, virage 10 83 mph, virage 11 42 mph (article iRacing, simulation : https://www.iracing.com/indycar-reality-check-long-beach/). Épingle environ 30 mph (https://www.foxsports.com/stories/motor/indycar-analysis-james-hinchcliffe-long-beach) | basse (simulation et estimations) |
| 0-100 km/h | environ 3 s (https://www.autosport.com/f1/news/how-fast-is-an-f1-car-top-speeds-of-f1-indycar-motogp-and-more-4980734/4980734) ; le jeu : 5,07 s au départ arrêté (SPECIFICATIONS) | basse |

Aucune source publique trouvée pour : pression et température des pneus en qualification, SCx, coefficient d'adhérence de la gomme, vitesses de passage officielles, répartition de masse.

## 5. Conclusion

### Écart par grandeur

| Grandeur | Jeu | Référence | Écart | Source de l'écart | Sensibilité du tour QSS (base 68,106 s, chaud primaire, 1,05 m des murs) |
|---|---|---|---|---|---|
| Grip mécanique latéral | 1,58-1,62 primaire, 1,66-1,67 alternatif (+5 %) | rF2 alternatif : 1,70 à 1,74 g à 40-60 km/h ; réel : non publié | -3 à -4 % de rF2 en alternatif | rF2 (simulation) | +5 % : -1,06 s (-1,55 %) ; +10 % : -1,92 s (-2,8 %) |
| Appui | 3,8-3,9 m² (≈ 4 200 lb) | rF2 3,9 ; réel 4 100 à 5 500 lb selon la source | 0 % de rF2 ; 0 à +24 % du réel selon la source | contradiction des sources | +10 % : -0,47 s ; -10 % : +0,48 s |
| Traînée | SCx 1,32 | rF2 1,14 ; réel non publié | +16 % de rF2 | rF2 | -10 % : -0,31 s ; +10 % : +0,32 s |
| Puissance | 520 kW (697 hp), pas d'hybride | 650-700 hp + hybride jusqu'à 60 hp | 0 à -8,6 % | Honda, indycar.com | +10 % : -0,90 s ; -10 % : +1,01 s |
| Freinage | 1,35 à 3,4 g, pédale à fond sans ABS | meilleure pédale du jeu : +3 à +10 % ; rF2 à 160 km/h +22 % | -3 à -22 % | banc du jeu, rF2 | +7 % : -0,17 s ; +15 % : -0,34 s ; couple de frein +10 % : 0,00 s |
| Masse | 921,2 kg | 893,6 kg + carburant (10 kg : 904 kg) | +17 kg (1,9 %) | règlement | ±5 % : ∓0,40 à 0,29 s ; 17 kg : -0,26 s |
| Accélération | 0,73 à 1,21 g (40-100 km/h) | rF2 : 0,87 à 1,18 ; réel 0-100 km/h ≈ 3 s | jeu ≥ rF2 | rF2, faible confiance | +5 % : -0,34 s ; +10 % : -0,67 s |
| Configuration de mesure | primaire, froid, 27,7 kg, 0,4 m du mur | alternatif, chaud, 10 kg, 1,05 m du mur | | Racer, règlement | chaud -0,6 s ; alternatif -1,04 s ; 10 kg -0,26 s ; murs +0,7 s |

Sensibilités calculées sur la même ligne (alternatif, chaud, 10 kg, 66,79 s) : freinage +7 % : -0,17 s ; accélération +5 % : -0,34 s ; latéral +5 % : -0,96 s, -5 % : +1,03 s ; combinaison latéral +5 %, freinage +7 %, accélération +5 % : -1,47 s.

### Correction minimale plausible et sourcée

1. **Changer la configuration du QSS de référence, pas la voiture** : gomme alternative, pneus à la température de fenêtre, carburant de qualification, 1,05 m de dégagement aux murs. Soutenu par les sources (alternatifs en Fast Six, masse minimale réglementaire) ; effet -1,2 s (68,02 → 66,81 s, pose des murs comprise). Cible de pilotage proposée pour le niveau 100 de l'IA : 66,8 s (QSS libre) à 67,6 s (1 m de marge), soit 100,9 à 102,1 % de la pole.
2. **Aucune correction du manifeste n'est soutenue par une source solide.**
   - Grip latéral : la valeur du jeu en alternatif est à 3-4 % de rF2 (qui n'est qu'une simulation) et aucune accélération latérale réelle à Long Beach n'est publiée.
   - Appui : les sources publiques se contredisent (4 100 à 5 500 lb) ; le jeu est à 4 200 lb comme rF2.
   - Puissance : l'hybride (+60 hp, Honda) n'est pas dans le manifeste de base ; l'ajouter (+8,6 %) vaudrait environ -0,8 s si le système était pleinement déployé sur le tour de qualification, ce que les sources ne confirment pas.
   - Traînée : SCx 1,32 est 16 % au-dessus de rF2 sans source publique ; la baisser de 10 % vaudrait -0,3 s.
   - Freinage : le jeu sous-estime sa propre limite de 3 à 10 % (pédale à fond sans ABS) ; correction de méthode (banc de freinage dosé, déjà prévu à la cible D5), pas de manifeste : -0,2 à -0,3 s.

### Ce qui reste incertain

- La largeur du couloir de Long Beach du jeu (circuit importé) n'a pas de référence officielle ; 12,8 à 14 m de moyenne et localement 15 à 24 m (virages 1, 2, 5, 6) ; la pole n'a pas pu être refaite avec une largeur vérifiée. Les 0,7 s de dégagement aux murs et les 0,8 s de marge au bord sont des hypothèses.
- Le QSS suppose une ligne optimale et un pilote à 100 % ; aucun pilote réel ne tient 100 % (le pilote de rF2 est à 101,5 à 102,5 %, un pilote de pole à 99 à 101 %).
- Les 66,19 s peuvent contenir de l'hybride, du push-to-pass et un réglage d'appui plus fort (non publiés) : la pole 2022 (65,31 s) montre que la voiture réelle a su faire 1,3 % mieux avec la même géométrie.
- La température réelle des pneus en tour lancé n'est pas publiée ; on a pris le milieu de la fenêtre du modèle (82 °C).
- Les accélérations latérales à haute vitesse (3,4 à 3,6 g) montrent que le jeu (2,7 g à 250 km/h) est probablement trop faible dans les virages rapides, hors sujet à Long Beach ; non quantifié faute de vitesse de passage publiée. L'audit à 265 km/h (R 200 m) montre Fy/Fz de 1,07 à 1,23 sur les pneus extérieurs (sensibilité à la charge et bande à 147-161 °C), contre 1,5 à 1,56 à basse charge.

## Commandes et fichiers

- Sondes : `--envelope-study probe`, `hold`, `ramp`, `audit`, `brake` (sorties `probe.txt`, `hold_hot.txt`, `hold_cold.txt`, `ramp_hot.txt`, `ramp_cold.txt`, `audit_hot.txt`, `brake_hot.txt`).
- Tour : `--envelope-study qss --tires hot --compound alternate --fuel 10 --clearance 1.05 --margin 1` (profil, ligne et enveloppe en CSV).
- Sensibilités : `--envelope-study sens --tires hot --clearance 1.05` (`sens_hot_c105.txt`).
- Analyse du journal rF2 et QSS sur la ligne rF2 : scripts jetables, non versionnés ; seuls les résultats sont ci-dessus.
