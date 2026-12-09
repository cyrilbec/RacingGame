# Contrat — preuves et budget

Lu par les prompts 06, 09, 10.

## Scénarios headless (`src/RacingGame.Physics.Headless/TourOptimalScenarios.cs`)

Lisent les fichiers commités `content/stages/{imola_2024,sebring}/ai/{2024_porsche_992_gt3_r,mercedes_amg_gt3}.optimal.json` (couples de référence : GT3 R / Imola, Mercedes / Sebring) ; ne lancent jamais Python.

- « tour optimal : écart au théorique (<voiture>, <circuit>) » : rejoue le tour (pneus aux couvertures, 2 tours d'échauffement, tour lancé) ; valide (`Curbs`), `lapSeconds` égal au fichier au bit près (même `SolverRevision`, sinon `AVERT`), `gapToTheoretical ≤ 0,02`.
- « tour optimal : optimum local (<voiture>, <circuit>) » : 12 perturbations tirées (graine 0) parmi celles du contrat d'affinage ; aucune ne gagne plus de 0,05 s.
- « tour optimal : référence P1 » : GT3 R / Imola dans l'intervalle du profil quasi-statique de la ligne relevé au prompt 01 (bornes écrites en dur au prompt 06 ; [99 ; 103] s avant le plan 98).
- « tour optimal : ancien mode identique » : `OptimalLapMethod.Learning` donne les mêmes résultats qu'avant (valeurs relevées sur `main`).
- « tour optimal : fichiers à jour » : chaque `.optimal.json` a une empreinte à jour (`SolverRevision` seul différent → `AVERT`).

## Budget

Précalcul complet (15 couples, script `tools/ai/precompute-optimal.ps1`, plan 96 compris) ≤ 2 h de temps réel sur 16 cœurs : par couple, identification + MLTP ≤ 10 min, ILC + affinage ≤ 1,5 h-cœur. Durées relevées dans « Acquis ».
