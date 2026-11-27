# Chantier « <nom> » — plan par prompts

Orchestrateur : Sonnet, thinking medium

Objectif : <résultat attendu, en une ou deux phrases>.

<!-- Facultatif : texte à coller tel quel dans une nouvelle session, avant le premier prompt. -->
## Prompt de lancement (à coller dans une nouvelle session)

> Exécute le prompt en cours (premier prompt « À faire ») du plan `docs/plans/NN-<chantier>.md`, sur la branche `feature/<chantier>`.

## Faits établis (<date>)

- <fait vérifié, avec sa source>.

## Règles communes (à inclure dans chaque prompt)

- Lire uniquement le prompt en cours, ses contrats d'interface et ces règles.
- Validation : `./tools/verify-quick.ps1 -HeadlessOnly` en fin de prompt.
- Commit intermédiaire sur `feature/<chantier>`, chemins explicites.

## Contrats figés

- <interface, format ou comportement qui ne change pas d'un prompt à l'autre>.

## Prompt 01 — <Titre> — À faire

Modèle : Sonnet, thinking medium (<raison si Opus>).

- <Objectif, périmètre, critère de sortie>.

## Prompt 02 — <Titre> — À faire

Modèle : Haiku, thinking low.

- <Objectif, périmètre, critère de sortie>.

## Décisions

- <Décision prise pendant le chantier, avec la date et la raison>.
