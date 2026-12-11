# Prompt 04 — Brancher le sillage dans la session

Modèle : Sonnet, thinking high

Contrats à lire : [contrat-sillage.md](contrat-sillage.md).

- Objectif : calculer les sillages de toutes les voitures en phase série au début de chaque pas et les passer au joueur et aux adversaires, pas léger compris.
- Fichiers de départ : `src/RacingGame.Session/PhysicsSession.cs` (composition des adversaires ~77–86, `ApplyWind` ~105, pas du joueur ~379), `OpponentWorkers.cs` (`StepOpponent` ~168–185), `Contracts/IVehicleStepSource.cs` (`Advance` ~9), `Session/Replay/ReplayHeader.cs` (~35).
- Tableaux préalloués à la composition, ordre par indice, aucune lecture d’un état du pas courant. Mesurer `ComputeWakes` avec 32 voitures (ligne `~`) ; appliquer la sous-cadence du contrat si le seuil est dépassé.
- Appliquer la politique de révision et de rejeu de la décision 107 ; une session solo reste identique au bit près.
- Ne pas modifier les scénarios du Prompt 01 ni leurs seuils ; un seuil faux = `Bloqué (échec : …)`.
- Scénarios d’itération : `RG_ONLY=aérodynamique : sillage|adversaires parallèles|adversaires : charge|empreinte`. Banc temps réel obligatoire (boucle temps réel touchée) : 1 000 et 2 000 Hz avec 31 adversaires, `AVERT` confirmés au repos.
- Critère de sortie : déterminisme série/parallèle, 0 allocation, coût mesuré et verdicts de cadence.
