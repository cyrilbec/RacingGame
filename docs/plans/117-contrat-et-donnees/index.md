# Chantier « contrat-et-donnees » — index

Orchestrateur : Haiku, thinking low

Objectif : politique d'évolution du contrat écrite et surface publique suivie par `PublicApiAnalyzers` ; constantes en miroir vérifiées contre leur source ; chaque JSON de `content/` versionné, décrit par un schéma et validé par `verify-quick`.

## Prompt de lancement (à coller dans une nouvelle session)

> /launch-plan 117-contrat-et-donnees

## Règles communes

- Prérequis : plan 118 (hôte modulaire) fusionné dans `main` ; le prompt 01 fusionne `origin/main` et s'arrête sinon.
- Deux phases. Phase 1 (01, 02, 04) : lançable tout de suite. Phase 2 (03, 05 à 10) : seulement quand aucune autre branche ni aucun worktree n'a de changement en cours sur `content/**/*.json` ni sur `src/RacingGame.Host.Contract*` ; les prompts 03 et 05 le vérifient et s'arrêtent sinon.
- Aucune valeur de contenu ni de constante changée ; empreinte du solveur inchangée ; aucun changement de l'API C ni du C++ ou de l'import Unreal.
- Scénarios intouchables une fois écrits : `ContratDeprecationsScenarios.cs`, `ConstantesSourceUniqueScenarios.cs`, `ContenuVersionScenarios.cs` ; un schéma ne se relâche pas sans être noté dans « Acquis ».
- Validation : exception à `AGENTS.md` ; `RG_ONLY` ou validateur Python à chaque prompt, suite complète aux prompts 05 et 09, `verify-quick` au dernier.

## Contrats figés

- [contrat-politique.md](contrat-politique.md) : règles d'évolution du contrat (additif, versions, retrait).
- [contrat-surface.md](contrat-surface.md) : `PublicApiAnalyzers`, fichiers `PublicAPI.*.txt`, scénario « contrat : dépréciations ».
- [contrat-constantes.md](contrat-constantes.md) : inventaire des miroirs, scénario « constantes : source unique ».
- [contrat-contenu.md](contrat-contenu.md) : inventaire, champ `version`, `ContentVersion.Read`, schémas, `validate_content.py`.

## Acquis

- Aucun prompt fait pour l'instant.

## Prompts

- [Prompt 01 — Prérequis et inventaires](prompt-01.md) — À faire
- [Prompt 02 — Politique d'évolution et README de l'hôte](prompt-02.md) — À faire — dépend de 01
- [Prompt 04 — Constantes : source unique](prompt-04.md) — À faire — dépend de 01 — fin de phase 1
- [Prompt 03 — Suivi de surface publique du contrat](prompt-03.md) — À faire — dépend de 02 — phase 2
- [Prompt 05 — Version dans chaque JSON de contenu](prompt-05.md) — À faire — dépend de 01 — phase 2
- [Prompt 06 — Validateur générique et schémas des fichiers uniques](prompt-06.md) — À faire — dépend de 05
- [Prompt 07 — Schémas des spéciales (1/2)](prompt-07.md) — À faire — dépend de 06
- [Prompt 08 — Schémas des spéciales (2/2)](prompt-08.md) — À faire — dépend de 07
- [Prompt 09 — Version exigée et branchement du validateur](prompt-09.md) — À faire — dépend de 08
- [Prompt 10 — Finalisation](prompt-10.md) — À faire — dépend de 03, 04, 09
