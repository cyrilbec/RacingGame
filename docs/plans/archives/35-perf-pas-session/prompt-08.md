# Prompt 08 — Revue

Modèle : Sonnet, thinking high

- Objectif et périmètre : relire `git diff main...HEAD` (hors `docs/plans/`).
- Points de relecture :
  - ordre des opérations flottantes et types inchangés dans le solveur ;
  - égalité au bit du pas léger et de `ReadFrame` ;
  - aucune allocation, aucune interface ni méthode virtuelle dans `VehicleSimulator.Step` ;
  - visibilité mémoire entre threads (`Volatile` / `Interlocked` autour des grappes, du journal et des compteurs) ;
  - adversaire défaillant ;
  - `Dispose` qui arrête les travailleurs ;
  - règles de `docs/ARCHITECTURE.md` (500 lignes par fichier, P/Invoke, verrous) ;
  - formule de `AccessReachMeters` comparée au code des accès.
- Corriger les erreurs trouvées, ou les signaler si la correction dépasse la revue.
- Scénarios intouchables : ne pas modifier `ParallelismeScenarios.cs`, `PasLegerScenarios.cs`, `AdversairesScenarios.cs`, `fingerprints/` ni leurs seuils.
- Scénarios d'itération : ceux des fichiers touchés par une correction ; fin de prompt : headless complet.
- Acquis proposés : corrections faites (fichier, nature) ou « aucune » ; réserves restantes.
- Critère de sortie : headless complet réussi, réserves listées.
