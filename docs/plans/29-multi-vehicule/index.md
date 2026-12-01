# Chantier « multi-véhicule » — index

Orchestrateur : Haiku, thinking low

Objectif : fondations du multijoueur : instantané d'état restaurable au bit près, adversaires simulés dans la session, collisions entre voitures, grille IA et adversaires affichés par le client.

## Prompt de lancement (à coller dans une nouvelle session)

> /launch-plan 29-multi-vehicule

## Règles communes

- **Démarrage** : après la fusion des plans 27 et 28 dans `main` (`git rebase main` sur `feature/multi-vehicule`).
- **Solo identique au bit** : empreintes du solveur inchangées dans tout le plan ; le pas de `VehicleSimulator` n'est pas réordonné.
- **Hors périmètre** : réseau, correctif du déterminisme entre machines, évitement par l'IA, sillage, dégâts dus aux contacts entre voitures, menu des adversaires.
- **Allocations** : aucune par pas, par `Tick` ou par instantané ; tableaux dimensionnés à `PhysicsSession.MaxOpponents` (31).
- **Validation** : règle d'`AGENTS.md`. Les scénarios écrits avant leur code échouent jusqu'au prompt qui les implémente.

## Contrats figés

- [contrat-instantane.md](contrat-instantane.md) : `ISimulationStateStore`, `StateWriter`, périmètre de l'état, scénarios.
- [contrat-adversaires.md](contrat-adversaires.md) : session à N voitures, `OpponentState`, collisions, grille IA.
- [contrat-frontiere.md](contrat-frontiere.md) : `HostOptions.Opponents`, `FrameView.Opponents`, `SessionInfo.Opponents`, nœud Godot.

## Acquis

- Prompt 01 : empreintes solo identiques ; AVX2=0 et HwIntrinsic=0 divergent (mesuré).
- Prompt 02 : `StateWriter`/`StateReader`, `DeepStateComparer`.
- Prompt 03 : `VehicleSimulator` implémente `ISimulationStateStore` (7347 octets).
- Prompt 04 : `StateWriter`/`StateReader` publics ; compteurs `_tick` non sauvés (écart).
- Prompt 05 : `AddOpponent`, `OpponentStates` (max 31) ; solo identique au bit.
- Prompt 06 : collisions sphère-sphère (`CarContactSolver`) ; impulsions en Δv.
- Prompt 07 : `GridSpawns.Behind` ; `OpponentDriverFactory` fournit l'IA.
- Prompt 08 : `FrameView.CurrentVersion` 4 ; `FrameView.Opponents`, `SessionInfo.Opponents` ; IA non câblée dans l'hôte (écart, à décider).
- Prompt 09 : `OpponentVehicleView` ; `--opponents` ; adversaires immobiles sans IA hôte.
- Prompt 10 : revue conforme ; commentaire des exclusions d'instantané corrigé.

## Prompts

- [Prompt 01 — Mesure du déterminisme entre jeux d'instructions](prompt-01.md) — Fait
- [Prompt 02 — Scénarios de l'instantané](prompt-02.md) — Fait — dépend de 01
- [Prompt 03 — Instantané du solveur](prompt-03.md) — Fait — dépend de 02
- [Prompt 04 — Instantané de la piste, du chrono et de la session](prompt-04.md) — Fait — dépend de 03
- [Prompt 05 — Adversaires dans la session](prompt-05.md) — Fait — dépend de 04
- [Prompt 06 — Collisions entre voitures](prompt-06.md) — Fait — dépend de 05
- [Prompt 07 — Grille d'adversaires IA](prompt-07.md) — Fait — dépend de 06
- [Prompt 08 — Adversaires dans FrameView et SessionInfo](prompt-08.md) — Fait — dépend de 07
- [Prompt 09 — Adversaires affichés dans Godot](prompt-09.md) — Fait — dépend de 08 — essai en jeu
- [Prompt 10 — Revue du diff](prompt-10.md) — Fait — dépend de 09
- [Prompt 11 — Finalisation](prompt-11.md) — À faire — dépend de 10 — essai en jeu
