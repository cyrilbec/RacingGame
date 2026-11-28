# Chantier « pluie » — index

Orchestrateur : aucun (une session par prompt)

Objectif : météo qui évolue (intensité 0 à 100), eau sur la piste en coordonnées route avec flaques calculées et trajectoire qui sèche, adhérence progressive, aquaplanage, pneus pluie, rendu, pare-brise, audio, IA. Sans météo : comportement identique au bit près.

Prérequis bloquant : plans 02 (gomme), 03 (surfaces hors piste) et 13 (fumée, gerbes d'eau) faits. Tirer `feature/pluie` depuis `main` à jour après leur fusion.

## Prompt de lancement (à coller dans une nouvelle session)

> Exécute le premier prompt « À faire » de `docs/plans/15-pluie/index.md`, sur la branche `feature/pluie`. Lis seulement cet index, le fichier du prompt et les contrats qu'il cite ; `AGENTS.md` fait foi.

## Règles communes

- Validation (`verify-quick`) seulement au dernier prompt du plan ; les autres lancent leurs scénarios ciblés (`RG_ONLY`).
- Sans météo (rien au menu, `StageSetup.Weather` sec) : forces, rejeu et empreinte identiques au bit près ; assertions existantes vertes sans retouche de seuil.
- L'eau n'a qu'un écrivain, le pas du solveur ; les roues n'écrivent que par `ApplyWheelPass` (point d'entrée de la future course à plusieurs voitures).
- Scénarios dans un `*Scenarios.cs` propre au prompt, inscrits au catalogue du README headless. Valeurs initiales = estimations : tout changement justifié physiquement dans le compte rendu.
- Godot : une seule instance à la fois (prompts 06, 07, 09, 12, 13).

## Contrats figés

- [contrat-meteo.md](contrat-meteo.md) : chronologie météo, intensité → mm/h, préréglages, `StageSetup`, rejeu.
- [contrat-eau.md](contrat-eau.md) : carte de drainage `RWB1`, `TrackWaterState`, équations, humidité, instantané.
- [contrat-pneus.md](contrat-pneus.md) : composés multiples, pneu pluie, aquaplanage.
- [contrat-pare-brise.md](contrat-pare-brise.md) : `WindscreenWater`, frottement des balais sur vitre mouillée.

## Acquis

- Prompt 01 : `WeatherTimeline`, `RainIntensity`, `WeatherPresets` (`src/RacingGame.Physics/Weather/`) ; `Evaluate` sans allocation, Random en xorshift32.
- Scénario « météo » (`WeatherScenarios.cs`) vert ; Random : 49 % de temps pluvieux (intensité >= 5) sur 100 graines.
- Prompt 02 : `TrackDrainageMap` (RWB1, `Build`, `Uniform`, `CreateLayout`) ; `StageSetup.Drainage` (repli `Uniform` paresseux) ; `--build-drainage-map` ; `water.bin` d'Imola livré.
- Imola : 176 cuvettes > 2 mm (max 50 mm borné), capacité p50/p95 0 mm, dévers médian 1,50 % (asphalte et vibreurs) ; 0,7 s, 2,1 Mo. Cellules aux nœuds de la grille ; 4-voisins ; scénarios dans `DrainageScenarios.cs`.

## Prompts

- [Prompt 01 — Météo : chronologie, intensité, préréglages](prompt-01.md) — Fait — vague 1
- [Prompt 02 — Carte de drainage automatique](prompt-02.md) — Fait — vague 1, parallélisable avec 01 (worktree)
- [Prompt 03 — Eau sur la piste : état et évolution](prompt-03.md) — À faire — après prompts 01, 02
- [Prompt 04 — Adhérence progressive et aquaplanage](prompt-04.md) — À faire — après prompt 03
- [Prompt 08 — Pare-brise : eau et frottement des balais](prompt-08.md) — À faire — après prompt 01
- [Prompt 05 — Pneus pluie](prompt-05.md) — À faire — après prompt 04
- [Prompt 06 — Menu, session et rejeu](prompt-06.md) — À faire — après prompt 05
- [Prompt 07 — Rendu de la piste mouillée et du ciel](prompt-07.md) — À faire — après prompt 06
- [Prompt 09 — Rendu de la pluie et du pare-brise](prompt-09.md) — À faire — après prompts 07, 08
- [Prompt 10 — Audio de la pluie](prompt-10.md) — À faire — après prompts 06, 08
- [Prompt 11 — IA et cohérence du retour de force](prompt-11.md) — À faire — après prompt 05
- [Prompt 12 — Feu de pluie et affichage](prompt-12.md) — À faire — après prompt 06
- [Prompt 13 — Validation complète et cohérence](prompt-13.md) — À faire — après tous les autres
