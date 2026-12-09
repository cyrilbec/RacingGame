# Chantier « pneus-thermique » — index

Orchestrateur : Haiku, thinking low

Objectif : modèle thermique de pneu à trois nœuds (surface, masse, air intérieur) qui amène les slicks dans leur fenêtre (65-100 °C) en 2-3 tours depuis froid, air pris dans la météo, couvertures chauffantes réglables au launcher et utilisées par la MLTP et le tour optimal.

## Prompt de lancement (à coller dans une nouvelle session)

> /launch-plan 98-pneus-thermique

## Règles communes

- Sans bloc `thermal` dans le manifeste, la physique reste identique au bit : l'empreinte du solveur ne se recale qu'au prompt 04.
- Scénarios « thermique pneu » : écrits au prompt 02, intouchables ensuite (seuils compris).
- Validation : exception au règlement de `AGENTS.md` ; ce plan : `RG_ONLY` puis headless complet à chaque prompt (sauf le 02, échecs attendus), Godot et banc au dernier.

## Contrats figés

- [contrat-thermique.md](contrat-thermique.md) : réglages, équations, cas numériques de référence, état et départ du modèle à trois nœuds.
- [contrat-depart.md](contrat-depart.md) : air et couvertures, de l'option du launcher à `SimulationSetup`, MLTP et tour optimal.

## Acquis

- Prompt 01 : types et signatures posés (TireThermalSettings, TireStartConditions, TireThermalModel.HysteresisPowerW, Step/Reset/GasTemperature, champs Bulk/Gas du snapshot) ; solveur inchangé, empreintes json véhicules regénérées (Thermal ajouté au contrat, décision utilisateur).
- Prompt 02 : scénarios « thermique pneu » posés (hystérésis, pas à trois nœuds, couvertures, sans bloc identique, chauffe sur Imola) ; `LapRunOptions.TireStart` et `LoopCompleted`, `TireSpatialState.SetTemperatures`.
- Prompt 02 : sur Imola, 0,92 sort de la ligne (repli à 0,85) ; boucles 1-3 = échauffement, dernière fin de boucle = tour chronométré.
- Prompt 03 : pas à trois nœuds dans TireSpatialState.StepThreeNodes (lecture des températures de surface avant le pas, tampon préalloué) ; avec bloc, pression issue de l'air intérieur et départ à la couverture dans Reset ; sans bloc, ancien code intact (empreinte inchangée).
- Prompt 03 : _tireAirC et couvertures viennent de SimulationSetup.Tires ; seul « chauffe sur Imola » échoue (attendu, sans bloc thermal jusqu'au prompt 04).
- Prompt 04 : bloc `thermal` identique sur 3 véhicules (C_s 750, G_sb 400, G_bg 25, G_ga 2,5, A0 8, A1 1, B0 2,5, B1 0,25, G_r 30, C_g 40, p_froid 1,45) ; h = 0,4 avant, 0,33 arrière ; solveur recalé, `SolverRevision` passé de 9 à 10 (écart au prompt, à valider).
- Prompt 05 : `HostConditions.TireBlanketC` → `ReplayConditions.TireBlanketC` (clé `tireBlanketC`, absente si 0) → `StageSetup.TireBlanketC` → `Tires` de `SimulationSetup` du joueur et des adversaires ; option `session.tireBlankets` (0 ou 40-100).
- Prompt 07 : revue conforme aux contrats ; correctif unique, couverture de rejeu bornée à 0 ou 40-100. Réserves : `modelOverrides.thermal` accepté (le contrat dit l'ignorer), `Tires.IsValid` non vérifié par `VehicleSimulator`, Bulk/Gas non relayés dans `FrameView`.
- Prompt 07 : bits de « tour optimal : ancien mode identique » à recaler au prompt 08 (ovale 28,164643743929275 s, régulier 30,469744514483935 s, spéciale 17,683928358191636 s, régulier 18,78198160421193 s).
- Prompt 06 : MLTP (Warm) et tour optimal (Search/Replay) partent avec `TireStartConditions.Optimal(specs, 20)` sauf `TireStart` explicite ; Warm GT3 R 95 s → 63 s, `reachedOptimal` exigé dans MltpExport.
- Prompt 06 : bits figés de « tour optimal : ancien mode identique » déjà périmés sur HEAD, et changés encore par les couvertures (ovale 27,518 s → 28,165 s) : à recaler, décision à prendre au prompt 07 ou 08.
- Prompt 05 : jumelle TireBlanketC de « équivalence réglages » non vérifiée (le test s'arrête avant sur SkyStartUtcTicks, préexistant).
- Prompt 04 : Imola depuis 20 °C, surfaces AVG/AVD/ARG/ARD : tour 1 20/20/31/31 ; tour 3 70/71/83/84 ; tour 4 73/74/87/88. Pression 1,5 (tour 1), 1,8-2,0 ensuite. Le tour 1 chauffe peu (grip réduit à froid).

## Prompts

- [Prompt 01 — Données et signatures](prompt-01.md) — Fait
- [Prompt 02 — Scénarios d'abord](prompt-02.md) — Fait — dépend de 01
- [Prompt 03 — Modèle à trois nœuds](prompt-03.md) — Fait — dépend de 02
- [Prompt 04 — Calibrage des trois véhicules — essai en jeu](prompt-04.md) — Fait — dépend de 03
- [Prompt 05 — Air et couvertures, du launcher à la physique](prompt-05.md) — Fait — dépend de 03
- [Prompt 06 — MLTP et tour optimal avec couvertures](prompt-06.md) — Fait — dépend de 04, 05
- [Prompt 07 — Revue](prompt-07.md) — Fait — dépend de 06
- [Prompt 08 — Finalisation](prompt-08.md) — À faire — dépend de 07
