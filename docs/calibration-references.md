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
- **E6** : masse constructeur selon la BoP, bande de ±3 % : environ 1 250 kg pour la GT3 R (Porsche Motorsport), moins de 1 285 kg pour l'AMG GT3 Evo (24h Series, more-cars.net), environ 1 260 kg pour la Cup (Porsche Motorsport). Les masses BoP par événement n'ont pas été trouvées.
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
| GT3 R : masse, empattement, puissance | environ 1 250 kg « subject to BoP », 2 507 mm, 416 kW | fiche Porsche reprise par stuttcars.com et ultimatecarpage.com | 1 283 kg, 2,507 m, 416,0 kW : identiques (masse dans E6) |
| GT3 R : pneus Michelin | 30/68-18 avant, 31/71-18 arrière (diamètres hors tout 680 et 710 mm) | idem | rayon 0,3475 m = moyenne de 0,340 et 0,355 m |
| GT3 R : voies, rapports de boîte, couple, direction | non trouvés | | estimations (voies 1,627 / 1,600 m, boîte 3,167 à 1,03, finale 4,0, 490 N·m, 13:1) |
| AMG GT3 Evo : masse, puissance, couple, cylindrée | 1 285 kg, 404 kW, 650 N·m, 6 208 cm3 | more-cars.net, page client Mercedes-AMG | 1 319 kg (34 kg de plus, dans E6), 405,9 kW, 650 N·m, 6,208 L |
| AMG GT3 Evo : empattement, voies, pneus, boîte | non trouvés | | estimations (2,63 m, 1,665 / 1,625 m, finale 3,4) |
| Cup : masse, empattement, moteur, boîte | 1 260 kg, 2 459 mm, 375 kW à 8 400 tr/min, 470 N·m à 6 150, rapports 3,154 à 1,071, finale 2,438 x 1,533 | fiche Porsche reprise par stuttcars.com | identiques (379,2 kW à 8 500 : +1 %) |
| Cup : pneus Michelin | 30/65-18 (diamètre gonflé 651 mm) et 31/71-18 (708 mm), jantes 12 et 13 J | recommandations Michelin du 2 janvier 2025 | rayons 0,325 et 0,355 m : identiques |
| Pneus Michelin Cup N3 / GT P2L | pression minimale à froid 1,2 à 1,4 bar, à chaud 1,9 à 2,3 bar ; carrossage statique avant -2 à -3,5 °, arrière -1,5 à -3 ° (limites -3 à -4,5 °) ; écart de température épaule intérieure / extérieure moins de 20 °C | Michelin, recommandations du 2 janvier 2025 | pression nominale 1,95 bar (dans la plage) ; carrossage arrière statique : GT3 R -2,0 ° (dans la plage), Cup -3,7 ° (au-delà de la limite de -3,5 °) |
| Masses minimales de BoP | WEC LMGT3 Imola 2025 : Porsche 1 336 kg, Mercedes 1 352 kg ; IMSA Daytona 2025 : Porsche 1 358 kg ; essai Daytona 11/2025 : Mercedes 1 352 kg, Porsche 1 384 kg ; Daytona 2026 : 1 356 kg | décision WEC_2025_D19 (fia.com), presse et bulletins IMSA | 6 à 11 % au-dessus de la masse constructeur de E6 ; le texte ne dit pas si le pilote est compris |
| Chronos de qualification IMSA 2025 | Sebring : Porsche 1:59.397, Mercedes 1:59.684 ; Long Beach : 1:17.937 et 1:18.378 ; Daytona (Rolex 24, 50 °F, crachin) : 1:46.634 et 1:46.652 ; Road Atlanta (Petit Le Mans) : 1:18.797 et 1:18.831 | pages de résultats motorsport.com, speedsport.com, racecar.com | cibles `derived` du calage (BoP de l'épreuve, pilote professionnel) |

Non trouvé malgré la recherche :

- vitesse de pointe ou de fond de ligne droite d'une GT3 ;
- raideur de torsion d'un châssis de GT3 : les valeurs de forums sont refusées, seule la littérature NASCAR est publiée (9 934 ft·lb/deg de base, environ 23 100 ft·lb/deg pour que la raideur de roulis avant reste à 3 % de celle d'un châssis rigide, soit 13 500 et 31 300 N·m/deg, SAE 983051), hors GT ;
- frottement et courbes d'amortisseurs de compétition : du qualitatif seulement (le frottement des joints domine aux très basses vitesses, Penske ; SAE 962545 est payant) ;
- efforts au volant mesurés d'une voiture de course ;
- amortissements et masse de ceinture d'un pneu de course : seulement des ordres de grandeur de la littérature, deux modes longitudinaux d'un pneu de voiture à 33 et 77 Hz (Zegelaar, TU Delft 1998), modes d'anneau rigide de 51 à 85 Hz et ceinture de 68 à 74 % de la masse du pneu (Meccanica 2023, via résumé).

Gomme chargée de noir (Persson et Xu, arXiv:2507.18782) : masse volumique environ 1 500 kg/m3, capacité thermique environ 1 500 J/(kg·K), conductivité environ 0,3 W/(m·K), donc diffusivité environ 1,3 x 10^-7 m2/s et effusivité environ 820 W·s^0,5/(m2·K) (calculée). Le pic de la courbe maîtresse de frottement se situe à quelques m/s vers 50 °C.

## Écarts connus

- L10 (angle de volant à 2·α_pic, [10-60] °, `estimate`) : 134 / 147 / 156 ° (GT3 R / AMG / Cup), hors bande, contestée : aucune source de course (rapport de direction et pic de dérive d'une GT3 : fiches de simulateurs et forums seulement, non retenus ; rapport 14,2:1 au centre à 11,2:1 de la GT3 routière 992, hors voiture de course), bande inchangée.
- L9 (couple à a_y max / couple maximal, `estimate`) : GT3 R 0,932 contre [0,40-0,90]. AMG et Cup dans la bande.
- F1 (couple de colonne à 1 g, `estimate`) : GT3 R 37,8 et AMG 39,6 N·m contre [5-25] avant la campagne « ressenti » ; Cup 19,9 N·m, dans la bande. Depuis, chasse mécanique au sol ramenée à 29 mm, assistance linéaire à saturation (GT3 R, AMG) et frottement de crémaillère 0,07 N·m : estimation 15 à 18 N·m (GT3 R), 18 à 20 N·m (AMG), 13,5 à 15 N·m (Cup), **non remesurée** (voir [force-feedback.md](force-feedback.md#chasse-mécanique-assistance-et-poids)). L9 et R98 de même : à remesurer.
- Tour lancé du pilote à 46-55 % du QSS : écart du pilote (pneus froids, survirage au freinage), pas de la voiture.
- Pression MF-Tyre 6.1 (plan 123) : `p_fz1` 0,7, `p_cfx3` = `p_cfy3` 0,5, termes de μ à 0, sur les quatre voitures : `estimation`, sans source chiffrée ; à recaler au banc de pression.
- T10 (vitesse mini Variante Bassa) : non mesurable avec le profil actuel (pas de minimum de vitesse à Bassa).

Les valeurs mesurées de cette section sont celles de la dernière exécution du banc ; elles se confirment en relançant `--calibration-report` (`RacingGame.DevTools`, toutes les bandes), ou `--calibrate-real` et `--limit` (voir [le catalogue des scénarios](../tests/README.md)).
