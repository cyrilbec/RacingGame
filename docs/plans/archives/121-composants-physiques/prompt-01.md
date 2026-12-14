# Prompt 01 — Mesure de référence et empreinte de caractérisation

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-caracterisation.md](contrat-caracterisation.md).

- Objectif : remplir le contrat (mesures, couverture) et créer l'empreinte de caractérisation sur le code actuel. Aucun fichier de `src/RacingGame.Physics/` n'est modifié.
- Fichiers de départ : `src/RacingGame.Physics.Headless/SolverFingerprintScenarios.cs` (`Fingerprint`, `Maneuvers`, `Rates`, `VerifyNewModel`, `Write`), `src/RacingGame.Physics.Headless/Registres/ImpactAudioChecks.cs` (appel « Empreinte du mode nouveau »), `src/RacingGame.Physics.Headless/Bench/CostBench.cs` (`StepCostPerCar`), `src/RacingGame.Physics.Headless/Program.cs` (`--update-fingerprints`). Le sous-agent ne cherche rien d'autre.
- Étape 1, mesures : lignes et champs privés de `VehicleSimulator*.cs` ; banc `RG_ONLY="coût du pas par voiture"` avec `--bench`, deux passes, les quatre voitures (1 000 Hz, plus `indycar_2026_road` à 2 000 Hz) ; échecs des scénarios ciblés du plan (`Empreinte du mode nouveau|zéro allocation|instantané|architecture|freins :|autobloquant|direction IndyCar|cinématique de suspension|json : configuration`) vérifiés contre la base s'ils échouent. Reporter dans le contrat.
- Étape 2, caractérisation : créer `ComponentCharacterizationScenarios` (variantes et manœuvre `FreinAMain` du contrat), rendre `internal` ce que `SolverFingerprintScenarios` doit exposer sans en changer le calcul, enregistrer `fingerprints/composants-m1.json` (même format que `solver-m1.json`, clé `variant` au lieu de `vehicle`) par un drapeau `--update-characterization` propre à cette référence, puis brancher le scénario `Caractérisation des composants au bit près : <variante>` au registre. `solver-m1.json` et `Maneuvers` ne changent pas.
- Étape 3, couverture : remplir le tableau du contrat pour `_hasKinematics`, `RigidAxleOf`, `_rackSteering`, la branche classique de `ComputeSuspensionForce` et l'anti-roulis ; ajouter une variante si une branche n'est couverte par aucune voiture et que c'est faisable ; sinon « non couverte ».
- Scénarios d'itération : `RG_ONLY="caractérisation des composants|Empreinte du mode nouveau"` (deux exécutions consécutives identiques : déterminisme).
- Critère de sortie : contrat sans « à remplir » ; `git diff --stat -- src/RacingGame.Physics/` vide ; `solver-m1.json` inchangée. Acquis : coût moyen de la GT3 R à 1 000 Hz, nombre de variantes, branches « non couvertes ».
