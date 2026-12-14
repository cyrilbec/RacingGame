# Prompt 05 — Brosse discrétisée

Modèle : Sonnet, thinking high (0 allocation, déterminisme et advection exacte)

Contrats à lire : [contrat-brosse.md](contrat-brosse.md).

- Objectif : implémenter `DiscreteBrushModel.Step` et `DiscreteBrushModel.ReleaseCarcass` en suivant exactement les étapes 1 à 10 du contrat. Le prototype `tools/pneu/brosse_discretisee.py` fait foi en cas de doute de lecture.
- Fichiers de départ :
  - `src/RacingGame.Physics/Components/Tires/DiscreteBrushModel.cs` (squelette) ;
  - `src/RacingGame.Physics/Components/Tires/TireTangentModel.cs` (`TireTangentModel.Step`, à reprendre pour le frottement, l'après-brosse et la torsion) ;
  - `src/RacingGame.Physics/Components/Tires/TangentDynamics.cs` (`ContactHalfLength`, `SlipStiffness`, `RelaxationLength`, `TorsionStep`, `CamberMu`, `CamberThrust`, `DefaultVn`, `UnloadedTau`).
  - Les facteurs de pression passent par `TirePressureLaw`. Tant que le prompt 06 n'est pas fait, appeler ses fonctions avec `dp = input.PressureRatio`. Les scénarios de brosse utilisent `dp = 0` : `CarcassStiffness` et `GripFactor` doivent alors renvoyer la valeur nominale et 1. Si le squelette renvoie `NaN`, implémenter ici ces deux fonctions selon contrat-pression.
- Contraintes : pas de LINQ, d'interface, de fermeture ni d'allocation dans `Step` ; ordre des opérations fixe ; stockage en `float` aux seuls endroits du contrat.
- Ne pas modifier `src/RacingGame.Physics.Headless/BrosseDiscretiseeScenarios.cs`, ni ses libellés et seuils. Un seuil faux se signale `Bloqué (échec : …)`.
- Doc : section « Brosse discrétisée » de `docs/tire-model.md`, avec les équations du contrat et les sources (Pacejka 2012, chap. 3, TreadSim).
- Scénarios d'itération : `RG_ONLY=brosse discrétisée|Empreinte`. Tous les « brosse discrétisée : … » doivent passer, et `Empreinte` rester inchangé (aucune voiture basculée).
- Critère de sortie : ces scénarios en succès, puis commit.
