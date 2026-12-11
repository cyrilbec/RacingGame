---
name: write-plan
description: Écrit (ou met à jour) un plan de docs/plans/ dans un worktree dédié, découpé pour que l'exécution coûte le moins possible (Haiku par défaut, Sonnet pour le code délicat). Usage : /write-plan <chantier en quelques mots> ou /write-plan NN pour mettre à jour un plan existant.
---

# Écrire un plan

Session : **Sonnet, effort high** si une fiche `docs/plans/etudes/cadrage-<chantier>.md` au statut « décidé » existe ; **Opus, effort medium** seulement sans fiche décidée ou pour un choix de modélisation encore ouvert. La session réfléchit et rédige ; elle ne code pas, ne lance ni build ni Godot. Format et règles : `docs/plans/README.md`, sections « Structure », « Budget de tokens » et « Conventions », et `docs/plans/_modele/`.

## 1. Worktree

L'arbre principal peut porter un autre chantier en cours : ne jamais y écrire.

- Avant toute création de worktree : `git fetch origin` (le `main` local n'est jamais la base).
- Nouveau plan : `NN` = `python -I tools/check_plans.py --next-number` (toutes les branches locales et `origin/main`, après le fetch). Puis `git worktree add ../RacingGame-plan-NN -b feature/<chantier> origin/main`.
- Mise à jour d'un plan actif : `git worktree add ../RacingGame-plan-NN-maj -b plan/NN-maj feature/<chantier>`.
- Tout le travail se fait dans ce worktree, par chemins absolus. Si la branche existe déjà, s'arrêter et demander.

## 2. Cadrer sans explorer soi-même

L'exploration du dépôt est ce qui coûte le plus dans une session Opus.

- Information de conception manquante (but, véhicule, circuit, ressenti visé) : question courte à l'utilisateur.
- Recherche dans le code : sous-agent `Explore`, `model: haiku`, un par question indépendante (en parallèle), consigne « conclusion en 10 lignes : fichiers, symboles, lignes ~n, conventions de signe et d'unités ; pas d'extrait de code ». Lire soi-même seulement les quelques plages que la conception exige.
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
- **Un concept par prompt**, une à trois classes, fichiers de départ avec symboles et lignes : le sous-agent ne cherche rien d'autre.
- **Pas de délégation dans un prompt** : un sous-agent ne lance pas de sous-agent. Ce qui dépasse le modèle du prompt passe par l'escalade de l'orchestrateur.

## 5. Choisir le modèle de chaque prompt

Écrire la ligne au format exact contrôlé par `check_plans.py` : `Modèle : <Haiku|Sonnet|Opus>, thinking <niveau>`.

| Travail | Modèle |
|---|---|
| Données, manifeste, plomberie, doc, finalisation, code suivant un contrat complet ou un modèle existant, faire passer des tests écrits | Haiku, thinking low (medium si plusieurs fichiers) |
| Écrire les tests et valeurs attendues, mathématiques à poser, débogage numérique, égalité au bit, raisonnement sur plusieurs modules | Sonnet, thinking medium (high si la cause d'un écart sera à chercher) |
| Revue du diff de la branche (plan physique ou FFB) | Sonnet, thinking high ; Opus seulement avec justification sur la ligne `Modèle` |

**Haiku si** le prompt a : fichiers de départ avec symboles et lignes, formules ou pseudo-code écrits, cas numériques attendus, scénarios `RG_ONLY` nommés, aucun choix laissé ouvert. Ce qui empêche Haiku se retire en complétant le contrat, pas en montant de modèle. Un Sonnet justifié l'écrit entre parenthèses sur sa ligne (`Modèle : Sonnet, thinking medium (débogage numérique)`) ; `check_plans.py` avertit au-delà de la moitié de Sonnet/Opus non justifiés.

Partir du cran le plus bas plausible : l'escalade de `/launch-plan` rattrape l'erreur pour un cran d'effort. Un prompt Haiku qui échouerait à coup sûr coûte plus cher qu'un Sonnet direct : dans le doute entre les deux sur du calcul, Sonnet.

Plan qui touche la physique ou le FFB : avant-dernier prompt « Revue », `Modèle : Sonnet, thinking high (revue)` (lit `git diff main...HEAD`, corrige les erreurs de signe et d'unité ou les signale, scénarios intouchables). Prompt qui change le ressenti : le noter `— essai en jeu` dans la liste.

## 6. Rédiger, contrôler, rendre

1. Ordre : `contexte.md` (prose de conception, sources, décisions), contrats, prompts, index en dernier.
2. `python -I tools/check_plans.py` depuis le worktree : zéro erreur, avertissements traités ou justifiés.
3. Commit avec chemins explicites : `docs(plan NN): création du plan <chantier>` (ou `docs(plan NN): mise à jour`).
4. Retirer le worktree (`./tools/worktree-remove.ps1 -Path ../RacingGame-plan-NN`) ; la branche reste. Mise à jour : `feature/<chantier>` est souvent ouverte dans un autre worktree (`git worktree list`), où elle seule peut recevoir la fusion. Ne pas la fusionner soi-même : donner à l'utilisateur la commande `git merge --no-ff plan/NN-maj` à lancer dans ce worktree une fois son arbre propre (`git status` vide), ou la lancer sur sa demande explicite.

Compte rendu, 5 lignes au plus : branche et commit ; nombre de prompts par modèle (Haiku / Sonnet / Opus) ; contrôles ; questions ouvertes ; lancement : session `Haiku, thinking low`, `/launch-plan NN-<chantier>`.
