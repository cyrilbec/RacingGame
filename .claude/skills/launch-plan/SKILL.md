---
name: launch-plan
description: Implémente un plan de docs/plans/ en lançant chaque prompt « À faire » dans un sous-agent du modèle de sa ligne Modèle. Usage : /launch-plan <NN-chantier>. Gère la branche, la fin de prompt et la finalisation.
---

# Lancer un plan

Argument : le dossier du plan, par exemple `16-essais-hors-piste` (ou `16`). Si absent ou ambigu, lister `docs/plans/*/` et demander lequel.

Ce skill est l'orchestrateur décrit dans `docs/plans/README.md`. Il tourne en `Haiku, thinking low`, ne code pas et ne valide pas lui-même. Il ne lit ni les prompts ni les contrats : seulement l'index.

## 1. Préparer

1. Lire `docs/plans/<plan>/index.md` seulement. Vérifier la ligne `Orchestrateur : Haiku, thinking low` ; sinon, signaler l'ancien format et s'arrêter.
2. Lister la section `## Prompts` : prompts « À faire », dans l'ordre, avec leurs dépendances.
3. Branche : `feature/<chantier>` depuis `main` à jour, ou la reprendre si elle existe. Ne jamais travailler sur `main`. Si la branche courante n'est pas celle du plan et contient des changements en cours d'un autre agent, ne pas basculer : signaler et s'arrêter.

## 2. Lancer chaque prompt

Pour chaque prompt « À faire », dans l'ordre de la liste :

- Lire sa ligne `Modèle` (dans son fichier `prompt-NN.md`, ou dans la liste si elle y est recopiée) : modèle et effort.
- Lancer un sous-agent (Agent) avec `model` = ce modèle (haiku, sonnet ou opus) et `effort` = ce niveau. Le prompt du sous-agent, autonome, contient :
  - les chemins exacts : `docs/plans/<plan>/index.md`, `docs/plans/<plan>/prompt-NN.md` et les `contrat-*.md` cités par ce prompt ; rien d'autre à lire ;
  - la branche, et l'instruction de suivre `AGENTS.md` et `CLAUDE.md` ;
  - la consigne : exécuter le prompt, puis faire la fin de prompt de `docs/plans/README.md` (mettre le prompt `Fait` dans l'index, commit avec chemins explicites, `python -I tools/check_plans.py`) ;
  - la validation autorisée : scénarios ciblés `RG_ONLY` seulement, sauf pour le dernier prompt du plan ;
  - le compte rendu : 5 lignes au plus.
- Attendre le compte rendu. Sous-agents en séquence par défaut ; en parallèle seulement si la liste l'indique et si `CLAUDE.md` l'autorise.

## 3. Bloqué ou en échec

- Un sous-agent qui bute : relancer ce prompt avec un cran d'effort de plus, puis un modèle de plus, après deux échecs sur le même point.
- Erreur d'un test de validation (`RG_ONLY`, headless, `verify-quick`) : le sous-agent du prompt corrige lui-même au plus deux fois. Si l'erreur persiste après ces deux itérations de correction, déléguer la correction à un sous-agent plus puissant, sans reprendre le prompt complet :
  - Modèle : un cran au-dessus du modèle du prompt. `haiku` → `sonnet` ; `sonnet` → `opus` ; `opus` → `opus` avec un effort plus élevé. Ne jamais monter à `opus` pour une correction qu'un `sonnet` peut traiter seul.
  - Effort : estimé d'après l'erreur. Seuil, nom de scénario, faute de frappe ou fichier manquant : `medium`. Comportement physique ou régression touchant un autre scénario : `high`. Toujours en échec avec `high` : `xhigh` sur `opus`.
  - Le prompt du sous-agent contient : le chemin de `prompt-NN.md` et des `contrat-*.md` cités, la sortie d'erreur filtrée (pas le log complet), un résumé des deux tentatives précédentes (fichiers touchés, hypothèse écartée), la commande de validation à relancer, et la consigne de ne corriger que l'erreur.
  - Le compte rendu du correcteur indique le modèle et l'effort utilisés. Si la correction échoue aussi, s'arrêter et signaler.
- Prompt bloquant dont dépendent les suivants : s'arrêter et signaler ce qui bloque. Les prompts indépendants peuvent continuer.
- Ne jamais marquer `Fait` un prompt non validé.

## 4. Finalisation

Quand tous les prompts sont `Fait`, le dernier prompt du plan (finalisation) a déjà lancé la validation complète `./tools/verify-quick.ps1`. Ne pas la relancer : lire son compte rendu, et vérifier avant de continuer :

1. `python -I tools/check_plans.py` sans erreur, et le compte rendu du dernier prompt indique `verify-quick` complet passé (sinon corriger ou signaler).
2. Archiver le plan : `git mv docs/plans/<plan> docs/plans/archives/`, liens corrigés, commit.
3. Demander à l'utilisateur de tester la branche en jeu, en indiquant quoi tester et comment la lancer. Attendre sa réponse.
4. Sur son accord explicite seulement : merger dans `main` avec `git merge --no-ff feature/<chantier>` depuis `main` à jour. Si l'utilisateur demande des corrections, les faire sur la branche et reprendre à l'étape 3.

## Compte rendu final

5 lignes au plus : prompts lancés et statut de chacun ; contrôles et résultats (échecs compris) ; ce qui reste à tester en jeu ; branche et commit de merge si fait ; écarts au plan.
