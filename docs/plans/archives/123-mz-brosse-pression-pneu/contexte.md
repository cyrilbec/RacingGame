# Chantier « Mz de brosse et pression du pneu » — contexte

Conception du plan : faits établis, constats, décisions. Jamais lu par un prompt.

Cadrage (symptôme, « réussi si », options, pré-mortem) : [cadrage-mz-brosse-pression-pneu.md](../../etudes/cadrage-mz-brosse-pression-pneu.md), statut « décidé » (option 3, brosse discrétisée ; pression selon MF-Tyre 6.1). Ce fichier n'ajoute que ce qui a changé depuis la fiche et les décisions de découpage.

## Faits établis (2026-12-14, après la fusion du plan 121)

- Le tangent vit dans `src/RacingGame.Physics/Components/Tires/TireTangentModel.cs` (`TireTangentModel.Step`, `TangentResult`, `TireTangentInput`). Le seul appelant est `VehicleSimulator.StepTangent` (`VehicleSimulator.TangentForces.cs`). Le modèle est construit par `VehicleSimulator.CreateTangent` sur les tableaux de `PhysicsModelState`.
- Aucun mécanisme de variante de pneu n'existe. `docs/ARCHITECTURE.md` (« Solveur ») impose une seule voie de calcul, sans interface ni méthode virtuelle dans le pas.
- L'empreinte utilise `unsprungWheel.tireRateNPerMeter`, et non plus `physicsModel.radialStiffnessNPerM` : cette clé a été retirée au plan 120 et figure dans `PhysicsModelParser.RemovedAxleKeys`. La même raideur sert à la dynamique verticale (`VehicleSimulator.Kinematics.cs`, `VehicleSimulator.Suspension.cs`).
- `pressureGrip` est calculé dans `VehicleSimulator.ComputeTireForces` (`VehicleSimulator.TireForces.cs`). Il multiplie `thermalGrip`, transmis en `TireTangentInput.ThermalGrip`. Son seul lecteur de `TireModelSettings.PressureSensitivity` se trouve là.
- `decayExponent` et `slidingTrailFraction` sont rangées dans `physics.tires.compounds.*.front|rear.pneumaticTrail` (`PneumaticTrailSpec`, `VehicleComponentConfigurations`), et non dans `physicsModel`. `BrushTireModel.TrailShape` est appelée par le solveur, par `HandlingBench.Limit.cs` et par `TireBrushScenarios.cs`.
- `FfbPhysicalScenarios` contient encore le contrôle `DecayExponent: 3f`, alors que les manifestes portent 2 (à constater au prompt 01).
- Fragments `RG_ONLY` : `texture FFB`, `Empreinte`, `alignement Mz`. Banc : `--bench` ; grille d'adversaires : `AdversairesScenarios.Load` (31 adversaires, sans seuil).
- Définitions du rapport « texture FFB » (`FfbTextureReport.TextureReport`) : R98 = couple de colonne quand l'effort avant atteint 98 % de son maximum, divisé par le couple maximal sur la rampe ; MzRatio = angle de dérive au pic de Mz de la roue extérieure avant, divisé par l'angle où son Fy atteint 98 % de son maximum.
- Coefficients de pression MF 6.1 : aucune valeur publiée retrouvée en ligne pour PCFX3 et PCFY3. PFZ1 ≈ 0,71 vient de mémoire (fichier d'exemple MF 6.1, pneu 205/60R15). Toutes ces valeurs sont donc marquées « estimation » ; les termes de μ restent à 0, comme le prévoit la fiche.

## Décisions

- 2026-12-14, choix de l'utilisateur : `BrushCarcass` est retirée en fin de plan avec les clés de chasse (`pneumaticTrail`) et `pressureSensitivity` ; il ne reste qu'une voie. Si le banc avec la grille dépasse, les adversaires gardent la brosse discrétisée avec moins d'éléments (`OpponentElementCount`), sans aucun paramètre calé.
- 2026-12-14, choix de l'utilisateur : C_z(p) s'applique à l'empreinte et à la dynamique verticale. Les deux usages lisent un même tableau par roue, `_radialRate` ; la flèche statique de `VehicleSpecs` reste à la pression nominale.
- Variante transitoire : clé `physicsModel.tireModel` (`brushCarcass` par défaut, `discreteBrush`), lue en `PhysicsModelSpecs.TireModel` (interne). L'aiguillage est un `if` dans `StepTangent`, sans interface. La clé disparaît au prompt 08. Une voiture non basculée reste identique au bit : `RG_ONLY=Empreinte` doit passer sans régénération aux prompts 04 à 06.
- Couplage carcasse et brosse en forme close sans itération (contrat-brosse, étape 5), puis e = F/c : l'équilibre est exact en régime stationnaire.
- Glissement par élément avec hystérésis (masque de bits par roue, d'où N ≤ 32) et frottement cinétique fonction de la vitesse de glissement de la base. Sans masque, l'alternance adhérence et glissement d'un élément produit une dent de scie à chaque pas.
- La levée d'eau décharge le bord d'attaque de l'empreinte (étape 3 du contrat) au lieu de `Aquaplaning.TrailLoss` : la chasse raccourcit par la répartition de charge.
- Le prototype Python (prompt 02) sert d'oracle : ses cas de référence deviennent les valeurs attendues des scénarios C# (prompt 03), avec une tolérance de 1e-4 relative (stockage en float). La carcasse « corde tendue » n'est retenue que si le prototype montre que la carcasse globale manque les bandes ; dans ce cas, le prompt 02 s'arrête (Bloqué) et le plan est mis à jour.
- R98 du prototype : simple indicateur sur la somme des Mz avant. Le rapport en jeu fait foi aux prompts 07 et 08.
- Découpage en 10 prompts. Une bascule regroupe deux voitures, et chacune régénère `solver-m1.json` en incrémentant `PhysicsModelRevision.Current` : 07 bascule la Porsche 992 GT3 R et l'IndyCar (les deux voitures de l'essai en jeu), 08 la Cup et l'AMG, puis retire l'ancienne voie.
- Mise à jour attendue : `docs/ARCHITECTURE.md` (« une seule voie de calcul » cite `BrushTireModel`) au prompt 08 ; `docs/tire-model.md` aux prompts 05 et 06 ; `docs/force-feedback.md` à la finalisation.
