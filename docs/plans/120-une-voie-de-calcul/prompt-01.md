# Prompt 01 — Mesure de référence et inventaire de l'ancien mode

Modèle : Sonnet, thinking low

Contrats à lire : [contrat-inventaire.md](contrat-inventaire.md).

- Objectif : remplir `contrat-inventaire.md` (mesures, coût du pas, échecs préexistants, liste des contrôles de l'ancien mode). Aucun changement du solveur n'est commité.
- Fichiers de départ : `src/RacingGame.Physics.Headless/Bench/CostBench.cs` (`CostBench.MicrosecondsPerStep`, `CostBench.Emissions`), `src/RacingGame.Physics.Headless/Program.cs` (appels `Bench(`), `src/RacingGame.Physics/VehicleSimulator.cs` (`VehicleSimulator.SetVehicleSpecs`).
- Étape 1, banc : ajouter `CostBench.StepCostPerCar(VehicleSpecs specs, int hz)` sur le modèle de `MicrosecondsPerStep` (même manœuvre), mais en chronométrant chaque `Step` pour rendre la moyenne et le 99e centile. Préchauffage non compté de 2 s ; tableau des durées alloué avant la boucle. Sortie sur des lignes `~` (valeurs propres à la machine), aucun seuil. Dans `Program.cs`, un `Bench("coût du pas par voiture : moyenne et 99e centile, <voiture>, <hz> Hz", …)` par voiture livrée et par fréquence 1 000 et 2 000 Hz.
- Étape 2, mesures : lancer le banc (`--bench`, `RG_ONLY="coût du pas par voiture"`, machine au repos), compter lignes, champs privés et branches `_modelState` de `VehicleSimulator*.cs` ; reporter le tout.
- Étape 3, suite complète, telle quelle (exception de ce plan) : noter le total des contrôles et les échecs préexistants.
- Étape 4, inventaire par épreuve : modification **temporaire** de `VehicleSimulator.SetVehicleSpecs`, qui lève une exception si `specs.PhysicsModel is null`. Relancer la suite complète, puis lister chaque contrôle qui échoue en plus des préexistants. Ajouter par grep les contrôles qui citent `ITireForceModel`, `BrushTireForceModel` ou `TireForceModel =`. Remplir le tableau (cause, sort, prompt) ; en cas de doute entre `converti` et `supprimé`, choisir `converti`. Retirer la modification temporaire (`git checkout` du fichier).
- Scénarios d'itération : `RG_ONLY="coût du pas par voiture"` ; puis suite complète deux fois (étapes 3 et 4).
- Critère de sortie : banc commité et `contrat-inventaire.md` rempli, sans « à remplir » ; `git diff` vide sur `src/RacingGame.Physics/`. Acquis : nombre de lignes de l'inventaire par sort, coût moyen de la Porsche à 1 000 Hz.
