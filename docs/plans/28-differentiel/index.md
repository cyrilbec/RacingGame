# Chantier « différentiel » — index

Orchestrateur : Haiku, thinking low

Objectif : autobloquant à rampes physique (bloc `rampLsd`), sans facteur empirique, appliqué aux trois voitures ; comportement de boîte choisi une fois par `GearboxBehavior`, `GearboxKind` absent du pas.

## Prompt de lancement (à coller dans une nouvelle session)

> /launch-plan 28-differentiel

## Règles communes

- **Sans bloc `rampLsd`** : comportement identique au bit. Les empreintes ne changent qu'au prompt 05, dans un commit qui le justifie.
- **Hors périmètre** : différentiel central et transmission intégrale, double embrayage, différentiel électronique.
- **Code** : les différentiels restent dans `VehicleSimulator.WheelDrive.cs` (README de Physics) ; `RampLimitedSlip` est un calcul pur sans état.
- **Validation** : règle d'`AGENTS.md`. Les scénarios du prompt 01 échouent tant que les prompts 02 et 03 ne sont pas faits.

## Contrats figés

- [contrat-rampes.md](contrat-rampes.md) : manifeste, specs, formule, valeurs de référence, scénarios.
- [contrat-boite.md](contrat-boite.md) : `GearboxBehavior`, sites remplacés, contrôle d'architecture.

## Acquis

- Prompt 01 : `RampLsdScenarios` (3 scénarios en échec attendu) ; `RampLimitedSlip.Limit(in specs, driving, axleTorque)`.
- Prompt 02 : bloc `rampLsd` (manifeste, `Create`, bornes) ; empreintes JSON changées par `RampLsd=null` (à arbitrer).
- Prompt 03 : `GetLeftWheelTorque` utilise `RampLimitedSlip.Limit` si `RampLsd` existe ; pilote du virage lent corrigé (cap visé, vitesse plafonnée 14 m/s).
- Prompt 04 : `GearboxBehavior` (`From(kind)`, `Default`) ; `GearboxModel.Configure(in specs)` ; contrôle `VerifyGearboxKind`.
- Prompt 05 : `rampLsd` sur les 3 voitures ; L = blocage effectif de l'ancien modèle (écart : la règle du plan surbloquait ×2,5) ; `solver.json` régénéré. À arbitrer.
- Prompt 06 : revue sans écart de code ; contrat de boîte aligné sur `GearboxBehavior`.

## Prompts

- [Prompt 01 — Scénarios de l'autobloquant](prompt-01.md) — Fait
- [Prompt 02 — Bloc de manifeste et specs](prompt-02.md) — Fait — dépend de 01
- [Prompt 03 — Autobloquant dans le pas](prompt-03.md) — Fait — dépend de 02
- [Prompt 04 — Comportement de boîte](prompt-04.md) — Fait — dépend de 03
- [Prompt 05 — Autobloquant des trois voitures](prompt-05.md) — Fait — dépend de 04 — essai en jeu
- [Prompt 06 — Revue du diff](prompt-06.md) — Fait — dépend de 05
- [Prompt 07 — Finalisation](prompt-07.md) — À faire — dépend de 06 — essai en jeu
