# Prompt 01 — Empreinte du solveur au bit près

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-empreinte.md](contrat-empreinte.md).

Écrire `SolverFingerprintScenarios` selon le contrat, enregistrer la référence sur l'état actuel de `main`, l'ajouter à `Program.cs` et à `src/RacingGame.Physics.Headless/README.md` (tableau des scénarios, option `--update-fingerprints`). Vérifier la sensibilité : une perturbation volontaire de 1 ulp sur un paramètre de manœuvre change l'empreinte (puis l'annuler). Vérifier la reproductibilité : deux exécutions de suite donnent la même empreinte. Rapporter le nombre de pas couverts, le temps d'exécution et les allocations par pas.
