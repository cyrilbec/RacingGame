# Contrat — mesures de référence et cas du prototype

Lu par les prompts 02, 03, 07, 08. Rempli par le prompt 01 (« Mesures avant chantier ») et par le prompt 02 (« Prototype »). Les valeurs inscrites ne se modifient plus ensuite.

## Mesures avant chantier (prompt 01, `main` du worktree, 1 000 Hz)

Rapport « texture FFB », une ligne par voiture : `R98`, `MzRatio`, `HF_sous`, `HF_ripage`, `f_HF`, `H`.

| Voiture | R98 (%) | MzRatio | HF_sous (N·m) | HF_ripage (N·m) | f_HF (Hz) | H |
|---|---|---|---|---|---|---|
| 2024_porsche_992_gt3_r | 89,338 | 0,47183 | 5,721e-4 | 4,2266e-3 | 16,833 | 7,3879 |
| porsche_992_gt3_cup | 86,973 | 0,53674 | 3,9878e-4 | 2,3748e-3 | 78,167 | 5,955 |
| mercedes_amg_gt3 | 82,671 | 0,4986 | 6,2165e-4 | 1,034e-2 | 20,333 | 16,634 |
| indycar_2026_road | 92,738 | 0,54746 | 4,1113e-4 | 2,5437e-2 | 44,333 | 61,872 |

- État de `alignement Mz` (`FfbPhysicalScenarios.AlignmentTorqueAB`) : FAIL attendu, message : « Porsche 992 GT3 R : FFB en physique pure, alignement Mz(α) jusqu’à la limite avant: la Porsche sèche doit porter l’exposant de charge 0,3 de l’angle de saturation et la chute de chasse (exposant de décroissance 3) » ; mesure : pic d’alignement 42,04 N·m à 3,42°, pic d’effort latéral 9324 N à 6,38° (alignement 80 % du pic) ; couple mélangé à 98 % du pic d’effort : 91 % du maximum (8,52 N·m). Non corrigé.
- `RG_ONLY=Empreinte` : PASS pour les quatre voitures (empreinte identique au bit à 400 et 1 000 Hz, zéro allocation par pas). Hors filtre, ont aussi été exécutés et échoués : `json` (empreintes des véhicules différentes des références pour les quatre voitures) et `hôte : vue rejouée identique` (champ Wheels, image 0). Non corrigés.
- Banc (`--bench`), 1 000 Hz au repos : `pilote` 1 000,0 pas/s, p99 0,1 à 0,6 ms, 0 abandon, 0 allocation ; 2 000 Hz : 2 000 pas/s ; `AVERT` présents : « boucle pilote : retard maximum 5,52 ms (image bloquée) » et « peloton de 31 adversaires, 1 000 Hz, pluie et gomme, 2 travailleurs : 983,8 pas/s, p99 5,10 ms, 12 lots abandonnés » (deuxième passage au repos ; le premier passage avait aussi signalé le peloton en série, 137 abandons). Le banc sort en code 255 avec FAIL `pilote Sebring 1 000 et 2 000 Hz chargé` (panneau et plot) et `hôte : coût par module` (2 408 octets alloués sur 570 images). Non corrigés.
- Grille (`AdversairesScenarios.Load`, 31 adversaires) : 1 000 Hz 496,8 µs par lot (49,7 % du budget), 2 000 Hz 161,3 µs par lot (16,1 %), 0 octet alloué. Hors filtre : FAIL `adversaires parallèles : 0 octet par lot` (98 376 octets alloués sur 1 000 lots) et FAIL `grille IA` (0 adversaire à plus de 450 m au lieu de 4 après 60 s).

## Prototype (prompt 02, `tools/pneu/brosse_discretisee.py`)

- `ElementCount`, `OpponentElementCount`, ondulation admise et tolérance entre cadences : reportés dans [contrat-brosse.md](contrat-brosse.md), section « Réglé par le prototype ».
Mesures du 14 décembre 2026 (contrat-brosse de l'époque : dix itérations de point fixe, classe fixée à l'étape 5 ; voir le correctif du prompt 07 ci-dessous), roue avant extérieure, 17 m/s, 1 000 Hz, μ = 1,6, κ = 0,7, `v_ref` = 4 m/s (un seul profil de sol ; résistance au roulement et carrossage à 0). Le balayage de la brosse se fait en continuation (état conservé d'un α au suivant, pas de 0,05°, 60 pas par α) ; le modèle actuel est recopié (`TangentDynamics.Step` + `TrailShape`, `decayExponent` 2, `slidingTrailFraction` −0,12) et balayé à froid par pas de 0,25°.

**Par voiture, N = 32 (`ElementCount`) contre le modèle actuel** (`F_z` = charge extérieure, N ; `M_b` max en N·m ; α en degrés) :

| Voiture | `F_z` | `F_y` max actuel / brosse | α du pic `F_y` actuel / brosse | MzRatio actuel / brosse | R98 actuel / brosse (%) | `M_b` max brosse | α du pic de `M_b` brosse |
|---|---|---|---|---|---|---|---|
| 2024_porsche_992_gt3_r | 4 200,04 | 6 720,0 / 6 121,3 | 5,75 / 4,45 | 0,4633 / 0,3791 | 15,57 / 23,76 | 70,96 | 1,36 |
| porsche_992_gt3_cup | 4 213,5 | 6 741,6 / 6 048,1 | 7,00 / 5,30 | 0,4634 / 0,3875 | 15,61 / 25,03 | 72,45 | 1,66 |
| mercedes_amg_gt3 | 4 871,4 | 7 794,0 / 7 046,2 | 6,50 / 4,90 | 0,4635 / 0,3839 | 15,65 / 24,41 | 87,38 | 1,51 |
| indycar_2026_road | 3 337,5 | 5 340,0 / 4 777,1 | 7,25 / 5,50 | 0,4633 / 0,3874 | 15,49 / 25,23 | 53,56 | 1,71 |

- R98 ci-dessus = `M_b` de la roue seule à `F_y` = 98 % du maximum, divisé par le maximum de `M_b` : il n'inclut ni la chasse mécanique ni le couple de colonne, d'où l'écart avec les 82 à 93 % mesurés au prompt 01 (rapport « texture FFB » de la voiture complète). Il est cependant plus haut pour la brosse que pour le modèle actuel recopié (+8 à +10 points), ce qui va dans le sens de la bande 75 à 92 % ; à vérifier en jeu aux prompts 07 et 08.
- `F_y` max : la brosse est 9 à 11 % plus basse et le pic arrive 1,3 à 1,7° plus tôt (modèle actuel : μ 1,6 plein au pic ; brosse : la répartition de charge parabolique fait glisser la queue de l'empreinte avant). Cet écart est à traiter aux prompts 07 et 08 par les leviers physiques (μ du composé, raideurs), jamais par un paramètre de forme.
- Ondulation (écart type de `M_b` / moyenne à 0,9 α_pic, 1 000 Hz) : au plus 4,5e-16 pour N = 10 à 32 à 50 m/s, au plus 2,8e-8 à 5, 20, 50 et 90 m/s (N = 20).
- Cadences 400 à 4 000 Hz (N = 20) : `F_y` ≤ 2,8e-6 en adhérence, ≤ 1,5e-7 au pic et au-delà ; `M_b` ≤ 1,9e-5 au pic et au-delà (voir contrat-brosse).
- Finitude (N = 20, vitesses 0 / 0,5 / 5 / 90 m/s × charges 0 / 100 / 1 000 / 4 000 / 8 000 N × pas 1 et 2,5 ms × α 0 / 5 / 30 / 90° × taux −1 / 0 / 0,2 ; 200 pas) : 480 combinaisons par voiture, toutes finies, 0 hors borne, `|F| / (μ F_z)` ≤ 0,9935.
- Propriétés analytiques (adhérence, `v_s/s` = 1e-4, `F_z` = 4 000 N, 992 GT3 R, carcasse × 1 et × 0,4, N = 10, 20, 32) : `F_y` à 2,1e-6 relatif de `2 c_py a² v_s / s`, chasse à 3,2e-8 relatif de `(a/3)(1 − 1/N²)` ; marche arrière : `F_y` et `M_b` d'amplitude égale, de signe opposé.
- Coût (décompte à la main, `cmd_cout`) : 266 opérations flottantes par élément et par pas (étape 5 : 190, avec l'essai et les dix itérations ; étapes 3, 4, 6, 7 : 76) plus 90 constantes par roue. À 0,5 à 1 ns par opération : N = 32, 4,3 à 8,6 µs par roue, 17 à 34 µs pour quatre roues (1,7 à 3,4 % du pas de 1 ms) ; N = 10, 1,4 à 2,8 µs par roue. Grille de 32 voitures à N = 10 : 352 µs par lot à 1 ns par opération (contre 497 µs mesurés pour la grille actuelle au prompt 01) ; à N = 16, 556 µs.

**Cas de référence** (992 GT3 R, `r` = 0,3475 m, `F_z` = 4 200,04154 N, `k_z` nominal = 275 000 N/m, `c_px` = 6,3e6, `c_py` = 9,3e6 N/m², `c_x` = 480 000, `c_y` = 515 000 N/m, `k_ψ` = 600 N·m/rad, μ = 1,6, κ = 0,7, `v_ref` = 4 m/s, torsion et `lift` selon le tableau, état initial nul, `u_r` en m/s, `v_s` en m/s, dt en s ; générés par `python -I tools/pneu/brosse_discretisee.py cas 32 10 4.45`, 9 chiffres significatifs, valeurs après le dernier pas) :

| Cas | N | u_r | v_sx | v_sy | lift | dt | pas | pression | F_x | F_y | M_b | Saturation |
|---|---|---|---|---|---|---|---|---|---|---|---|---|
| adhérence | 32 | 17 | 0 | 0.00171 | 0 | 0.001 | 400 | nominale | 0 | 19.7432311 | -0.677369279 | 0 |
| pic | 32 | 17 | 0 | 1.32300285 | 0 | 0.001 | 400 | nominale | 0 | 6121.28369 | -2.66130138 | 0.907668375 |
| glissement | 32 | 17 | 0 | 3.61346155 | 0 | 0.001 | 400 | nominale | 0 | 5520.94526 | 2.22044605e-15 | 1 |
| freinage combiné | 32 | 17 | -2.5 | 1.1887558 | 0 | 0.001 | 400 | nominale | -4676.15005 | 3282.33821 | 39.405354 | 1 |
| marche arrière | 32 | -10 | 0 | 1 | 0 | 0.001 | 400 | nominale | 0 | 6274.12444 | -8.8817842e-15 | 1 |
| 0,5 m/s | 32 | 0.5 | 0 | 0.05 | 0 | 0.001 | 400 | nominale | 0 | 5893.06403 | -38.4604135 | 0.453193631 |
| levée d'eau 0,5 | 32 | 17 | 0 | 1.1887558 | 0.5 | 0.001 | 400 | nominale | 0 | 2852.75035 | -157.500546 | 0.131314056 |
| pression 1,45 bar | 32 | 17 | 0 | 1.1887558 | 0 | 0.001 | 400 | 1,45 bar (`p_fz1` 0,7, `p_cfx3` = `p_cfy3` 0,5, `p0` 1,95) | 0 | 6195.26205 | -0.665793056 | 0.975247072 |
| adversaire, 2 kHz | 10 | 30 | 0 | 1.57223338 | 0 | 0.0005 | 800 | nominale | 0 | 5578.58599 | -28.9255632 | 0.647761194 |
| glissement, 400 Hz | 32 | 17 | 0 | 3.61346155 | 0 | 0.0025 | 100 | nominale | 0 | 5520.94526 | -1.77635684e-15 | 1 |

- Correctif du prompt 07 : seule la ligne « freinage combiné » change (équilibre de la carcasse par Newton, voir [contrat-brosse.md](contrat-brosse.md) ; ancienne valeur : F_x −1 825,69198, F_y 5 402,18605, M_b 3,87106158, issue d'un point fixe divergent). Les autres lignes sont inchangées (aux bruits d'arrondi près sous le plancher).
- Sens du tableau : `M_b` au pic et au-delà est faible (chasse tombée), et les valeurs en e-15 sont du bruit d'arrondi (comparaison par le plancher 1e-4 N·m).
- Tolérance des scénarios C# : 1e-4 relatif, plancher 1e-3 N et 1e-4 N·m.

## Géométrie de direction (sources)

Relevé du 15 décembre 2026 (prompt 07, correctif de géométrie), roue avant gauche, hauteur statique, calculé depuis `physics.suspension.front.kinematics` (axe de pivot = rotule inférieure vers rotule supérieure ; chasse au sol = distance longitudinale entre l'axe au sol et le centre de contact). Aucune clé de chasse n'existe en direct : tout vient des points d'ancrage, qui sont des **estimations** pour les quatre voitures.

| Voiture | Chasse (°) | Inclinaison de pivot (°) | Déport (mm) | Chasse au sol (mm) | Rapport de direction | Statut des valeurs |
|---|---|---|---|---|---|---|
| 2024_porsche_992_gt3_r | 9,46 | 8,03 | 25,9 | 57,9 | 13,0 | estimées, sans source directe |
| porsche_992_gt3_cup | 7,49 | 9,00 | 46,7 | 45,0 | 13,5 | estimées (copie de la GT3 R, non traitée ici) |
| mercedes_amg_gt3 | 8,02 | 6,87 | 10,0 | 48,7 | 13,0 | estimées (non traitée ici) |
| indycar_2026_road | 12,37 | 8,60 | 65,5 | 47,1 (axe 24,7 mm derrière le centre de roue) | 11,22 | estimées ; rotule supérieure placée au plan 109 « pour le poids du volant » (non sourcé) |

Sources publiques trouvées (aucune ne donne la valeur d'une des quatre voitures) :
- 911 GT3 de route et de piste : chasse de 7 à 10° (propriétaires, forums Rennlist ; 996 GT3 : fiche d'alignement à 8° ± 30') ; « plus de 7° courant avec des pneus radiaux » (Wikipedia, « Caster angle »). Aucune spécification Porsche. Ni inclinaison de pivot ni déport publiés (un fil de forum donne un déport de +3 mm pour une jante ET52, faible confiance).
- 992 GT3 R : double triangle à l'avant, direction assistée électrohydraulique (fiche constructeur relayée par stuttcars.com) ; le solveur n'a pas d'assistance de direction (`assistLateralAccelerationMps2` est un réglage du pilote IA). Rapport de la 992 GT3 de route : 14,2:1 au centre à 11,2:1 (fiche Porsche), non transposable à la GT3 R.
- IndyCar : pas de direction assistée (indycar.com, « Inside INDYCAR Racing ») ; aucune chasse publiée pour la Dallara IR-18 / DW12. La chasse de 7,36° d'une base iRacing n'est pas une mesure réelle, écartée.
- Mercedes AMG GT3 et Cup : aucune valeur publique trouvée.

Mesures de sensibilité (texture FFB, 1 000 Hz, valeurs temporaires non retenues, axe de pivot gardé par le centre de roue pour la Porsche) :

| Voiture | Chasse (°) | Chasse au sol (mm) | R98 (%) | Couple de colonne à 1 g (N·m) |
|---|---|---|---|---|
| 992 GT3 R | 9,46 (actuelle) | 57,9 | 97,95 | non mesuré (hors scénario) |
| 992 GT3 R | 7 (bas de la plage publique) | 42,7 | 94,50 | |
| 992 GT3 R | 5 (hors plage publique) | 30,4 | 88,45 | |
| IndyCar | 12,37 (actuelle) | 47 | 98,56 | 23,5 |
| IndyCar | axe reculé de 15 mm | 32 | 93,19 | 15,4 (rapport 12,38:1) |
| IndyCar | axe reculé de 27 mm | 20 | 79,04 | 10,2 (rapport 13,53:1) |

- MzRatio (0,391 / 0,453) et HF_sous varient peu avec la chasse (HF_sous 3,6e-4 à 4,1e-4 pour la Porsche) ; seule R98 réagit.
- Porsche : la bande R98 (≤ 92 %) demande une chasse au sol d'environ 37 mm, soit environ 6° de chasse, sous les 7 à 10° publiés.
- IndyCar : R98 ≤ 92 % demande une chasse au sol d'environ 30 mm, où le couple à 1 g tombe à environ 15 N·m (minimum 28, 27,7 sur `main`). Les deux exigences sont contradictoires, car le couple de colonne à 1 g et la chute avant le pic viennent du même terme, F_y × chasse au sol. Le déplacement des rotules change aussi le rapport de direction (tringle inchangée) : le couple en N·m au volant est surévalué à la baisse par ce test.
