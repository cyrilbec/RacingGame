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
- Par voiture : MzRatio du prototype, indicateur R98, `F_y` max et angle du pic, comparés au modèle actuel (`BrushCarcass` avec `decayExponent` 2).
- Cas de référence : entrées complètes (`F_z`, `r`, raideurs, μ, κ, `v_ref`, `u_r`, `v_s`, dt, nombre de pas, N, pression), puis sorties `F_x`, `F_y`, `M_b` et `Saturation` après le dernier pas. Au moins 8 cas : adhérence, pic, glissement, freinage combiné, marche arrière, 0,5 m/s, levée d'eau 0,5, pression 1,45 bar. Tolérance des scénarios C# : 1e-4 relatif, plancher 1e-3 N et 1e-4 N·m.
