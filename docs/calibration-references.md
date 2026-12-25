# Références de calibrage

Source unique des bandes : `src/RacingGame.Harness/targets/*.json` (un fichier par voiture : identifiant, mesure, groupe, bande, unité, confiance, source, note éventuelle ; schéma `targets.schema.json`). Ce fichier résume ce que les fichiers contiennent et garde les références et la constante d'eau ; les identifiants de cible sont ceux des fichiers. Confiance `sourced` ou `validated` : cible bloquante ; `estimate` : bande estimée, signalée sans bloquer. Aucune URL n'est inventée : les sources sont citées par titre et organisme.

## Synthèse par voiture

Nombre de cibles par groupe (`dry` sec, `wet` mouillé, `qss` temps théorique, `straight` ligne droite, `limit` banc de limite, `track` circuit, `ffb` retour de force).

| Voiture | Cibles | `sourced` | `validated` | `estimate` | Groupes |
|---|---|---|---|---|---|
| Porsche 911 GT3 R (992) (`2024_porsche_992_gt3_r`) | 59 | 7 | 4 | 48 | dry 11, ffb 3, limit 12, qss 3, straight 6, track 10, wet 14 |
| Mercedes-AMG GT3 (`mercedes_amg_gt3`) | 58 | 6 | 0 | 52 | dry 10, ffb 3, limit 12, qss 3, straight 6, track 10, wet 14 |
| Porsche 911 GT3 Cup (992) (`porsche_992_gt3_cup`) | 60 | 7 | 0 | 53 | dry 11, ffb 3, limit 12, qss 4, straight 6, track 10, wet 14 |

## Cibles bloquantes (`sourced` et `validated`)

### Porsche 911 GT3 R (992)

| Id | Mesure | Bande | Confiance |
|---|---|---|---|
| P1 | QSS Sebring, sec, slick | 112-120 s (provisoire, à recalibrer ; l'ancienne bande sourcée est retirée avec le circuit) | estimate |
| W8 | pluie H2 ratio frein 220/80 km/h | 0,8-1,1  | sourced |
| W9 | pluie H3 ratio frein 220/80 km/h | 0,7-0,96  | sourced |
| W10 | pluie H4 ratio frein 220/80 km/h | 0,4-1,2  | sourced |
| W11 | slick H3 ratio frein 150/80 km/h | 0-0,82  | sourced |
| W15 | pluie sur sec / slick sur sec, lat | 0,75-0,9  | sourced |
| E6 | masse en ordre de course (pilote compris) | 1212-1288 kg | sourced |
| L1 | dérive au pic | 5-9 ° | validated |
| L5 | sensibilité à la charge mu(1,5 Fz0)/mu(Fz0) | 0,9-0,97  | validated |
| L6 | glissement au pic en traction | 0,07-0,14  | validated |
| L11 | dérive arrière max, freinage en virage | 0-8 ° | validated |

### Mercedes-AMG GT3

| Id | Mesure | Bande | Confiance |
|---|---|---|---|
| W8 | pluie H2 ratio frein 220/80 km/h | 0,8-1,1  | sourced |
| W9 | pluie H3 ratio frein 220/80 km/h | 0,7-0,96  | sourced |
| W10 | pluie H4 ratio frein 220/80 km/h | 0,4-1,2  | sourced |
| W11 | slick H3 ratio frein 150/80 km/h | 0-0,82  | sourced |
| W15 | pluie sur sec / slick sur sec, lat | 0,75-0,9  | sourced |
| E6 | masse en ordre de course (pilote compris) | 1246-1323 kg | sourced |

### Porsche 911 GT3 Cup (992)

| Id | Mesure | Bande | Confiance |
|---|---|---|---|
| W8 | pluie H2 ratio frein 220/80 km/h | 0,8-1,1  | sourced |
| W9 | pluie H3 ratio frein 220/80 km/h | 0,7-0,96  | sourced |
| W10 | pluie H4 ratio frein 220/80 km/h | 0,4-1,2  | sourced |
| W11 | slick H3 ratio frein 150/80 km/h | 0-0,82  | sourced |
| W15 | pluie sur sec / slick sur sec, lat | 0,75-0,9  | sourced |
| E6 | masse en ordre de course (pilote compris) | 1222-1298 kg | sourced |
| P1 | QSS Sebring, sec, Cup | 115,6-122,9 s | sourced |

Les bandes restantes sont `estimate` : l'écart à une bande `estimate` est rapporté, jamais bloquant. A1 à A4 (aides) : pas de cible (aucune source trouvée).

### Sources des cibles bloquantes

- **P1** (GT3 R) : pole LMGT3 de la qualification du WEC à Imola 2024, Hyperpole 1:42,365 (FIA WEC). Le temps QSS théorique reste sous le chrono réel ; bande inchangée.
- **P1** (Cup) : record de qualification de la Porsche Carrera Cup North America à Sebring, 2:01,667 par Riley Dickinson en 2023 avec la 911 GT3 Cup (992), cité par [Porsche Motorsport North America](https://racing.porsche.com/en-US/articles/pccna-2026-01-sebring-race-1-report) comme record battu en 2026 par la 992.2 (2:00,313). Bande de -5 % à +1 % autour de la pole, parce que le QSS est un tour théorique sans erreur ni trafic.
- **W8 à W11** : Persson et al. 2005 et Moore 1975 (W8, W9), Horne et Dreher 1963 (W10, W11).
- **W15** : décote de -10 à -25 % de la pluie sur le sec, décrite dans [vehicle-calibration.md](vehicle-calibration.md).
- **E6** : masse à vide, sans pilote ni essence, bande de ±3 % : 1 250 kg pour la GT3 R, soit 1 373 kg en ordre de course, et 1 285 kg pour l'AMG GT3 Evo, soit 1 409 kg ([homologation FIA, annexe J, art. 257A](https://www.fia.com/sites/default/files/257a_2024.pdf) ; [table de BoP SRO](https://www.gt-world-challenge-america.com/documents/notice/1438/f8ff82bd4e7af413592def5ffa0eb6.pdf)), environ 1 260 kg à vide pour la Cup (Porsche Motorsport ; sans pilote ni essence, voir sa fiche), soit 1 377 kg en ordre de course. Le lest de BoP (65 kg pour les deux GT3 dans cette table) change à chaque épreuve : il n'est pas compté.
- **L1, L5, L6, L11** (GT3 R, `validated`) : essai en jeu du 2026-12-02.

### Recherche sur le mouillé et l'aquaplanage

Les sources sur le rapport mouillé / sec d'un slick et d'un pneu pluie de compétition et sur l'aquaplanage (Horne et Dreher ; études sur slicks à 1-3 mm d'eau, par exemple Fichtinger et al., Obuda University) donnent des résultats qualitatifs (le frottement chute avec la hauteur d'eau, vitesse d'aquaplanage en racine de la pression de gonflage) et aucun rapport chiffré de compétition. Les bandes W estimées restent donc `estimate`.

Références citées sans URL vérifiée : Moore, The Friction of Pneumatic Tyres (1975) ; Persson et al., 2005 (frottement du caoutchouc sur surface mouillée) ; Horne et Dreher, NASA, 1963 (aquaplanage) ; Milliken, Race Car Vehicle Dynamics ; ISO 4138, ISO 7401.

## Constante d'eau `WetnessReferenceMeters` (H0)

Valeur finale : 0,28 mm (défaut de `TrackWaterSettings`, [0,15 ; 2] mm autorisé en essai par `--wetness-ref-mm`). H0 est lue aussi par l'IA (`WetGripField`) et le shader de piste (`RubberOverlay`). w = 1 - exp(-h / H0) atteint 63 % à 0,28 mm, 97 % à 1 mm, 100 % à 2,5 mm.

- **Balayage sur la GT3 R** : W16 = 0,975 à 0,15 mm (w saturé dès 0,5 mm, perte H4 / H2 nulle) et 0,824 à 0,5 mm ; entre les deux, 0,28 mm garde W16 dans [0,70 ; 0,92] (0,91 après calage).
- **W1** : 0,28 mm donne w(H1) = 0,30, nécessaire pour W1 (slick à 0,1 mm, ratio lat 0,872 ≤ 0,88 ; 0,92 à 0,5 mm), avec un rapport pluie / slick mouillé de 1,445 (« pneus pluie » : 1,4 ± 0,05).
- **Ordre de grandeur** : la macrotexture de l'asphalte de piste est de 0,3 à 1 mm, l'eau qui la remplit sans la submerger fixe la transition humide / mouillé (Moore 1975, non vérifié ici).
- **Contrôle** : les mesures W du groupe `wet` des trois voitures sont dans leur bande (W16 GT3 R 0,911 pour un plafond de 0,92) et aucune preuve conjointe W16 / W1 ne justifie de déplacer H0. La bande de W1 de la Cup est dans `targets/porsche_992_gt3_cup.json`.

## Calage sur données publiques

Recherche du 2026-12-22 (détail, URL et fiabilité de chaque valeur : `artifacts/campagne/ressenti-rf2/donnees-publiques.md`, hors dépôt). Seules les sources publiques comptent ; une valeur lue dans un simulateur n'est jamais une source. L'outil `--fit-public` ([méthode](vehicle-calibration.md#calage-sur-données-publiques---fit-public)) lit une cible par valeur ci-dessous dans `src/RacingGame.Harness/fit/<véhicule>.json`.

| Donnée | Valeur publique | Source | Manifeste |
|---|---|---|---|
| GT3 R : masse, empattement, puissance | environ 1 250 kg « subject to BoP », 2 507 mm, 416 kW | fiche Porsche reprise par stuttcars.com et ultimatecarpage.com | 1 250 kg à vide (1 373 kg en ordre de course), 2,507 m, 416,0 kW : identiques |
| GT3 R : pneus Michelin | 30/68-18 avant, 31/71-18 arrière (diamètres hors tout 680 et 710 mm) | idem | rayon 0,3475 m = moyenne de 0,340 et 0,355 m |
| GT3 R : voies, rapports de boîte, couple, direction | non trouvés | | estimations (voies 1,627 / 1,600 m, boîte 3,167 à 1,03, finale 4,0, 490 N·m, 13:1) |
| AMG GT3 Evo : masse, puissance, couple, cylindrée | 1 285 kg, 404 kW, 650 N·m, 6 208 cm3 | more-cars.net, page client Mercedes-AMG | 1 285 kg à vide (1 409 kg en ordre de course), 405,9 kW, 650 N·m, 6,208 L |
| AMG GT3 Evo : empattement, voies, pneus, boîte | non trouvés | | estimations (2,63 m, 1,665 / 1,625 m, finale 3,4) |
| Cup : masse, empattement, moteur, boîte | 1 260 kg, 2 459 mm, 375 kW à 8 400 tr/min, 470 N·m à 6 150, rapports 3,154 à 1,071, finale 2,438 x 1,533 | fiche Porsche reprise par stuttcars.com | identiques (379,2 kW à 8 500 : +1 %) |
| Cup : pneus Michelin | 30/65-18 (diamètre gonflé 651 mm) et 31/71-18 (708 mm), jantes 12 et 13 J | recommandations Michelin du 2 janvier 2025 | rayons 0,325 et 0,355 m : identiques |
| Pneus Michelin Cup N3 / GT P2L | pression minimale à froid 1,2 à 1,4 bar, à chaud 1,9 à 2,3 bar ; carrossage statique avant -2 à -3,5 °, arrière -1,5 à -3 ° (limites -3 à -4,5 °) ; écart de température épaule intérieure / extérieure moins de 20 °C | Michelin, recommandations du 2 janvier 2025 | pression nominale 1,95 bar (dans la plage) ; carrossage arrière statique : GT3 R -2,0 ° (dans la plage), Cup -3,7 ° (au-delà de la limite de -3,5 °) |
| Masses minimales de BoP | WEC LMGT3 Imola 2025 : Porsche 1 336 kg, Mercedes 1 352 kg ; IMSA Daytona 2025 : Porsche 1 358 kg ; essai Daytona 11/2025 : Mercedes 1 352 kg, Porsche 1 384 kg ; Daytona 2026 : 1 356 kg | décision WEC_2025_D19 (fia.com), presse et bulletins IMSA | 5 à 11 % au-dessus de la masse à vide ; le règlement FIA pèse la voiture sans pilote |
| Chronos de qualification IMSA 2025 | Sebring : Porsche 1:59.397, Mercedes 1:59.684 ; Long Beach : 1:17.937 et 1:18.378 ; Daytona (Rolex 24, 50 °F, crachin) : 1:46.634 et 1:46.652 ; Road Atlanta (Petit Le Mans) : 1:18.797 et 1:18.831 | pages de résultats motorsport.com, speedsport.com, racecar.com | cibles `derived` du calage (BoP de l'épreuve, pilote professionnel) |

Non trouvé malgré la recherche :

- vitesse de pointe ou de fond de ligne droite d'une GT3 ;
- raideur de torsion d'un châssis de GT3 : les valeurs de forums sont refusées, seule la littérature NASCAR est publiée (9 934 ft·lb/deg de base, environ 23 100 ft·lb/deg pour que la raideur de roulis avant reste à 3 % de celle d'un châssis rigide, soit 13 500 et 31 300 N·m/deg, SAE 983051), hors GT ;
- frottement et courbes d'amortisseurs de compétition : du qualitatif seulement (le frottement des joints domine aux très basses vitesses, Penske ; SAE 962545 est payant) ;
- efforts au volant mesurés d'une voiture de course ;
- amortissements et masse de ceinture d'un pneu de course : seulement des ordres de grandeur de la littérature, deux modes longitudinaux d'un pneu de voiture à 33 et 77 Hz (Zegelaar, TU Delft 1998), modes d'anneau rigide de 51 à 85 Hz et ceinture de 68 à 74 % de la masse du pneu (Meccanica 2023, via résumé).

Gomme chargée de noir (Persson et Xu, arXiv:2507.18782) : masse volumique environ 1 500 kg/m3, capacité thermique environ 1 500 J/(kg·K), conductivité environ 0,3 W/(m·K), donc diffusivité environ 1,3 x 10^-7 m2/s et effusivité environ 820 W·s^0,5/(m2·K) (calculée). Le pic de la courbe maîtresse de frottement se situe à quelques m/s vers 50 °C.

### Cibles du calage, une par une (consultées le 2026-12-23)

Les fichiers `src/RacingGame.Harness/fit/<véhicule>.json` portent la source exacte (URL, citation, date) de chaque cible ; un test le vérifie. Une cible `sourced` est une valeur de fiche constructeur lue ; une cible `derived` est un résultat officiel ou une valeur calculée ; aucune cible ne vient d'un simulateur. Un temps au tour dont la masse de course, la gomme, le carburant et le pilote sont inconnus a un σ d'au moins 3 % du chrono, et le facteur de nuisance `realOverQss` (1,00 à 1,12) absorbe l'écart entre le temps quasi statique et le chrono réel.

| Voiture | Cible (dans le calage) | σ | Source lue le 2026-12-23 |
|---|---|---|---|
| GT3 R | masse 1 330 kg sans essence, soit 1 250 kg à vide et pilote de 80 kg (M01) | 3 % | stuttcars.com et ultimatecarpage.com (fiche Porsche) |
| GT3 R | puissance 416 kW (G1) | 2 % | idem |
| GT3 R | Sebring 1:59.397 (T01), Long Beach 1:17.937 (T06), Daytona 1:46.634 (T11, pole GTD, frais, crachin) | 4,5 %, 3 %, 4 % | motorsport.com (résultats de qualification, classes non étiquetées), speedsport.com |
| GT3 R | **contrôle** : Road Atlanta 1:18.797 (T15) | 3 % | motorsport.com, Petit Le Mans 2025 |
| AMG GT3 | masse 1 409 kg, soit 1 285 kg à vide, pilote et demi-plein (M01), 550 ch = 404 kW (G1), couple 650 N·m (G2) | 3 %, 2 %, 2 % | more-cars.net (550 PS, kW calculé : la page client AMG est refusée en 403) |
| AMG GT3 | Sebring 1:59.684 (T02), Long Beach 1:18.378 (T07), Daytona 1:46.652 (T12) | 4,5 %, 3 %, 4 % | motorsport.com ; speedwaymedia.com (T12, relu : n'est plus « calculé » depuis la pole) |
| AMG GT3 | **contrôle** : Road Atlanta 1:18.831 (T16) | 3 % | motorsport.com |
| Cup | masse 1 377 kg en ordre de course (C01 : 1 260 kg à vide, pilote 80 kg, demi-plein), puissance 375 kW (C05a) | 1,5 %, 2 % | stuttcars.com (fiche Porsche) |
| Cup | **contrôle** : couple 470 N·m (C05b) | 2 % | idem |
| IndyCar | masse du châssis 810 kg = 1 785 lb (I01), puissance 700 ch = 522 kW (I02) | 3,5 %, 8 % | résultat de recherche du site INDYCAR (page « Anatomy of an INDYCAR » introuvable le 2026-12-23, valeur non relue), Chevrolet (403, non relu), Wikipédia « Dallara DW12 » (1 690 lb avec aeroscreen, 650 ch) |
| IndyCar | pole Long Beach 2025 1:06.1921, Kirkwood (I03) | 3 % | indycar.com/news/2025/04/04-12-lb-quals ; air 62 °F, piste 82 °F |
| IndyCar | **contrôle** : pole Long Beach 2024 1:06.0172, Rosenqvist (I04) | 3 % | indycar.com/news/2024/04/04-20-longbeach-quals ; même circuit que I03 : contrôle de cohérence, pas d'un autre régime |

Corrigé à la relecture : le chrono T11 (Daytona) est la pole de la classe GTD (Skeer), pas de la GTD Pro (1:45.523, Ford) ; la classe et le niveau de pilote des chronos de Sebring, Long Beach et Road Atlanta ne sont pas étiquetés dans les pages de résultats. L'IndyCar n'a qu'un circuit public dans le jeu (Long Beach). Aucun relevé public de vitesse de pointe, de masse de course réelle, de rapport de boîte ou de voie n'a été trouvé : ces valeurs restent des estimations, jamais `sourced`.

### Commandes et durées

Depuis la racine du dépôt, sur la physique du jour, machine déjà chargée (4 fils ; le résultat ne dépend pas du nombre de fils : même graine, proposition identique au bit près, vérifié à 2 et 4 fils sur l'IndyCar et la GT3 R). Une seule voiture à la fois ; la proposition s'écrit sous `artifacts/calage/` sans toucher `vehicle.json`.

```
dotnet build src/RacingGame.DevTools -c Release
dotnet run --no-build -c Release --project src/RacingGame.DevTools -- --fit-public <véhicule> --seed 1 --threads 4 --out artifacts/calage/<véhicule>.json
dotnet run --no-build -c Release --project src/RacingGame.DevTools -- --fit-public <véhicule> --apply artifacts/calage/<véhicule>.json
```

| Véhicule | Durée mesurée (4 fils) | Évaluations | Lecture |
|---|---|---|---|
| `porsche_992_gt3_cup` | 2 s | 63 | mesures statiques seulement (masse, puissance, couple) : aucune simulation |
| `indycar_2026_road` | 2 min 30 | 145 | pas de 25 µs : environ 4 s par évaluation (2 fils : 1,7 fois plus long) |
| `mercedes_amg_gt3` | 4 min 10 | 71 | 10 à 35 s par évaluation (enveloppe d'adhérence simulée à 1 000 Hz) |
| `2024_porsche_992_gt3_r` | 6 min 30 | 161 | idem ; 8 min 40 avec 2 fils, même proposition |

`--max-iter 0` ne mesure que les sensibilités (2 x paramètres + 1 évaluations : environ 1 min 20 sur l'IndyCar, 3 à 4 min sur une GT3) : à lancer d'abord après tout changement de pneu, d'aérodynamique ou de châssis, pour voir si un levier a changé d'effet avant de calculer la proposition.

### Ce que les cibles publiques contraignent, voiture par voiture

Mesuré par `--max-iter 0` puis par le calage complet (variance a priori retirée) ; seuil d'identifiabilité 25 %.

- **Contraint (ajusté)** : la masse du composant `chassis` (34 à 71 % de la variance retirée, σ a posteriori 16 à 24 kg contre 20 à 30 a priori), l'échelle de la courbe de couple `torqueScale` (70 à 80 % : la puissance est publiée à 2 %), le facteur de nuisance `realOverQss` (70 %). Les écarts proposés sont petits : masse du châssis GT3 R -14 kg, AMG -12 kg, Cup -1 kg, IndyCar -2,5 kg ; échelle de couple moins de 1 %. La masse est tirée vers la valeur constructeur (1 250 / 1 285 kg) alors que les masses de BoP de course sont plus élevées : une décision de réglage, pas une mesure.
- **Jamais contraint, donc figé** : adhérence latérale et longitudinale (au mieux 1 à 11 % : un chrono de qualification ne la sépare pas du pilote), traînée et appui arrière (moins de 1 %), rendement de transmission, couples de freinage, pression nominale. Leurs valeurs sont des estimations ; l'outil ne les touche pas et le rapport le dit (« FIGÉ »).
- **Retiré du calage** : le rapport de pont (GT3 R, AMG). L'équipe le choisit par circuit : aucune cible publique ne le détermine, et un chrono par circuit l'« identifiait » seulement par corrélation avec le facteur de nuisance.
- **Contrôle hors calage** : T15 et T16 (Road Atlanta) restent à 1,6 σ (GT3 R) et 1,4 σ (AMG) d'écart après calage : le chrono simulé (temps quasi statique x facteur de nuisance) est 4,8 % et 4,3 % plus lent que le chrono réel, et le temps quasi statique seul dépasse déjà le chrono de la GT3 R de 3 % ; IndyCar : le temps quasi statique de Long Beach reste 2,4 % plus lent que la pole alors que le facteur de nuisance est à sa borne 1,00 (AVERTISSEMENT). Ce n'est pas une erreur de l'outil : aucun levier mesuré (adhérence, appui) n'est déterminé par ces données, mais l'écart indique plutôt une adhérence ou un appui sous-estimés qu'un pilote qui fait mieux que le temps théorique.

Valeurs estimées qui pèsent le plus (GT3 R, `--max-iter 0` avec 27 leviers de ±5 %, banc plat et quasi-statique ; l'élasticité est la variation en % de la mesure pour +1 % du paramètre ; AMG et Cup ont la même structure, non remesurés) :

| Valeur estimée | Long Beach | Daytona | 0-100 | 0-200 | vmax | freinage 200 | cercle 40 m | cercle 160 m | Public ? |
|---|---|---|---|---|---|---|---|---|---|
| masse du châssis | +0,19 | +0,27 | +0,89 | +0,99 | -0,31 | +0,52 | -0,10 | -0,59 | oui (±3 %, ambigu) |
| adhérence latérale du slick | -0,22 | -0,14 | 0 | 0 | 0 | 0 | +0,88 | +0,46 | non |
| adhérence longitudinale | -0,03 | -0,03 | -0,47 | -0,19 | 0 | -0,51 | -0,03 | +0,13 | non |
| couple moteur / rendement transmission | -0,12 | -0,15 | -0,5 | -0,9 | +0,27 | 0 | 0 | 0 | couple oui, rendement non |
| rapport de pont | +0,01 | 0 | -0,46 | -0,08 | -0,19 | 0 | -0,02 | -0,01 | non (choisi par circuit) |
| raideur de ressort arrière | -0,03 | -0,11 | -0,42 | -0,36 | +0,16 | 0 | -0,16 | +0,36 | non |
| hauteur du centre de gravité | +0,03 | +0,07 | +0,09 | +0,07 | 0 | +0,05 | 0 | -0,34 | non |
| couple de freinage arrière / avant | 0 | 0 | 0 | 0 | 0 | -0,18 / -0,11 | 0 | 0 | non |
| appui (cellules de la carte) / traînée de carrosserie | 0 / +0,02 | +0,01 / +0,04 | 0 | +0,04 / +0,09 | -0,15 / -0,12 | -0,03 | 0 | +0,08 | non |

Sans aucun effet mesuré sur ces bancs (à ne pas régler par calage) : angle de glissement au pic (`peakSlipAngleDegrees`), sensibilité à la charge (`loadSensitivity`), raideur de brosse latérale, raideur de torsion du châssis, barre antiroulis arrière, résistance au roulement (moins de 0,1). Ces bancs sont à plat et en ligne droite ou en cercle stabilisé : les ressorts, barres et la torsion agissent surtout en transitoire, hors de portée de ces cibles.

### Garde-fous

- Bornes physiques sur chaque paramètre (`min`, `max`, `sigma` a priori dans le fichier) ; une valeur que le chargeur du manifeste refuse écarte le pas.
- Un paramètre non identifiable (moins de 25 % de variance retirée, au départ ou à l'arrivée) est figé à sa valeur initiale : « après » est l'état écrit par `--apply`.
- Au moins une cible par voiture (`heldOut`) n'entre ni dans le coût ni dans l'information : la proposition est rejetée si le calage l'éloigne de plus de 0,5 σ en la portant au-delà de 1 σ. Un paramètre ajusté qui finit à une borne est signalé (AVERTISSEMENT).
- Une cible `sourced` n'est pas dégradée (de plus de 0,1 σ et au-delà de 0,5 σ).
- La proposition n'est appliquée qu'à la main, avec `--apply`, et jamais avant le calage définitif sur la physique finale (pneu, aérodynamique, carburant, plat de pneu).

## Écarts connus

- L10 (angle de volant à 2·α_pic, [10-60] °, `estimate`) : 134 / 147 / 156 ° (GT3 R / AMG / Cup), hors bande, contestée : aucune source de course (rapport de direction et pic de dérive d'une GT3 : fiches de simulateurs et forums seulement, non retenus ; rapport 14,2:1 au centre à 11,2:1 de la GT3 routière 992, hors voiture de course), bande inchangée.
- L9 (couple à a_y max / couple maximal, `estimate`) : GT3 R 0,932 contre [0,40-0,90]. AMG et Cup dans la bande.
- F1 (couple de colonne à 1 g, `estimate`) : GT3 R 37,8 et AMG 39,6 N·m contre [5-25] avant la campagne « ressenti » ; Cup 19,9 N·m, dans la bande. Depuis, chasse mécanique au sol ramenée à 29 mm, assistance linéaire à saturation (GT3 R, AMG) et frottement de crémaillère 0,07 N·m : estimation 15 à 18 N·m (GT3 R), 18 à 20 N·m (AMG), 13,5 à 15 N·m (Cup), **non remesurée** (voir [force-feedback.md](force-feedback.md#chasse-mécanique-assistance-et-poids)). L9 et R98 de même : à remesurer.
- Tour lancé du pilote à 46-55 % du QSS : écart du pilote (pneus froids, survirage au freinage), pas de la voiture.
- Pression MF-Tyre 6.1 (plan 123) : `p_fz1` 0,7, `p_cfx3` = `p_cfy3` 0,5, termes de μ à 0, sur les quatre voitures : `estimation`, sans source chiffrée ; à recaler au banc de pression.
- T10 (vitesse mini Variante Bassa) : non mesurable avec le profil actuel (pas de minimum de vitesse à Bassa).

Les valeurs mesurées de cette section sont celles de la dernière exécution du banc ; elles se confirment en relançant `--calibration-report` (`RacingGame.DevTools`, toutes les bandes), ou `--calibrate-real` et `--limit` (voir [le catalogue des scénarios](../tests/README.md)).
