# Contrat — mesures de référence et cas du prototype

Lu par les prompts 02, 03, 07, 08. Rempli par le prompt 01 (« Mesures avant chantier ») et par le prompt 02 (« Prototype »). Les valeurs inscrites ne se modifient plus ensuite.

## Mesures avant chantier (prompt 01, `main` du worktree, 1 000 Hz)

Rapport « texture FFB », une ligne par voiture : `R98`, `MzRatio`, `HF_sous`, `HF_ripage`, `f_HF`, `H`.

| Voiture | R98 (%) | MzRatio | HF_sous (N·m) | HF_ripage (N·m) | f_HF (Hz) | H |
|---|---|---|---|---|---|---|
| à remplir | | | | | | |

- État de `alignement Mz` (`FfbPhysicalScenarios.AlignmentTorqueAB`) : à remplir (succès ou message d'échec).
- `RG_ONLY=Empreinte` : à remplir.
- Banc (`--bench`) : `AVERT` présents ou absents, cadence à 1 000 et 2 000 Hz, au repos.
- Grille (`AdversairesScenarios.Load`, 31 adversaires) : coût par pas à 1 000 et 2 000 Hz.

## Prototype (prompt 02, `tools/pneu/brosse_discretisee.py`)

- `ElementCount`, `OpponentElementCount`, ondulation admise et tolérance entre cadences : reportés dans [contrat-brosse.md](contrat-brosse.md), section « Réglé par le prototype ».
- Par voiture : MzRatio du prototype, indicateur R98, `F_y` max et angle du pic, comparés au modèle actuel (`BrushCarcass` avec `decayExponent` 2).
- Cas de référence : entrées complètes (`F_z`, `r`, raideurs, μ, κ, `v_ref`, `u_r`, `v_s`, dt, nombre de pas, N, pression), puis sorties `F_x`, `F_y`, `M_b` et `Saturation` après le dernier pas. Au moins 8 cas : adhérence, pic, glissement, freinage combiné, marche arrière, 0,5 m/s, levée d'eau 0,5, pression 1,45 bar. Tolérance des scénarios C# : 1e-4 relatif, plancher 1e-3 N et 1e-4 N·m.
