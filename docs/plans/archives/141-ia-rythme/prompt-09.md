# Prompt 09 — Revue

Modèle : Sonnet, thinking high (revue)

Contrats à lire : [contrat-ligne.md](contrat-ligne.md), [contrat-pilotes.md](contrat-pilotes.md), [contrat-scenarios.md](contrat-scenarios.md).

- **Objectif.** Relire `git diff origin/main...HEAD` (code seulement, sans `content/`) et corriger ce qui suit, ou le signaler :
  - erreurs de signe ou d'unité : facteur de rythme, écart et sensibilité ;
  - aléa : graine, flux, ordre des tirages ;
  - allocations ou entrées-sorties dans le pas ;
  - chemins non identiques au bit près sans style ou sans `BindsWetGrip` ;
  - exceptions d'entrée-sortie qui remontent de `AiLineSource` ;
  - fils : appels concurrents de `AiLineSource.Resolve`, et cache en mémoire sous verrou s'il est partagé ;
  - textes d'avertissement.
- **Règles.** Les scénarios et leurs seuils sont intouchables. Une correction de code s'accompagne d'un test qui échoue avant et réussit après.
- **Scénarios d'itération.**
  - `./tools/test.ps1 -Palier reference -Only IaRythme` ;
  - `-Palier unit -Only Style` ;
  - `-Palier unit -Only AiLineSource` ;
  - `-Palier unit,architecture`.
- **Critère de sortie.**
  - Corrections commitées, ou « aucune ».
  - Le compte rendu liste les points relevés et ce qui reste ouvert.
