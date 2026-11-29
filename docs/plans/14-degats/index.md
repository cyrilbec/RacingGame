# Chantier « dégâts » — index

Orchestrateur : Haiku, thinking low

Objectif : dégâts permanents et déterministes, issus de l'énergie absorbée aux contacts de caisse, avec effets sur train roulant, direction, aéro, refroidissement, moteur, pneus et géométrie de collision ; rendu, audio et tableau de bord. Calibration sur la Porsche 992 GT3 R.

## Prompt de lancement (à coller dans une nouvelle session)

> /launch-plan 14-degats

## Règles communes

- Démarrer après le merge du plan 08 (cinématique de suspension) : pincement, carrossage et crémaillère se lisent là où il les calcule.
- `DamageMode.Off` (défaut de `SimulationSetup`) garde les empreintes actuelles au bit près ; dégâts calculés en fin de pas `n`, lus au pas `n + 1`.
- Effets = décalages ou facteurs des grandeurs existantes, jamais recopie des specs ; `VisualOnly` publie sans rien appliquer. Après le prompt 03, `vehicle.json` fait foi.
- Chaque prompt ajoute sa section à `docs/degats.md` (créé au prompt 01) ; libellés des scénarios préfixés « Dégâts ».
- Validation : règle de `AGENTS.md` (`RG_ONLY` puis headless complet à chaque prompt, Godot au dernier) ; le prompt 07 ne lance aucun build.

## Contrats figés

- [contrat-specs.md](contrat-specs.md) : mode, zones, section `physics.damage` du manifeste, valeurs Porsche initiales.
- [contrat-etat.md](contrat-etat.md) : `DamageState` publié, ordre de calcul, reset.
- [contrat-modele-3d.md](contrat-modele-3d.md) : noms des pièces détachables et des formes de déformation dans le GLB.

## Acquis

- Prompt 01 : `DamageMode`/`DamageZone`/`DamageSpecs` dans `Physics/Contracts` ; `VehicleSpecs.Damage` (null sans section), `ChassisCollisionSphere.Zone` (champ `damageZone`, sinon `DamageZoneRules.FromCenter`) ; `SimulationSetup.Damage` stocké mais encore inutilisé par le solveur ; `SessionCompositionRequest.Damage` (le mode du rejeu prime).
- Prompt 02 : `DamageModel` (Simulation/DamageModel.cs, interne) ; `Record(zone, Jn, Jt, E)`, `EndStep(dt)`, `Reset()` ; en `Off` ou sans section, `_damage` est null et rien n'est écrit. Écrasement frontal 17 cm à 30 km/h, 60 cm (borne) à 60 km/h ; glissade 0,5 cm contre 20 cm en choc perpendiculaire ; 0 octet par pas en `Full`.
- Prompt 02 : `DamageState` complet dans Contracts (champs des prompts 04 et 05 à `DamageState.Intact`), publié via `VehicleRenderSnapshot` puis `VehiclePresentation.Damage` ; zone portée par `ChassisContact`. Écarts : énergie = impulsions normales seulement (glissade non écrasante) ; tampon cumulé par zone (10 entrées). À 5 km/h, énergie 1247 J au-dessus du seuil élastique avant 1200 J : le scénario exige < 1 mm (0,15 mm mesuré). **Prompt 03 : relever `elasticEnergyJ` de l'avant.**
- Prompt 01 : rejeu `ReplayFile.CurrentFormatVersion = 3` (octet de mode après l'origine, `ReplayHeader.Damage`), v1 et v2 refusées avec « Régénérez » ; section Porsche et schéma en place ; scénarios « Dégâts » dans `DamageScenarios.cs` ; `docs/degats.md` créé.

## Prompts

- [Prompt 01 — Specs, mode et rejeu](prompt-01.md) — Fait
- [Prompt 02 — Énergie et écrasement par zone](prompt-02.md) — À faire — dépend de 01
- [Prompt 03 — Calibration Porsche](prompt-03.md) — À faire — dépend de 02
- [Prompt 04 — Train roulant, direction, crevaisons](prompt-04.md) — À faire — dépend de 03
- [Prompt 05 — Aéro, refroidissement, moteur](prompt-05.md) — À faire — dépend de 04
- [Prompt 06 — Géométrie de collision écrasée](prompt-06.md) — À faire — dépend de 05
- [Prompt 07 — Modèle 3D Porsche (Blender)](prompt-07.md) — À faire — vague 1, parallélisable (aucun build, Blender ouvert par l'utilisateur)
- [Prompt 08 — Rendu, audio, tableau de bord, réglage](prompt-08.md) — À faire — dépend de 06, 07
- [Prompt 10 — Calibration Mercedes-AMG GT3](prompt-10.md) — À faire — dépend de 08 (placé avant le 09, qui archive le plan)
- [Prompt 09 — Bilan et archivage](prompt-09.md) — À faire — dépend de 08, 10
