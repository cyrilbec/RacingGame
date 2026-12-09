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

## Prompts

- [Prompt 01 — Données et signatures](prompt-01.md) — Fait
- [Prompt 02 — Scénarios d'abord](prompt-02.md) — Fait — dépend de 01
- [Prompt 03 — Modèle à trois nœuds](prompt-03.md) — À faire — dépend de 02
- [Prompt 04 — Calibrage des trois véhicules — essai en jeu](prompt-04.md) — À faire — dépend de 03
- [Prompt 05 — Air et couvertures, du launcher à la physique](prompt-05.md) — À faire — dépend de 03
- [Prompt 06 — MLTP et tour optimal avec couvertures](prompt-06.md) — À faire — dépend de 04, 05
- [Prompt 07 — Revue](prompt-07.md) — À faire — dépend de 06
- [Prompt 08 — Finalisation](prompt-08.md) — À faire — dépend de 07
