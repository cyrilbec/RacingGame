# Chantier « pluie » — index

Orchestrateur : aucun (une session par prompt)

Objectif : météo qui évolue (intensité 0 à 100), eau sur la piste en coordonnées route (flaques calculées, trajectoire qui sèche), adhérence progressive, aquaplanage, pneus pluie, rendu, pare-brise, audio, IA. Sans météo : identique au bit près.

Prérequis bloquant : plans 02 (gomme), 03 (hors piste) et 13 (fumée, gerbes d'eau) faits ; `feature/pluie` tirée de `main` à jour après leur fusion.

## Prompt de lancement (à coller dans une nouvelle session)

> Exécute le premier prompt « À faire » de `docs/plans/15-pluie/index.md`, sur `feature/pluie`. Lis seulement cet index, le fichier du prompt et ses contrats ; `AGENTS.md` fait foi.

## Règles communes

- `verify-quick` seulement au dernier prompt ; les autres lancent leurs scénarios ciblés (`RG_ONLY`).
- Sans météo (`StageSetup.Weather` sec) : forces, rejeu et empreinte identiques au bit près ; assertions existantes vertes sans retouche de seuil.
- L'eau n'a qu'un écrivain, le pas du solveur ; les roues n'écrivent que par `ApplyWheelPass` (point d'entrée de la future course à plusieurs voitures).
- Scénarios dans un `*Scenarios.cs` propre au prompt, inscrits au catalogue du README headless. Valeurs initiales = estimations : tout changement justifié dans le compte rendu.
- Godot : une seule instance à la fois (prompts 06, 07, 09, 12, 13).

## Contrats figés

- [contrat-meteo.md](contrat-meteo.md) : chronologie, intensité → mm/h, préréglages, `StageSetup`, rejeu.
- [contrat-eau.md](contrat-eau.md) : carte `RWB1`, `TrackWaterState`, équations, humidité, instantané.
- [contrat-pneus.md](contrat-pneus.md) : composés multiples, pneu pluie, aquaplanage.
- [contrat-pare-brise.md](contrat-pare-brise.md) : `WindscreenWater`, frottement des balais sur vitre mouillée.

## Acquis

- Prompt 01 : `WeatherTimeline`, `RainIntensity`, `WeatherPresets` (`Physics/Weather/`).
- Prompt 02 : `TrackDrainageMap` (RWB1), `StageSetup.Drainage`, `water.bin` d'Imola.
- Prompt 03 : `TrackWaterState`, `TrackWaterSettings`. `Step` 17,5 µs, 0 octet.
- Prompt 04 : `SimulationSetup.Water`, `StageSetup.Weather`/`CreateWater`, `Aquaplaning.Lift`, `AquaplaningLift01`.
- Prompt 08 : `WindscreenWater`, `WiperSystem.Step(..., wetnessUnderBlade)` optionnel, `wet*Coefficient`. Pas encore branché à `PhysicsSession`.
- Prompt 05 : `tires.compounds`, `ToVehicleSpecs(tireCompound:)`, `EvacuationMeters`, `StageSetup.TireCompound`. Wet : évacuation 1,5 mm (contrat 1,2) ; test thermique Porsche seule.
- Ajouts du 03 : `Budget`, `StockCubicMeters`, `Depths`, `TextureRetentionMeters` 0,13 mm, `MinHydraulicSlope`, `Evaporation*`, `OffRoadInfiltration*`.

## Prompts

- [Prompt 01 — Météo : chronologie, intensité, préréglages](prompt-01.md) — Fait — vague 1
- [Prompt 02 — Carte de drainage automatique](prompt-02.md) — Fait — vague 1, parallélisable avec 01 (worktree)
- [Prompt 03 — Eau sur la piste : état et évolution](prompt-03.md) — Fait — après prompts 01, 02
- [Prompt 04 — Adhérence progressive et aquaplanage](prompt-04.md) — Fait — après prompt 03
- [Prompt 08 — Pare-brise : eau et frottement des balais](prompt-08.md) — Fait — après prompt 01
- [Prompt 05 — Pneus pluie](prompt-05.md) — Fait — après prompt 04
- [Prompt 06 — Menu, session et rejeu](prompt-06.md) — À faire — après prompt 05
- [Prompt 07 — Rendu de la piste mouillée et du ciel](prompt-07.md) — À faire — après prompt 06
- [Prompt 09 — Rendu de la pluie et du pare-brise](prompt-09.md) — À faire — après prompts 07, 08
- [Prompt 10 — Audio de la pluie](prompt-10.md) — À faire — après prompts 06, 08
- [Prompt 11 — IA et cohérence du retour de force](prompt-11.md) — À faire — après prompt 05
- [Prompt 12 — Feu de pluie et affichage](prompt-12.md) — À faire — après prompt 06
- [Prompt 13 — Validation complète et cohérence](prompt-13.md) — À faire — après tous les autres
