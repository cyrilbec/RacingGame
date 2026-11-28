# Chantier « plat visible » — index

Orchestrateur : Haiku, thinking low

Objectif : faire voir le plat sur le pneu 3D au bon endroit. La rotation affichée des roues reprend la phase du solveur, et le plat (creux et marque de surface) est dessiné par le shader de déformation. Le comportement physique et l'empreinte du solveur restent inchangés.

## Prompt de lancement (à coller dans une nouvelle session)

> Orchestre le plan `docs/plans/12-plat-visible/index.md` sur la branche `feature/plat-visible` : lance chaque prompt « À faire » dans l'ordre de la liste `## Prompts`, chacun dans un sous-agent au modèle de sa ligne `Modèle`. Lis seulement cet index ; `AGENTS.md` fait foi.

## Règles communes

- Validation (`verify-quick`) seulement au dernier prompt du plan ; les autres lancent leurs scénarios ciblés (`RG_ONLY`).
- Branche `feature/plat-visible` tirée de `main` à jour ; commit en fin de prompt.
- Publication seulement : aucun effort, état ni ordre d'opérations du pas ne change. `fingerprints/solver.json` reste identique et le pas n'alloue toujours rien.
- `-HeadlessOnly` ne compile pas le client : tout prompt qui touche `RacingGame.Client` lance aussi `dotnet build src/RacingGame.Client -c Debug`.
- La présentation ne cite ni `TireFlatSpotState` ni `VehicleSimulator` : le contrôle de découplage de [tire-model.md](../../tire-model.md#déformation-visuelle) doit passer.

## Contrats figés

- [contrat-phase.md](contrat-phase.md) : angle de rotation publié, convention d'angle matière, interpolation (prompts 01 et 03).
- [contrat-forme.md](contrat-forme.md) : lobes de plat publiés, profil dessiné, champs du manifeste (prompts 02 et 03).

## Acquis

- Aucun prompt fait pour l'instant.

## Prompts

- [Prompt 01 — Phase de roue publiée et affichée](prompt-01.md) — À faire
- [Prompt 02 — Forme du plat publiée](prompt-02.md) — À faire — après prompt 01 (mêmes fichiers de publication)
- [Prompt 03 — Plat dessiné sur le pneu 3D](prompt-03.md) — À faire — après prompts 01 et 02
- [Prompt 04 — Validation, documentation et archivage](prompt-04.md) — À faire — après prompt 03 ; dernier prompt du plan
