# Contrat — journal du chantier

Lu par les prompts 07 à 21, complété par les prompts 07 à 19. Mémoire commune du plan : l'index ne garde qu'une ligne courte par prompt. Ajouter des lignes en fin de section ; ne jamais réécrire ni supprimer une ligne existante. Commité par le prompt qui l'écrit.

Abréviations de voiture : `GT3R` = `2024_porsche_992_gt3_r`, `AMG` = `mercedes_amg_gt3`, `CUP` = `porsche_992_gt3_cup`.

## Écarts de départ (prompt 07)

Dix plus grands écarts par voiture ; tableau complet dans `mesures-depart.md`.

| Voiture | Cible | Mesure | Bande | Confiance |
|---|---|---|---|---|
| GT3R | E6 masse en ordre de course | 1293 kg (sortie « masse roulante ») : +0,4 % | 1212–1288 kg | sourced |
| GT3R | P1 QSS Imola sec | 101,09 s (OK) | 99–103 s | sourced |
| GT3R | W8 pluie H2, ratio frein 220/80 | 1,06 (OK) | 0,80–1,10 | sourced |
| GT3R | W9 pluie H3, ratio frein 220/80 | 0,954 (OK) | 0,70–0,96 | sourced |
| GT3R | W10 pluie H4, ratio frein 220/80 | 0,693 (OK) | 0,40–1,20 | sourced |
| GT3R | W11 slick H3, ratio frein 150/80 | 0,818 (OK) | 0–0,82 | sourced |
| GT3R | W15 pluie / slick sur sec, lat | 0,853 (OK) | 0,75–0,90 | sourced |
| GT3R | L2 chute latérale | 0,845 : −4,0 % | 0,88–0,98 | estimate |
| GT3R | L6 glissement au pic traction | 0,150 : +7,1 % | 0,07–0,14 | estimate |
| GT3R | L10 angle de volant à 2α_pic | 140° : +133 % | 10–60 ° | estimate |
| AMG | E6 masse en ordre de course | 1329 kg (sortie « masse roulante ») : +0,5 % | 1246–1323 kg | sourced |
| AMG | W8 pluie H2, ratio frein 220/80 | 1,06 (OK) | 0,80–1,10 | sourced |
| AMG | W9 pluie H3, ratio frein 220/80 | 0,899 (OK) | 0,70–0,96 | sourced |
| AMG | W10 pluie H4, ratio frein 220/80 | 0,70 (OK) | 0,40–1,20 | sourced |
| AMG | W11 slick H3, ratio frein 150/80 | 0,809 (OK) | 0–0,82 | sourced |
| AMG | W15 pluie / slick sur sec, lat | 0,840 (OK) | 0,75–0,90 | sourced |
| AMG | L2 chute latérale | 0,844 : −4,1 % | 0,88–0,98 | estimate |
| AMG | L3 pic de Mz / dérive au pic | 0,344 : −1,7 % | 0,35–0,65 | estimate |
| AMG | L6 glissement au pic traction | 0,150 : +7,1 % | 0,07–0,14 | estimate |
| AMG | L10 angle de volant à 2α_pic | 149° : +148 % | 10–60 ° | estimate |
| Cup | E6 masse en ordre de course | 1377 kg (sortie « masse roulante ») : +6,1 % | 1222–1298 kg | sourced |
| Cup | W8 pluie H2, ratio frein 220/80 | 1,06 (OK) | 0,80–1,10 | sourced |
| Cup | W9 pluie H3, ratio frein 220/80 | 0,863 (OK) | 0,70–0,96 | sourced |
| Cup | W10 pluie H4, ratio frein 220/80 | 1,15 (OK) | 0,40–1,20 | sourced |
| Cup | W11 slick H3, ratio frein 150/80 | 0,721 (OK) | 0–0,82 | sourced |
| Cup | W15 pluie / slick sur sec, lat | 0,832 (OK) | 0,75–0,90 | sourced |
| Cup | L2 chute latérale | 0,846 : −3,9 % | 0,88–0,98 | estimate |
| Cup | L6 glissement au pic traction | 0,150 : +7,1 % | 0,07–0,14 | estimate |
| Cup | L10 angle de volant à 2α_pic | 157° : +162 % | 10–60 ° | estimate |

## Retouches

Une ligne par levier modifié.

| Prompt | Voiture | Étape | Levier | Avant → après | Cible : mesure avant → après | Source de la valeur |
|---|---|---|---|---|---|---|
| 08 | GT3R | 1 | `massComponents[chassis].massKg` | 1170 → 1160 | E6 1293 → 1283 kg | fiche Porsche, stuttcars.com (1250 kg BoP, pilote compris) |
| 08 | GT3R | 2 | `gearbox.efficiency` | 0,94 → 0,96 | E1 4,01 → 3,96 s | estimation (boîte à crabots) |
| 08 | GT3R | 2 | `gearbox.finalDriveRatio` | 3,85 → 4,00 | E1 3,96 → 3,89 s ; pointe 269 → 260 km/h | estimation (pont non publié) |
| 08 | GT3R | 2 | `gearbox.forwardRatios[5]` | 1,080 → 1,030 | pointe 260 → 272 km/h | estimation (6e non publiée) |
| 09 | GT3R | 3 | `compound.front.lateralSlidingGripFraction` (arrière : hérite) | 0,72 → 0,80 | L2 0,845 → 0,889 ; L10 140 → 134° | estimation (slick GT : 85-95 % du pic à 2·α_pic, Pacejka chap. 3) |
| 09 | GT3R | 3 | `compound.front.tractionSlip.peakSlipRatio` (arrière : hérite) | 0,15 → 0,13 | L6 0,150 → 0,130 ; L7 0,887 → 0,897 ; E1 3,89 → 3,82 s | estimation (pic longitudinal d'un slick de course : 8-13 %) |
| 09 | GT3R | 3 | `SolverRevision.Current` (empreintes régénérées, aucun code de solveur modifié) | 3 → 4 | exigé par le contrôle des empreintes | manifeste modifié |
| 09 | GT3R | 3 | fiche `porsche_992_gt3r_dry.json` | exposant de charge 0 → 0,3, chasse 2,0 → 3,0 | aucun (alignée sur le manifeste ; `tire_sheet.py --check` 1 → 0) | valeurs déjà au manifeste |
| 12 | AMG | 1 | `massComponents[chassis].massKg` | 860 → 850 | E6 1329 → 1319 kg [1246-1323] | BoP « moins de 1285 kg » pilote compris ; 1205 kg à vide estimé, 10 kg de moins dans l'incertitude des fluides |
| 12 | AMG | 3 | `compound.front.lateralSlidingGripFraction` (arrière : hérite) | 0,72 → 0,80 | L2 0,844 → 0,889 ; L10 149 → 147° | même loi que la GT3R (prompt 09) : slick GT à 85-95 % du pic à 2·α_pic |
| 12 | AMG | 3 | `compound.front.tractionSlip.peakSlipRatio` (arrière : hérite) | 0,15 → 0,13 | L6 0,150 → 0,130 ; L7 0,887 → 0,897 ; E1 3,22 → 3,20 s ; D2 1,76 → 1,74 g | pic longitudinal d'un slick de course : 8-13 % |
| 12 | AMG | 3 | `compound.front.pneumaticTrail.decayExponent` (arrière : hérite) | 2,0 → 3,0 | L3 0,344 → 0,406 ; L9 0,693 → 0,622 ; L8 0,844 → 0,881 | valeur de la GT3R (prompt 09) ; plage 2-4 |
| 12 | AMG | 3-4 | `SolverRevision.Current` (empreintes régénérées, aucun code modifié) | 4 → 5 | exigé par le contrôle des empreintes | manifeste modifié |
| 13 | AMG | 6 | `frontBrakeTorqueNm` / `rearBrakeTorqueNm` (par roue) | 3000 / 2050 → 3300 / 1900 | D4 1,70 → 1,68 g [1,35-1,70] ; D3 1,92 g ; D5 89,4 → 89,1 m ; `CAL_TRAIL` 1,33 g frein 0,3 : dérive AR 6,7 → 6,0° | charges dynamiques à 1,7 g (48 % + a·h/L, h 0,436 m, L 2,63 m : 76 % idéal) ; GT3 réelles à 58-65 % AV sous l'idéal : 63 % de couple (64,5 % de force) |
| 14 | CUP | 1 | `massComponents[chassis].massKg` | 1260 → 1145 | E6 1377 → 1262 kg [1222-1298] ; E1 3,83 → 3,68 s | Porsche, stuttcars.com : environ 1260 kg lu pilote compris (convention de la bande) : 1260 - 36,75 - 80 |
| 14 | CUP | 3 | `compound.front.lateralSlidingGripFraction` (arrière : hérite) | 0,72 → 0,80 | L2 0,846 → 0,890 | slick à 85-95 % du pic à 2·α_pic (Pacejka, chap. 3), comme les GT3 |
| 14 | CUP | 3 | `compound.front.tractionSlip.peakSlipRatio` (arrière : hérite) | 0,15 → 0,13 | L6 0,150 → 0,130 ; L7 0,887 → 0,897 | pic longitudinal d'un slick de course : 8-13 % |
| 14 | CUP | 4 | `compound.front.lateralGrip` | 1,848 → 1,800 | D1 1,57 → 1,54 g [1,25-1,55] ; D2 1,58 g | slick monotype sous la GT3, sans donnée directe ; calé sur D1 |
| 14 | CUP | 3-4 | `SolverRevision.Current` (empreintes régénérées, aucun code modifié) ; fiche `porsche_992_gt3_cup_dry.json` alignée | 6 → 7 | exigé par le contrôle des empreintes | manifeste modifié |
| 17 | CUP | 5 (outil) | `CalibrationScenarios.MeasureEnvelope` sur l'eau : pilote qui dose accélérateur et frein (glissement 0,10, pente 8) quand la voiture n'a ni antipatinage ni ABS ; sec et GT3 inchangés au bit | W12 0,931 → 0,223 [0,08-0,30] ; W13 1,09 → 0,472 [0,15-0,65] ; P1, C1 inchangés ; GT3R 0,261 / 0,411 et AMG 0,296 / 0,478 inchangés | mesure biaisée : pied à fond sur 1 mm d'eau, la Cup (ni TC ni ABS) patinait en continu (vitesse maximale 25 m/s) ; un pilote dose les pédales, comme `BrakingAtThreshold` |
| 17 | CUP | 4 | `slick.surfaces.tarmacWet.lateralGripMultiplier` | 0,29 → 0,28 puis remis à 0,29 | W1 lat 0,955 → 0,955 (inchangé) ; W3 0,439 → 0,430 ; W5 0,320 → 0,310 | essai de levier sans source : la perte à 0,1 mm n'est pas gouvernée par ce multiplicateur ; valeur d'origine rétablie |

## Changements du solveur

| Prompt | Fichier, symbole | Loi et source | Clé de manifeste | Preuve (cible, mesures aux deux bornes) |
|---|---|---|---|---|

## Cibles contestées

| Prompt | Voiture | Cible | Mesure | Fait qui la contredit |
|---|---|---|---|---|
| 10 | GT3R | L10 angle de volant à 2·α_pic | 134° [10-60] (rapport de direction 13) | 2·α_pic (16° pour α_pic 8°) moins α(0,95·a_y max) fait environ 11° de dérive d'essieu, soit plus de 140° de volant à 13:1 ; la bande suppose un rapport de direction d'environ 5:1 ou un pic de dérive d'environ 3°, hors de la plage d'une GT3 (rapport 12-14:1, pic 6-9°) |

## Écarts restants et renvois

Écart laissé par un prompt, avec le prompt qui doit le reprendre (16 circuit, 19 fermeture).

| Prompt | Voiture | Cible ou contrôle | Mesure | Renvoi |
|---|---|---|---|---|
| 09 | GT3R | L10 angle de volant à 2·α_pic | 134° [10-60] : 2·α_pic − α(0,95·a_y max) vaut environ 11° de dérive d'essieu, soit plus de 100° de volant au rapport de direction du manifeste, même à α_pic = 5° (environ 7° de dérive) ; non atteignable par la forme du pneu seule | 10 (étape 5, direction) ; bande à revoir au 11 |
| 09 | GT3R | « composé de pneu par essieu : profils migrés à l'identique » (Mixte, littéral) | ECART : profil sec attendu `slide 0,72`, `trac 0,15` ; observé 0,80 et 0,13 (retouche voulue) | 19 (mettre le littéral à jour avec la valeur finale) |
| 09 | GT3R | « écrêtage du couple FFB en virage rapide à 400 Hz » (Réglage, pic ≤ 90 % de 12 N·m) | ECART : 11,14 N·m (PASS avant la retouche de `lateralSlidingGripFraction`) | 18 (retour de force) |
| 09 | GT3R | L9 couple à a_y max / couple maximal | 0,932 [0,40-0,90] (0,708 avant le changement de κ* de traction ; 0,944 à κ* 0,12) : indicateur d'argmax sur un couple de colonne quasi plat près du maximum | 10 (étape 5, L8-L12) |
| 10 | GT3R | L9 couple à a_y max / couple maximal | 0,932 [0,40-0,90], inchangé : chasse de pivot 9,5° → 6,9° (upperOuter X 1,2264 → 1,2430) donne 0,917 ; → 5,0° (X 1,2549) donne 0,901, encore hors bande ; D6-D10 et L8 tenus aux trois valeurs. 5° est sous la plage d'une GT3 (6-8°) et la chasse est estimée : valeur d'origine rétablie, aucune source pour la changer | 16 ; bande à revoir au 11 (indicateur d'argmax sur un couple de colonne quasi plat) |
| 10 | GT3R | L10 angle de volant à 2·α_pic | 134° [10-60], voir « Cibles contestées » ; la chasse (9,5° → 5°) ne le change pas (134 → 136°) | 11 (revoir la bande) |
| 10 | GT3R | étape 8 : tour lancé du pilote (`--lap`, `_scales.txt` supprimé) | QSS 1:40,704 (P1 dans la bande). Tour non bouclé à 5 essais (sortie à 660 m) ; identique avant le prompt 08 (état de `d5eb6c3`) donc préexistant ; bouclé à 316 essais (`maxIterations` temporairement à 600, remis à 5) : 2:25,437 (écart QSS 44 %), vmax 235 km/h, vitesses mini 97 / 33 / 38 / 30 / 64 / 61 / 33 km/h. Essais isolés tenus (D3-D10, L1-L8, L11, L12, `CAL_TRAIL` et `CAL_TRAIL_CLOSED` sans tête-à-queue, dérive arrière max 3,6°) : écart du pilote, voiture non touchée | 16 (pilote, groupe `track`) |
| 10 | GT3R | étape 7 : ABS et antipatinage (`--calibrate`) | ABS 200-0 91,6 m contre 99,8 m sans ABS (blocage 0,00 s contre 2,94 s) ; antipatinage sur mouillé 30-100 km/h 6,83 s contre 9,57 s sans, glissement moyen 12 % contre 71 % : valeurs montées inchangées ; A1-A4 n'ont pas encore de cible dans `targets/*.json` | 19 |
| 11 | GT3R | L9 couple à a_y max / couple maximal (essai en jeu, point 1) | 0,932 [0,40-0,90], même défaut que l'utilisateur (volant qui ne s'allège pas assez). Leviers mesurés dans la plage (L3, L4, L8, L9) : `pneumaticTrail.decayExponent` 2 → L3 0,344 (hors bande), L9 0,921 ; 4 → L9 0,947 ; `slidingTrailFraction` −0,12 → −0,25 → L4 0,404, L9 0,918 ; chasse de pivot 6,9° → 0,917 et 5° → 0,901 (prompt 10) : aucune valeur de la plage réelle n'amène L9 dans la bande, rien retouché (manifeste inchangé). Le bras de levier mécanique porte l'essentiel du couple de colonne ; seul un changement de solveur ou de la chaîne du couple le ferait céder, droit non ouvert par les mesures de ce prompt | 18 (chaîne du couple de colonne) ; bande L9 à revoir au 16 |
| 11 | GT3R | perte de l'arrière non perçue (essai en jeu, point 2) | L2 0,889 [0,88-0,98], L7 0,897 [0,85-0,97], L12 3,42° [0-15] rattrapé : dans la bande, aucune ne distingue le défaut (la dérive arrière est faible et progressive ; ce qui manque est la transmission de la perte de l'arrière au couple de colonne). Aucune mesure du banc ne couvre cette transmission ; rien retouché | 18 (ajouter la mesure du couple de colonne à la perte de l'arrière avant toute retouche) |
| 11 | GT3R | points 4 et 5 : poids du volant sans lien avec le grip des pneus ni l'appui, pas de sensation de grip, flou au centre | retour de force (sortie des cibles du banc de limite) | 18 |
| 11 | GT3R | cibles `limit` : validated seulement L1, L5, L6, L11 (essai en jeu du 2026-12-02) | L2, L3, L4, L7, L8, L12 restent `estimate` bien que mesurées dans la bande : les points 1 et 2 de l'essai relèvent d'elles et le défaut persiste ; L9 hors bande ; L10 contestée | 18 |
| 12 | AMG | L10 angle de volant à 2·α_pic | 147° [10-60] : même cause que la GT3R (voir « Cibles contestées »), non atteignable par la forme du pneu | 16 ; bande à revoir |
| 12 | AMG | D4 décélération 80 km/h (étape 6) | ECART : 1,70 g (arrondi) hors [1,35-1,70], OK avant le prompt ; le retour de la masse à 860 kg ou du pic de traction à 0,15 le ramène dans la bande, le retour de `lateralSlidingGripFraction` ou de `decayExponent` non : borne atteinte par l'effet cumulé des retouches de E6 et L6, non touché (étape 6) | prompt de freinage de l'AMG (étape 6, D3-D5) |
| 12 | AMG | ECART nouveau « essence : masses de la Mercedes-AMG GT3 à vide et à plein » (contrôle étranger, littéral de `Run`) | observé 1275 / 1319 / 1363 kg contre 1285 / 1329 / 1373 attendus : suite directe de la retouche de `chassis` (860 → 850) pour E6 ; littéral non modifié (Run interdit au prompt) | 19 (mettre le littéral à jour) |
| 13 | AMG | étape 8 : tour lancé du pilote (`--lap`, `_scales.txt` supprimé) | QSS 1:39,597 (P1 dans la bande). Tour non bouclé à 5 essais (sortie à 650 m), comme la GT3R ; bouclé à 375 essais (`maxIterations` temporairement à 600, remis à 5) : 2:26,104 (écart QSS 46,7 %), vmax 250 km/h, vitesses mini 202 / 77 / 46 / 30 / 41 / 64 / 67 / 35 / 38 km/h. Essais isolés tenus (D3-D9, L1-L9, L11, L12 ; `CAL_BALANCE` sous-vireur et tenu, `CAL_TRAIL` et `CAL_TRAIL_CLOSED` sans tête-à-queue) : écart du pilote, voiture non touchée | 16 (pilote, groupe `track`) |
| 13 | AMG | ECART nouveau « cockpit : modulateur ABS à cycles (Mercedes-AMG GT3) » (contrôle étranger, `Run`) | « la fréquence des cycles doit croître avec le niveau d'ABS » : PASS avec les couples de frein 3000 / 2050, ECART avec 3300 / 1900 (vérifié par retour temporaire des deux valeurs) ; suite directe de la retouche d'étape 6 qui ramène D4 dans la bande ; contrôle non modifié | 19 (littéral du contrôle ou réglage de cycle d'ABS) |
| 14 | Cup | L10 angle de volant à 2·α_pic | 156° [10-60] : même cause que les GT3 (voir « Cibles contestées »), non atteignable par la forme du pneu | 16 ; bande à revoir |
| 14 | Cup | W1 lat (pluie, étape hors périmètre) | 0,955 [0,70-0,95] contre 0,942 au départ : suite de la retouche du slick sec ; W12 0,931 et W13 1,09 hors (QSS mouillé) | 17 |
| 14 | Cup | ECARTS (3 bandes ou contrôles) du banc réel | 2 : W1 lat, W12/W13 (qss), plus L10 au banc de limite ; E1-E6, L1-L9, L11, L12, D1-D10 dans leur bande | 17, 16 |
| 15 | Cup | étapes 5 à 7 : aucune retouche (D3-D10, L1-L9, L11, L12 déjà dans leur bande, aucune source pour un levier) | `CAL_BALANCE` sous-vireur tenu (R80 120 km/h 1,41 g AV 4,1° AR 2,7° ; R160 170 km/h 1,42 g AV 3,9° AR 2,5° ; R300 240 km/h 1,51 g AV 4,7° AR 2,6°), sortie de piste au-delà sans tête-à-queue (pic AR 4,1°) ; `CAL_TRAIL` 1,33 g frein 0,3 : dérive AR 4,9° (x1,35), `CAL_TRAIL_CLOSED` 3,4° max : sans tête-à-queue ; D3 1,63 g, D4 1,37 g, D5 108 m | aucune |
| 15 | Cup | étape 7 : aides | `SPECIFICATIONS.md` (prompt 05) : ABS et antipatinage non montés de série, absents du manifeste : A1-A4 ne s'appliquent pas à la Cup ; L12 5,6° [0-15] dans la bande | aucune |
| 15 | Cup | étape 8 : QSS et tour lancé du pilote (`--lap`, `_scales.txt` absent) | QSS 1:44,191 (P1 104 s dans [101-106], C1 1,03 dans la bande). Tour non bouclé à 5 essais (sortie à 635 m), comme les GT3 ; bouclé à 495 essais (`maxIterations` temporairement à 600, remis à 5) : 2:40,012 (écart QSS 53,6 %), vmax 228 km/h, vitesses mini 199 / 64 / 69 / 39 / 31 / 44 / 61 / 46 / 35 km/h. Essais isolés tenus : écart du pilote, voiture non touchée | 16 (pilote, groupe `track`) |
| 16 | GT3R, AMG, Cup | étape 1 : géométrie d'Imola | ligne médiane 4905,4 m contre 4909 m officiels (−0,07 %, limite 0,5 %) ; dénivelé de `route.json` 34,3 m (z −15,9 à +18,4 m), publié non consulté (ordre de grandeur de l'ordre de 35 m) ; demi-largeur médiane 5,6 m, jusqu'à 14 m aux zones d'échappatoire asphaltée (0-390 m, 2750-2935, 3365-3555, 4450-4900) : `.glb` non modifiable | limite notée |
| 16 | GT3R, AMG, Cup | étapes 2 et 3 : QSS par virage (`LAP_QSS_ONLY`, profil) | vitesses mini T2 134 / 136 / 129 (715 m), T3 134 / 135 / 129, T4 86 / 86 / 83, T5 138 / 140 / 133, T6 117 / 118 / 112, T7 104 / 105 / 100, T8 105 / 105 / 101, T9 115 / 116 / 110 km/h, pointe T1 261 / 266 / 261 : toutes dans leur bande ; a_y au sommet 1,69-1,72 g (GT3R), 1,71-1,76 g (AMG), 1,55-1,59 g (Cup), même rapport entre les trois voitures : aucune voiture ni aucun virage à corriger. Asphalte de référence inchangé (D1-D5 non remesurés) ; vibreur 0,9 sec / 0,7 mouillé dans la plage 0,88-0,98 de `docs/PHYSICS.md` ; gomme sur la ligne 103,3 % (quelques pourcents) | aucune retouche |
| 16 | GT3R, AMG, Cup | T10 vitesse mini Variante Bassa [70-110] | aucun minimum de vitesse à Bassa : QSS 215-231 km/h entre 4600 et 4900 m, la ligne à courbure minimale traverse le chicane (rayon de la ligne médiane 72-82 m) par ±8 à 10 m d'asphalte. Essai : arrêter la largeur au bord extérieur du premier vibreur donne P1 102,55 s, M1 101,49 s, Cup 106,16 s (hors [101-106]) sans créer de minimum à Bassa : non retenu (le chrono ne sert pas à ajuster) ; géométrie du `.glb` non modifiable ici | limite : cible T10 non mesurable avec ce profil |
| 16 | GT3R, AMG, Cup | étape 8 : tour lancé du pilote (`LapDriver`, sans `_scales.txt`) | bouclé : GT3R 2:27,565 (écart QSS 46,5 %, 96 essais), AMG 2:28,552 (49,2 %, 105 essais), Cup 2:41,572 (55,1 %, 157 essais). Causes corrigées dans le pilote : changement de rapport par régime mesuré avec hystérèse (la voiture restait au limiteur en 5e à 213 km/h), passages d'échauffement à 70 % de la cible (pneus à 20 °C), échelle d'apprentissage 0,9 au lieu de 0,97, 300 essais au lieu de 5. Écart au QSS inchangé en nature : pneus froids (avant 35 °C, arrière 47 °C) et survirage en freinage, pilote et non voiture | 19 (pilote : écart QSS, pneus froids) |
| 16 | Cup | ECARTS du banc réel | W1 lat 0,955 [0,70-0,95], W12 0,931, W13 1,09 (pluie, déjà au journal 14) ; scénarios Imola, gomme, surfaces, vibreurs : 0 ECART avec `--stage imola_2024` | 17 |
| 17 | CUP | W1 lat slick H1 (groupe `wet`, estimate) | ECART : 0,955 [0,70-0,95] (+0,5 %), suite de la retouche du slick sec du prompt 14 (0,942 au départ). GT3R 0,874, AMG 0,868 : pas d'écart. Levier `tarmacWet.lateralGripMultiplier` essayé (voir Retouches) sans effet sur H1. `WetnessReferenceMeters` (0,28 mm) non touchée : aucune preuve conjointe W16 / W1 (W16 GT3R 0,911 contre 0,92 de plafond) | 19 |
| 17 | GT3R, AMG, CUP | W2-W11, W14-W16 (mesure du groupe `wet`, trois voitures) | tous dans leur bande. GT3R : W2 0,786, W3 0,541, W4 0,610, W5 0,411, W6 0,565, W7 0,556, W8 1,06, W9 0,952, W10 0,689, W11 0,816, W14 0,43, W15 0,857, W16 0,911 ; AMG : W3 0,475, W4 0,559, W5 0,371, W6 0,508, W9 0,942, W11 0,81, W15 0,841, W16 0,891 ; CUP : W3 0,439, W4 0,612, W5 0,320, W6 0,566, W7 0,557 (frein 0,28), W9 0,852, W10 1,12, W11 0,711, W15 0,849, W16 0,911. Aucun levier de pneu pluie (adhérence, `evacuationMm`, fenêtre thermique) ni de slick mouillé retouché : mesures déjà dans leur bande | aucune retouche |
| 17 | GT3R, AMG, CUP | recherche web des bandes W estimées | rapport mouillé / sec d'un slick ou d'un pneu pluie de compétition et vitesse d'aquaplanage (Horne et Dreher, études sur slicks à 1-3 mm d'eau) : résultats qualitatifs seulement, aucun rapport chiffré de compétition ; bandes W `estimate` conservées, `targets/*.json` inchangé | aucune |
| 17 | GT3R, AMG, CUP | forme du pneu pluie sur le mouillé (`--limit <id> --limit-wet wet`, sans bande) | slick sec / pluie mouillé, les deux essieux identiques : L1 8,00° / 6,00° ; L2 0,889 / 0,906 ; L6 0,130 / 0,150 ; L7 0,897 / 0,806 (Cup L2 0,890 / 0,907). Plateau latéral plus plat que le slick sec (L2), mais dérive au pic plus petite et non plus grande (profil `tarmacWet` commun à `peakSlipAngleDegrees` 6°) ; noté, aucune cible bloquante, rien retouché | 19 (si la forme est à revoir) |
| 17 | GT3R | étape 6 : tour d'Imola sous la pluie (`IA mouillée`) | bouclé et valide, sans sortie : sec 157,23 s, I 50 slick 243,76 s (écart max 2,9 m hors pluie 2,6 m), I 50 pneus pluie 212,06 s (adhérence 0,62, écart max 2,9 m) ; profil sec inchangé ; couple au volant 17,24 N·m sur `TarmacWet`, 17,25 sous 2 mm d'eau. Aquaplanage (`pneus pluie`) : pneu pluie neuf 98 km/h, usé à 70 % 92 km/h (−7 %), λ 0,44 à 200 km/h sous 1,5 mm | aucune |
| 17 | GT3R, AMG, CUP | outil `--limit-wet` | option ajoutée à `--limit <id>` (`HandlingBench.TireLimit` avec la surface en paramètre) ; headless complet : 343 PASS, 0 FAIL, ECARTS 7 (8 au prompt 16 : W12 et W13 de la Cup levés ; reste CUP W1 lat, plus 6 écarts étrangers déjà au journal) ; code 1 du script par « contrôles de durée isolés 7 sur 9 » (filtre, préexistant, voir index prompts 02-03) | 19 |

## Essais en jeu

| Date | Voiture | Manœuvre | Constat de l'utilisateur | Suite donnée |
|---|---|---|---|---|
| 2026-12-02 | GT3R | Tosa, Piratella, Rivazza (Imola, sec, slicks) : volant qui s'allège avant la glisse avant ? | « je ne sens pas l'allègement du volant avant la glisse, ou alors pas assez prononcé. » | Relié à L3, L4, L8, L9 : L9 0,932 hors bande ; aucun levier de la plage ne le corrige ; renvoi 18 |
| 2026-12-02 | GT3R | Sortie de Tosa et Variante Alta, gaz francs : arrière progressif, rattrapable ? | « je n'arrive pas à rattraper les glisses de l'arrière, je ne sens pas quand l'arrière part. » | Relié à L2, L7, L10, L12 : dans la bande, aucune ne distingue le défaut ; renvoi 18 |
| 2026-12-02 | GT3R | Freinage dégressif vers Rivazza : stable ? | « assez stable ». | Bon ; L11 1,92° validé |
| 2026-12-02 | GT3R | Tamburello, Villeneuve : l'appui se sent-il (grip, poids) ? | « Il y a du poids dans la direction, mais il ne semble pas varier en fonction du grip des pneus ou du grip aéro. » | Retour de force : renvoi 18, rien corrigé ici |
| 2026-12-02 | GT3R | Défauts restants, poids général | « pas de sensation de grip dans le volant. La direction semble assez floue au milieu. » | Retour de force : renvoi 18, rien corrigé ici |
