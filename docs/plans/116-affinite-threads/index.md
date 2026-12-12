# Chantier « affinite-threads » — index

Orchestrateur : Haiku, thinking low

Objectif : rôles de thread déclarés au démarrage de chaque thread et assertions d'affinité aux points d'entrée (session, contrôles, FFB, DirectInput, DSP, hôte), actives en développement et dans la suite headless, absentes du build livré ; scénario « threads : affinité » négatif par rôle.

## Prompt de lancement (à coller dans une nouvelle session)

> /launch-plan 116-affinite-threads

## Règles communes

- Indépendant des plans 117 (contrat et données) et 118 (hôte modulaire) ; si 118 est fusionné avant le prompt 05, l'assertion `Main` va aussi dans la boucle des modules (prompt 05).
- Scénario intouchable une fois écrit : `ThreadAffinityScenarios.cs` et ses cas ; un point légitimement appelé depuis un autre rôle s'élargit, l'assertion ne se retire pas.
- Aucun appel dans `PhysicsSession.Step` ni le solveur ; aucune allocation ; aucun changement de `Host.Contract` ni des clients.
- Validation : exception à `AGENTS.md` ; `RG_ONLY` à chaque prompt, suite complète et banc au prompt 06, `verify-quick` au dernier.

## Contrats figés

- [contrat-affinite.md](contrat-affinite.md) : symbole `RG_THREAD_CHECKS`, `ThreadAffinity`, `ThreadRole`, règles.
- [contrat-points.md](contrat-points.md) : déclarations de rôle, assertions par méthode, élargissement, cas du scénario.

## Acquis

- Aucun prompt fait pour l'instant.

## Prompts

- [Prompt 01 — Utilitaire d'affinité, symbole et scénario de base](prompt-01.md) — À faire
- [Prompt 02 — Scénarios négatifs par rôle](prompt-02.md) — À faire — dépend de 01
- [Prompt 03 — Déclaration des rôles au démarrage des threads](prompt-03.md) — À faire — dépend de 02
- [Prompt 04 — Assertions de la session et des contrôles](prompt-04.md) — À faire — dépend de 03
- [Prompt 05 — Assertions de l'hôte](prompt-05.md) — À faire — dépend de 04
- [Prompt 06 — Suite complète, build livré et banc](prompt-06.md) — À faire — dépend de 05
- [Prompt 07 — Revue du diff](prompt-07.md) — À faire — dépend de 06
- [Prompt 08 — Finalisation](prompt-08.md) — À faire — dépend de 07 — essai en jeu
