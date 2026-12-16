# Catalogue des courses de référence

Produit par le prompt 01 (contrat [contrat-inventaire.md](contrat-inventaire.md)) à partir de `inventaire-restes.tsv`. Une course regroupe des sites `course:<id>` par domaine et par véhicule ; le prompt 05 (lot A) et le prompt 06 (lot B) les enregistrent, le prompt 09 en prouve la couverture. Les manœuvres et pilotes viennent de `Harness` (`SolverFingerprintScenarios.Maneuvers`, `AdversairesScenarios`, `ReplayLapRecorder`, `ScriptedDriver`) ; aucune course ne reprend à l'identique un scénario de `gel.txt`.

| id | lot | véhicule | piste ou plan | pilote ou manœuvre | hz | durée (s) | domaines | sites couverts |
|---|---|---|---|---|---|---|---|---|
| a-depart-passages-gt3r | A | 2024_porsche_992_gt3_r | piste plate | SolverFingerprintScenarios.Maneuvers : depart-arrete-passages-montants (ScriptedDriver) | 400 | 16 | parc, bord de piste | 4 (4 libellés) |
| a-freinage-abs-gt3r | A | 2024_porsche_992_gt3_r | piste plate | retrogradage-freinage-abs (ScriptedDriver) | 400 | 15 | dashboard, abs, ffb, emissions, pneus | 10 (10 libellés) |
| a-virage-limite-mercedes | A | mercedes_amg_gt3 | piste plate | virage-a-la-limite (ScriptedDriver) | 400 | 22 | ffb, aero | 4 (8 libellés) |
| a-aero-haute-vitesse-mercedes | A | mercedes_amg_gt3 | piste plate | haute-vitesse-aero (ScriptedDriver) | 400 | 28 | aero | 1 (1 libellés) |
| a-traction-virage-cup | A | porsche_992_gt3_cup | piste plate | acceleration-en-virage-antipatinage (ScriptedDriver) | 400 | 12 | pneus, differentiel, emissions | 4 (4 libellés) |
| a-limiteur-stand-indycar | A | indycar_2026_road | piste plate | limiteur-de-stand (ScriptedDriver) | 400 | 12 | dashboard, embrayage | 2 (2 libellés) |
| a-carburant-temperatures-mercedes | A | mercedes_amg_gt3 | piste plate | consommation-de-carburant (ScriptedDriver) | 400 | 40 | dashboard, carburant, moteur | 3 (3 libellés) |
| a-cercle-35m-gt3r | A | 2024_porsche_992_gt3_r | piste plate | cercle de 35 m à vitesse croissante (ScriptedDriver, RollingStart) | 400 | 40 | pneus, retournement, aero, debris, gomme, differentiel, peluche | 8 (8 libellés) |
| a-pluie-essuie-glace-gt3r | A | 2024_porsche_992_gt3_r | piste plate, pluie | départ puis freinage sous pluie, essuie-glace en marche (ScriptedDriver) | 400 | 40 | pneus, emissions, essuie-glace, eau | 12 (12 libellés) |
| a-vibreurs-bosses-dalles-gt3r | A | 2024_porsche_992_gt3_r | piste plate, profils de bosse, dents et dalles | ligne droite à 40 m/s (ScriptedDriver) | 1000 | 30 | vibreurs, bosses, debris, emissions | 10 (10 libellés) |
| b-sebring-ia-gt3r | B | 2024_porsche_992_gt3_r | sebring | départ lancé, AiDriver (module d'IA) | 400 | 60 | circuit, ia, vibreurs, dashboard, dynamique, barrieres | 10 (12 libellés) |
| b-sebring-pluie-gt3r | B | 2024_porsche_992_gt3_r | sebring, pluie I 50 | AiDriver, pneus pluie | 400 | 60 | eau | 1 (1 libellés) |
| b-sebring-degats-mercedes | B | mercedes_amg_gt3 | sebring | AiDriver (40 s) puis choc-frontal-degats (60 km/h, 5 s), dégâts complets | 400 | 45 | degats | 2 (2 libellés) |
| b-sebring-echauffement-gt3r | B | 2024_porsche_992_gt3_r | sebring | AiDriver, départ à froid, gomme déposée (ReplayLapRecorder) | 400 | 60 | gomme, pneus | 3 (3 libellés) |
| b-sebring-adversaires-gt3r | B | 2024_porsche_992_gt3_r | sebring | 5 adversaires AiDriver derrière le joueur (AdversairesScenarios) | 400 | 60 | adversaires | 1 (1 libellés) |
| b-long-beach-virage6-indycar | B | indycar_2026_road | long_beach | virage 6 rejoué (rgreplay du joueur, 40 s) | 1000 | 40 | retournement | 1 (1 libellés) |
| b-sebring-vent-orage-gt3r | B | 2024_porsche_992_gt3_r | sebring, orage de travers | AiDriver | 400 | 60 | vent | 1 (1 libellés) |
| b-sebring-passages-cup | B | porsche_992_gt3_cup | sebring | AiDriver, points de passage et chrono (StageStatus) | 400 | 60 | passages | 3 (6 libellés) |

Bornes : 18 courses (lot A 10, lot B 8) ; durée simulée totale 700 s (plafond 900 s) ; les quatre véhicules du parc y figurent.

## Remarques

- `a-depart-passages-gt3r` porte `contrat des véhicules` (quatre packages) : les trois autres véhicules sont aussi suivis par `a-virage-limite-mercedes`, `a-traction-virage-cup` et `a-limiteur-stand-indycar`.
- `b-sebring-ia-gt3r` porte aussi le banc réel de trois véhicules (`HandlingBenchScenarios`) ; ils sont suivis par `b-sebring-degats-mercedes` et `b-sebring-passages-cup`.
- `a-vibreurs-bosses-dalles-gt3r` est à 1 000 Hz (fréquence de la raie des dents et des dalles), `b-long-beach-virage6-indycar` aussi (fréquence du rejeu enregistré) ; toutes les autres courses sont à 400 Hz, fréquence par défaut.
- Un site rattaché ici par domaine seulement (pneus, émissions, plats, différentiel) est à confirmer par la porte de couverture du prompt 09.
