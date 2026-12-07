---
name: write-plan
description: Écrit (ou met à jour) un plan de docs/plans/ dans un worktree dédié, découpé pour que l'exécution coûte le moins possible (Haiku par défaut, Sonnet pour le code délicat). Usage : /write-plan <chantier en quelques mots> ou /write-plan NN pour mettre à jour un plan existant.
---

# Écrire un plan

Session de cadrage : **Opus, effort medium** (high seulement pour un choix de modélisation difficile). Opus réfléchit et rédige ; il ne code pas, ne lance ni build ni Godot. Format et règles : `docs/plans/README.md` (le lire en entier) et `docs/plans/_modele/`.

## 1. Worktree

L'arbre principal peut porter un autre chantier en cours : ne jamais y écrire.

- Avant toute création de worktree : `git fetch origin` (le `main` local n'est jamais la base).
- Nouveau plan : `NN` = plus grand numéro de `docs/plans/` et `docs/plans/archives/` sur **toutes les branches locales** et `origin/main`, plus un : un plan actif vit sur sa branche de chantier, pas sur `main`. PowerShell : `git for-each-ref --format='%(refname:short)' refs/heads | ForEach-Object { git ls-tree --name-only $_ docs/plans/ docs/plans/archives/ }`, puis le même `git ls-tree` sur `origin/main`, garder les noms `NN-…`, prendre le maximum. Puis `git worktree add ../RacingGame-plan-NN -b feature/<chantier> origin/main`.
- Mise à jour d'un plan actif : `git worktree add ../RacingGame-plan-NN-maj -b plan/NN-maj feature/<chantier>`.
- Tout le travail se fait dans ce worktree, par chemins absolus. Si la branche existe déjà, s'arrêter et demander.

## 2. Cadrer sans explorer soi-même

L'exploration du dépôt est ce qui coûte le plus dans une session Opus.

- Information de conception manquante (but, véhicule, circuit, ressenti visé) : question courte à l'utilisateur.
- Recherche dans le code : sous-agent `Explore`, `model: haiku`, un par question indépendante (en parallèle), consigne « conclusion en 10 lignes : fichiers, symboles, lignes ~n, conventions de signe et d'unités ; pas d'extrait de code ». Lire soi-même seulement les quelques plages que la conception exige.
- Mesure de référence nécessaire (valeurs actuelles, seuils) : ne pas la lancer ; en faire le prompt 01 (Haiku si le scénario existe, Sonnet sinon). Si le choix de solution en dépend, le plan s'arrête à ce prompt de mesure et reprend le choix (étape 3) avec ses résultats.

## 3. Choisir la solution et challenger la demande

Avant tout découpage. Une demande décrit souvent une solution ; le plan doit servir le besoin. Effort proportionné : petit chantier (≤ 3 prompts, sans choix de modèle physique) → étapes A et D en quelques lignes ; sinon, tout.

**A. Fiche de cadrage** (une question groupée à l'utilisateur, `AskUserQuestion`, options proposées à partir de ce que la session a compris ; ne demander que ce qui manque) :
- **Symptôme** : ce qui ne va pas aujourd'hui, en jeu ou en chiffres (« le volant est mort en entrée de virage lent », pas « ajouter X »).
- **Réussi si** : un critère mesurable (scénario, valeur, tolérance) **et** un essai en jeu (voiture, circuit, manœuvre, ce qui doit se sentir).
- **Priorité** quand ils s'opposent : fidélité physique, ressenti, coût CPU, durée du chantier.
- **Hors périmètre** : ce qu'on s'interdit de toucher ou de traiter maintenant.

**B. Remonter au besoin.** Demander « pourquoi ? » jusqu'au symptôme (deux ou trois fois suffit). Vérifier par un Explore Haiku ce que le code fait déjà. Trois questions : le problème est-il mesuré ? que se passe-t-il si on ne fait rien ? quel est le plus petit changement qui permettrait de juger ?

**C. Options.** Deux ou trois, toujours dont : la plus simple qui pourrait suffire ; la demande telle quelle ; la référence du domaine (modèle utilisé en simulation ou en dynamique du véhicule, source citée : publication, ouvrage, documentation ; recherche web `standard` si la connaissance ne suffit pas).
- **Critères éliminatoires** d'abord : « Règles » de `docs/ARCHITECTURE.md`, physique pure (pas d'effet synthétique), tenue à 2 000 Hz et du FFB temps réel, identique au bit sans le nouveau bloc de manifeste. Une option qui en viole un est écartée, sans plus.
- **Comparaison** des survivantes sur les seuls critères qui les départagent, avec la priorité de la fiche : gain attendu sur le critère « réussi si », coût du plan (prompts, part Sonnet), risque (inconnues, scénarios menacés), réversibilité.
- **Inconnue décisive** (une mesure ou un essai changerait le choix) : ne pas trancher au jugé ; le plan commence par l'expérience la moins chère qui départage (mesure, prototype jetable derrière un drapeau), puis reprend ce choix.

**D. Décider avec l'utilisateur**, avant de rédiger : besoin reformulé, objections, tableau des options (une ligne chacune), recommandation et ce qu'elle laisse de côté. Attendre sa décision ; ne pas rédiger le plan d'une option qu'il n'a pas choisie.

**E. Pré-mortem** sur l'option retenue : « plan fini, résultat décevant : pourquoi ? ». Chaque cause plausible devient un critère de sortie, un scénario, un prompt de mesure ou un `— essai en jeu`. Préférer un découpage dont le premier incrément se teste en jeu tôt.

Consigner dans `contexte.md` : la fiche, l'option retenue, les options écartées et pourquoi. Le critère « réussi si » devient le critère de sortie du plan et l'essai en jeu de la finalisation.

Challenger ne veut pas dire refuser : une objection s'appuie sur un fait (mesure, code, coût, source) et propose une alternative. Si la demande tient, le dire en une ligne et avancer.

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

Partir du cran le plus bas plausible : l'escalade de `/launch-plan` rattrape l'erreur pour un cran d'effort. Un prompt Haiku qui échouerait à coup sûr coûte plus cher qu'un Sonnet direct : dans le doute entre les deux sur du calcul, Sonnet.

Plan qui touche la physique ou le FFB : avant-dernier prompt « Revue » (lit `git diff main...HEAD`, corrige les erreurs de signe et d'unité ou les signale, scénarios intouchables). Prompt qui change le ressenti : le noter `— essai en jeu` dans la liste.

## 6. Rédiger, contrôler, rendre

1. Ordre : `contexte.md` (prose de conception, sources, décisions), contrats, prompts, index en dernier.
2. `python -I tools/check_plans.py` depuis le worktree : zéro erreur, avertissements traités ou justifiés.
3. Commit avec chemins explicites : `docs(plan NN): création du plan <chantier>` (ou `docs(plan NN): mise à jour`).
4. Retirer le worktree (`./tools/worktree-remove.ps1 -Path ../RacingGame-plan-NN`) ; la branche reste. Mise à jour : `feature/<chantier>` est souvent ouverte dans un autre worktree (`git worktree list`), où elle seule peut recevoir la fusion. Ne pas la fusionner soi-même : donner à l'utilisateur la commande `git merge --no-ff plan/NN-maj` à lancer dans ce worktree une fois son arbre propre (`git status` vide), ou la lancer sur sa demande explicite.

Compte rendu, 5 lignes au plus : branche et commit ; nombre de prompts par modèle (Haiku / Sonnet / Opus) ; contrôles ; questions ouvertes ; lancement : session `Haiku, thinking low`, `/launch-plan NN-<chantier>`.
