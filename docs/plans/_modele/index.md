# Chantier « <nom> » — index

Orchestrateur : Haiku, thinking low

Objectif : <résultat attendu, deux lignes au plus ; le détail va dans contexte.md>.

## Prompt de lancement (à coller dans une nouvelle session)

> Orchestre le plan `docs/plans/NN-<chantier>/index.md` sur la branche `feature/<chantier>` : lance chaque prompt « À faire » dans l'ordre de la liste `## Prompts`, chacun dans un sous-agent au modèle de sa ligne `Modèle`. Lis seulement cet index ; `AGENTS.md` fait foi.

## Règles communes

- <Spécificité du chantier, 5 lignes au plus ; ne pas recopier AGENTS.md>.
- Validation (`verify-quick`) seulement au dernier prompt du plan ; les autres lancent leurs scénarios ciblés (`RG_ONLY`).

## Contrats figés

- [contrat-<sujet>.md](contrat-<sujet>.md) : <une ligne de résumé>. Index : 4 096 octets au plus, contrats dans leurs fichiers (voir `docs/plans/README.md`).

## Acquis

- Aucun prompt fait pour l'instant.

## Prompts

- [Prompt 01 — <Titre>](prompt-01.md) — À faire
- [Prompt 02 — <Titre>](prompt-02.md) — À faire — après prompt 01
