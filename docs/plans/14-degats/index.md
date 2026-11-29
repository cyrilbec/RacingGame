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

- Prompt 01 : `DamageMode`/`DamageZone`/`DamageSpecs` (Contracts) ; `VehicleSpecs.Damage` null sans section ; zones par `DamageZoneRules`.
- Prompt 02 : `DamageModel` interne (`Record`, `EndStep`, `Reset`), `DamageState` publié (`VehiclePresentation.Damage`) ; `Off` n'écrit rien. Frontal 17 cm à 30 km/h ; glissade 0,5 cm contre 20 cm en choc perpendiculaire. Écart : énergie = normales seulement.
- Prompt 03 : `vehicle.json` Porsche calibré (élastique avant/arrière 2000 J, bend 16 kN, break 28 kN) ; tour propre Imola = 0 événement, marges ≥ 1,5 ; frontal 60 km/h = 39 cm. Outil `--damage-report`. Réserve : `LapDriver` sort d'Imola à 660 m (préexistant).
- Prompt 04 : impulsion de roue = normale seulement, somme glissante 0,1 s ; `ApplyDamageGeometry` (pincement, carrossage, crémaillère) en Full ; fuite par masse d'air dans `TireSpatialState`, roue intacte au bit près.
- Prompt 04 : `verify-quick` a échoué une fois sur le plat de pneu (7,0 % pour 7 %), relances PASS ; cause non tranchée, à surveiller.
- Prompt 05 : appui avant ×0,55 après choc ; eau 146 °C contre 90 °C ; casse moteur 11 000 tr/min ; `DashboardSignal.EngineDamage01`.
- Prompt 06 : sphères de caisse reculées en Full (`_crushedSpheres`, `Reset` restaure) ; choc 30 km/h = 9 cm à l'avant. `--chassis metrics` échoue sur Imola (préexistant).
- Prompt 05 : plat de pneu instable, tolérance intacte.
- Prompt 01 (suite) : rejeu v3 ; `docs/degats.md` créé.

## Prompts

- [Prompt 01 — Specs, mode et rejeu](prompt-01.md) — Fait
- [Prompt 02 — Énergie et écrasement par zone](prompt-02.md) — Fait — dépend de 01
- [Prompt 03 — Calibration Porsche](prompt-03.md) — Fait — dépend de 02
- [Prompt 04 — Train roulant, direction, crevaisons](prompt-04.md) — Fait — dépend de 03
- [Prompt 05 — Aéro, refroidissement, moteur](prompt-05.md) — Fait — dépend de 04
- [Prompt 06 — Géométrie de collision écrasée](prompt-06.md) — Fait — dépend de 05
- [Prompt 07 — Modèle 3D Porsche (Blender)](prompt-07.md) — À faire — vague 1, parallélisable (aucun build, Blender ouvert par l'utilisateur)
- [Prompt 08 — Rendu, audio, tableau de bord, réglage](prompt-08.md) — À faire — dépend de 06, 07
- [Prompt 10 — Calibration Mercedes-AMG GT3](prompt-10.md) — À faire — dépend de 08 (placé avant le 09, qui archive le plan)
- [Prompt 09 — Bilan et archivage](prompt-09.md) — À faire — dépend de 08, 10
