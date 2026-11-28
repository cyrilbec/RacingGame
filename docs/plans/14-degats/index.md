# Chantier « dégâts » — index

Orchestrateur : Haiku, thinking low

Objectif : dégâts permanents et déterministes, issus de l'énergie absorbée aux contacts de caisse, avec effets sur train roulant, direction, aéro, refroidissement, moteur, pneus et géométrie de collision ; rendu, audio et tableau de bord. Calibration sur la Porsche 992 GT3 R.

## Prompt de lancement (à coller dans une nouvelle session)

> Orchestre le plan `docs/plans/14-degats/index.md` sur la branche `feature/degats` : lance chaque prompt « À faire » dans l'ordre de la liste `## Prompts`, chacun dans un sous-agent au modèle de sa ligne `Modèle`. Lis seulement cet index ; `AGENTS.md` fait foi.

## Règles communes

- `DamageMode.Off` (défaut de `SimulationSetup`) garde les empreintes actuelles au bit près ; seuls les scénarios dégâts ont une empreinte nouvelle.
- Dégâts calculés en fin de pas `n`, lus par les autres modèles au pas `n + 1` ; aucun modèle ne lit `DamageModel` pendant le pas en cours.
- Effets appliqués comme décalages ou facteurs des grandeurs existantes, jamais en recopiant les specs ; `VisualOnly` publie sans rien appliquer.
- Valeurs Porsche du contrat : initiales ; après le prompt 03, `vehicle.json` fait foi.
- Chaque prompt ajoute sa section à `docs/degats.md` (créé au prompt 01). Validation (`verify-quick`) seulement au dernier prompt ; les autres lancent leurs scénarios ciblés (`RG_ONLY`).

## Contrats figés

- [contrat-specs.md](contrat-specs.md) : mode, zones, section `physics.damage` du manifeste, valeurs Porsche initiales.
- [contrat-etat.md](contrat-etat.md) : `DamageState` publié, ordre de calcul, reset.
- [contrat-modele-3d.md](contrat-modele-3d.md) : noms des pièces détachables et des formes de déformation dans le GLB.

## Acquis

- Aucun prompt fait pour l'instant.

## Prompts

- [Prompt 01 — Specs, mode et rejeu](prompt-01.md) — À faire
- [Prompt 02 — Énergie et écrasement par zone](prompt-02.md) — À faire — après prompt 01
- [Prompt 03 — Calibration Porsche](prompt-03.md) — À faire — après prompt 02
- [Prompt 04 — Train roulant, direction, crevaisons](prompt-04.md) — À faire — après prompt 03
- [Prompt 05 — Aéro, refroidissement, moteur](prompt-05.md) — À faire — après prompt 04
- [Prompt 06 — Géométrie de collision écrasée](prompt-06.md) — À faire — après prompt 05
- [Prompt 07 — Modèle 3D Porsche (Blender)](prompt-07.md) — À faire — parallélisable dès le début (aucun build), Blender ouvert par l'utilisateur
- [Prompt 08 — Rendu, audio, tableau de bord, réglage](prompt-08.md) — À faire — après prompts 06 et 07
- [Prompt 09 — Bilan et archivage](prompt-09.md) — À faire — après prompt 08
