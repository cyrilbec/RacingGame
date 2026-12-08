# Prompt 14 — Feu stop des adversaires

Modèle : Haiku, thinking medium

Contrats à lire : [contrat-frein-adversaires.md](contrat-frein-adversaires.md).

- Objectif : publier le feu stop de chaque adversaire, `OpponentState.BrakeLightOn`, lu par le prompt 07 (`LampsView`, bit 2). Lecture seule, aucun calcul du solveur changé.
- Fichiers de départ : `src/RacingGame.Physics/Contracts/IVehicleStepSource.cs` (`VehicleStepResult`, l.26-62), `src/RacingGame.Physics/VehicleSimulator.Readout.cs` (`ReadStepResult` l.53-66, seuil l.107), `src/RacingGame.Session/OpponentState.cs` (`SameAs` l.29, `From` l.38 et l.50). Le sous-agent ne cherche rien d'autre.
- Scénario à ajouter dans `src/RacingGame.Physics.Headless/AdversairesScenarios.cs`, enregistré dans `Program.cs` après les contrôles « adversaires : » (l.791-794) : « adversaires : feu stop » ; un adversaire mené par `ConstantDriver` à frein 0,5 ⇒ `BrakeLightOn` vrai, à frein 0 ⇒ faux, après 10 pas.
- Ne pas modifier les autres scénarios ni leurs seuils ; seule exception : une taille d'instantané figée (« instantané : session avec deux adversaires ») qui grandit du champ ajouté, à signaler. Empreinte changée = `Bloqué (échec : empreinte)`.
- Scénarios d'itération : `RG_ONLY=adversaires|instantané|parallél|collision`.
- Critère de sortie : ces contrôles verts ; « Acquis » : nom du champ et du contrôle.
