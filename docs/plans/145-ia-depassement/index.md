# Chantier « ia-depassement » — index

Orchestrateur : Haiku, thinking low

Objectif : les IA dépassent une voiture lente sans rester bloquées derrière elle (C1 du plan 142 passe).

## Prompt de lancement (à coller dans une nouvelle session)

> /launch-plan 145-ia-depassement

## Règles communes

- Branche `feature/ia-depassement`, partie de `feature/ia-finition` (pas de `main`) ; fusion dans `feature/ia-finition` après essai en jeu.
- Validation : `-Palier unit,architecture` et les scénarios nommés avec `-Only` ; pas de palier `reference` entier.

## Contrats figés

- [contrat-scenario.md](contrat-scenario.md) : scénario D1 « VoitureLente », mesures, seuils et compteurs.

## Acquis

- Aucun prompt fait pour l'instant.

## Prompts

- [Prompt 01 — Scénario D1 et diagnostic](prompt-01.md) — À faire
- [Prompt 02 — Les attaques aboutissent](prompt-02.md) — À faire — dépend de 01 — essai en jeu
- [Prompt 03 — Marge latérale retirée une seule fois, puis C1](prompt-03.md) — À faire — dépend de 02
- [Prompt 04 — Revue](prompt-04.md) — À faire — dépend de 03
- [Prompt 05 — Finalisation](prompt-05.md) — À faire — dépend de 04
