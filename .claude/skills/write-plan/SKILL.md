---
name: write-plan
description: Écrit (ou met à jour) un plan de docs/plans/ dans un worktree dédié, découpé pour que l'exécution coûte le moins possible (6 à 10 prompts, modèle au plus bas qui suffit). Usage : /write-plan <chantier en quelques mots> ou /write-plan NN pour mettre à jour un plan existant.
---

# Écrire un plan

Session : **Sonnet, effort high** si une fiche `docs/plans/etudes/cadrage-<chantier>.md` au statut « décidé » existe ; **Opus, effort medium** seulement sans fiche décidée ou pour un choix de modélisation encore ouvert. La session réfléchit et rédige ; elle ne code pas, ne lance ni build ni Godot. Format : `docs/plans/README.md` et `docs/plans/_modele/` ; ce skill est la seule source du découpage et du choix des modèles.

## 0. Juste à temps

Un plan ne s'écrit que s'il sera lancé ensuite : ses fichiers de départ se périment dès qu'un autre plan touche les mêmes fichiers. `python -I tools/check_plans.py` avertit au-delà de 2 plans actifs sans prompt `Fait` : dans ce cas, s'arrêter et proposer de lancer un plan existant ; le nouveau chantier reste une fiche de cadrage décidée. Un plan qui dépend d'un autre non encore fusionné ne s'écrit pas.

## 1. Worktree

L'arbre principal peut porter un autre chantier en cours : ne jamais y écrire.

- Avant toute création de worktree : `git fetch origin` (le `main` local n'est jamais la base).
- Nouveau plan : `NN` = `python -I tools/check_plans.py --next-number` (toutes les branches locales et `origin/main`, après le fetch). Puis `git worktree add ../RacingGame-plan-NN -b feature/<chantier> origin/main`.
- Mise à jour d'un plan actif : `git worktree add ../RacingGame-plan-NN-maj -b plan/NN-maj feature/<chantier>`.
- Tout le travail se fait dans ce worktree, par chemins absolus. Si la branche existe déjà, s'arrêter et demander.

## 2. Cadrer sans explorer soi-même

L'exploration du dépôt est ce qui coûte le plus dans une session Opus.

- Information de conception manquante (but, véhicule, circuit, ressenti visé) : question courte à l'utilisateur.
- Point de départ : la section « État existant » de la fiche de cadrage. N'explorer que ce qu'elle ne couvre pas, et vérifier ses symboles par grep plutôt que de relancer une exploration.
- Recherche dans le code restante : sous-agent `Explore`, `model: haiku`, un par question indépendante (en parallèle), consigne « conclusion en 10 lignes : fichiers, symboles, conventions de signe et d'unités ; pas d'extrait de code ». Pas de sous-agent pour moins de trois recherches. Lire soi-même seulement les quelques plages que la conception exige.
- Mesure de référence nécessaire (valeurs actuelles, seuils) : ne pas la lancer ; en faire le prompt 01 (Haiku si le scénario existe, Sonnet sinon). Si le choix de solution en dépend, le plan s'arrête à ce prompt de mesure et reprend le choix (étape 3) avec ses résultats.

## 3. Reprendre le cadrage

Le cadrage (symptôme, « réussi si », options, décision, pré-mortem) a une seule source : `.claude/skills/cadrage-plan/SKILL.md`. Ne pas le refaire ici.

- **Fiche décidée** (`docs/plans/etudes/cadrage-<chantier>.md`, statut « décidé ») : la lire, ne reposer aucune de ses questions. `contexte.md` la cite par un lien et n'ajoute que les décisions de découpage ; ne pas la recopier. Ses « Questions ouvertes » se posent en une seule `AskUserQuestion` si elles bloquent le découpage.
- **Fiche absente ou en attente** : petit chantier (≤ 3 prompts, sans choix de modèle physique) → symptôme, « réussi si » et décision en une question groupée, consignés dans `contexte.md`. Sinon, s'arrêter et proposer `/cadrage-plan <chantier>` (session Sonnet), puis `/write-plan` sur la fiche décidée.
- Mesure dont dépend le choix : le plan s'arrête au prompt de mesure (étape 2) ; le choix se reprend dans la fiche avec ses résultats.

Le « réussi si » de la fiche devient le critère de sortie du plan et l'essai en jeu de la finalisation. Chaque cause du pré-mortem devient un critère de sortie, un scénario, un prompt de mesure ou un `— essai en jeu`.

## 4. Rendre les prompts exécutables par Haiku

La difficulté se retire ici, une fois, plutôt qu'à chaque tentative d'exécution.

- **Contrats complets** : signatures, formules écrites, conventions de signe et d'unités, pseudo-code des algorithmes, cas numériques de référence (« entrée → sortie à ε près »). Rien à déduire.
- **Tests d'abord** : pour une fonctionnalité de calcul, un prompt écrit les scénarios headless avec leurs valeurs attendues (ils échouent tant que le code manque : le harnais headless n'a pas d'état « en attente ») ; les prompts suivants n'ont qu'à les faire passer.
- **Scénarios intouchables** : un prompt d'implémentation l'écrit dans son corps : « ne pas modifier `<fichiers de scénarios>` ni leurs seuils ; un seuil faux = `Bloqué (échec : …)` ».
- **Un concept par prompt**, une à trois classes, fichiers de départ cités par chemin et symbole (`Classe.Méthode`), **jamais par numéro de ligne** : les lignes se périment, un symbole se retrouve par grep. Le sous-agent ne cherche rien d'autre.
- **6 à 10 prompts** (`check_plans.py` avertit au-delà de 10) : chaque sous-agent repart à froid, un petit prompt paie ce coût fixe pour peu de travail. Données, manifeste et doc d'un concept vont dans le prompt de code de ce concept ; la doc générale va dans la finalisation.
- **Pas de délégation dans un prompt** : un sous-agent ne lance pas de sous-agent. Ce qui dépasse le modèle du prompt passe par l'escalade de l'orchestrateur.

## 5. Choisir le modèle de chaque prompt

Écrire la ligne au format exact contrôlé par `check_plans.py` : `Modèle : <Haiku|Sonnet|Opus>, thinking <niveau>`.

| Travail | Modèle |
|---|---|
| Docs, renommages, données, finalisation | Haiku, thinking low |
| Plomberie suivant un contrat précis (configuration, schéma, option), faire passer des tests écrits dans un seul module | Haiku, thinking medium |
| Code borné sur plusieurs fichiers dont le prompt donne les points d'entrée | Sonnet, thinking low |
| Solveur ou comportement physique existant modifié, tests et valeurs attendues à écrire, mathématiques à poser | Sonnet, thinking medium |
| Invariant fin au cœur du prompt (égalité au bit, déterminisme, 0 allocation dans le pas), débogage numérique, revue du diff | Sonnet, thinking high (raison entre parenthèses) |
| Choix d'architecture resté ouvert | Opus, avec justification sur la ligne |

**Haiku si** le prompt a : fichiers de départ avec symboles, formules ou pseudo-code écrits, cas numériques attendus, tests ciblés (`-Only`) nommés, aucun choix laissé ouvert. Ce qui empêche Haiku se retire en complétant le contrat, pas en montant de modèle. Pour du code physique, Sonnet medium est le point de départ normal, sans justification. `check_plans.py` avertit pour tout Sonnet high ou plus sans raison entre parenthèses (`Modèle : Sonnet, thinking high (égalité au bit)`) ; Opus sans raison est une erreur.

Partir du cran le plus bas plausible : l'escalade de `/launch-plan` rattrape l'erreur pour un cran d'effort. Un prompt Haiku qui échouerait à coup sûr coûte plus cher qu'un Sonnet direct : dans le doute entre les deux sur du calcul, Sonnet.

Plan qui touche la physique ou le FFB : avant-dernier prompt « Revue », `Modèle : Sonnet, thinking high (revue)` (lit `git diff main...HEAD`, corrige les erreurs de signe et d'unité ou les signale, scénarios intouchables). Prompt qui change le ressenti : le noter `— essai en jeu` dans la liste.

## 6. Rédiger, contrôler, rendre

1. Ordre : `contexte.md` (prose de conception, sources, décisions), contrats, prompts, index en dernier.
2. `python -I tools/check_plans.py` depuis le worktree : zéro erreur, avertissements traités ou justifiés.
3. Commit avec chemins explicites : `docs(plan NN): création du plan <chantier>` (ou `docs(plan NN): mise à jour`).
4. Retirer le worktree (`./tools/worktree-remove.ps1 -Path ../RacingGame-plan-NN`) ; la branche reste. Mise à jour : `feature/<chantier>` est souvent ouverte dans un autre worktree (`git worktree list`), où elle seule peut recevoir la fusion. Ne pas la fusionner soi-même : donner à l'utilisateur la commande `git merge --no-ff plan/NN-maj` à lancer dans ce worktree une fois son arbre propre (`git status` vide), ou la lancer sur sa demande explicite.

Compte rendu, 5 lignes au plus : branche et commit ; nombre de prompts par modèle (Haiku / Sonnet / Opus) ; contrôles ; questions ouvertes ; lancement : session `Haiku, thinking low`, `/launch-plan NN-<chantier>`.
