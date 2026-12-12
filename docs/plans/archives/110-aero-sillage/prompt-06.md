# Prompt 06 — Advecter le vent par voiture

Modèle : Sonnet, thinking low

Contrats à lire : [contrat-vol-vent.md](contrat-vol-vent.md).

- Objectif : ajouter `WindModel.EvaluateAt` et donner à chaque voiture le vent de sa position, au lieu d’un vecteur commun.
- Fichiers de départ : `src/RacingGame.Physics/Weather/WindModel.cs` (`Evaluate` ~32), `src/RacingGame.Session/PhysicsSession.cs` (`ConfigureWind` ~103, `ApplyWind` ~105–111).
- Position lue dans l’état du pas précédent, ordre par indice, 0 allocation. Ne pas modifier les scénarios du Prompt 01 ni leurs seuils ; un seuil faux = `Bloqué (échec : …)`.
- Scénarios d’itération : `RG_ONLY=vent|aérodynamique`.
- Critère de sortie : cas d’advection verts ; voiture à l’origine identique ; écarts éventuels des scénarios de vent existants justifiés par le décalage de phase.
