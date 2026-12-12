# Prompt 07 — Revue du diff

Modèle : Sonnet, thinking high (revue)

Contrats à lire : [contrat-affinite.md](contrat-affinite.md), [contrat-points.md](contrat-points.md).

- Objectif et périmètre : lire `git diff main...HEAD`. Vérifier : chaque appel à `ThreadAffinity` passe par une méthode `[Conditional("RG_THREAD_CHECKS")]` (aucun coût en build livré) ; aucun appel dans `PhysicsSession.Step`, le solveur (`RacingGame.Physics`) ni par pas dans une boucle chaude ; aucune allocation hors chemin d'échec ; `Record` et jamais `Assert` dans le rappel DSP ; élargissements justifiés ; `RG_THREAD_CHECKS` bien absent avec `ExportRelease` et `RgShippingBuild=true` ; aucun changement de `Host.Contract` ni des clients.
- Corriger les erreurs trouvées, ou les signaler si la correction dépasse la revue. Ne pas modifier `ThreadAffinityScenarios.cs` ni ses cas.
- Scénarios d'itération : `RG_ONLY=threads : affinité|Realtime|ContratHote` si du code change.
- Critère de sortie : Acquis : corrections faites (fichier, nature) ou « aucune ».
