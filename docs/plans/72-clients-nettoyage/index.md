# Chantier « clients-nettoyage » — index

Orchestrateur : Haiku, thinking low

Objectif : contrôles qui empêchent une règle de revenir dans Unreal ou l'import, parité mesurée par champ, publieurs unifiés sous `IFramePublisher`, contrat d'adaptateur documenté pour un troisième moteur.

## Prompt de lancement (à coller dans une nouvelle session)

> /launch-plan 72-clients-nettoyage

## Règles communes

- Démarre après la fusion des plans 68 à 71 (rebase au prompt 01).
- Aucune fonctionnalité ni champ nouveau ; un comportement qui change est un échec.
- Validation : exception au règlement de `AGENTS.md` ; chaque prompt itère sur ses `RG_ONLY` ; banc, suite complète et `verify-quick.ps1 -Client all` au prompt 05.

## Contrats figés

- [contrat-controles.md](contrat-controles.md) : jetons interdits côté Unreal et Python, contrôle des champs lus par Unreal.

## Acquis

- Aucun prompt fait pour l'instant.

## Prompts

- [Prompt 01 — Scénario « client Unreal sans règle »](prompt-01.md) — À faire
- [Prompt 02 — Champs consommés par Unreal](prompt-02.md) — À faire — dépend de 01
- [Prompt 03 — Publieurs existants sous IFramePublisher](prompt-03.md) — À faire — dépend de 01
- [Prompt 04 — Documentation, contrat d'adaptateur, étude versionnée](prompt-04.md) — À faire — dépend de 02, 03
- [Prompt 05 — Finalisation](prompt-05.md) — À faire — dépend de 04
