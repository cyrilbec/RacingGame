---
name: write-plan
description: Écrit (ou met à jour) un plan de docs/plans/ dans un worktree dédié, découpé pour que l'exécution coûte le moins possible (Haiku par défaut, Sonnet pour le code délicat). Usage : /write-plan <chantier en quelques mots> ou /write-plan NN pour mettre à jour un plan existant.
---

# Écrire un plan

Session de cadrage : **Opus, effort medium** (high seulement pour un choix de modélisation difficile). Opus réfléchit et rédige ; il ne code pas, ne lance ni build ni Godot. Format et règles : `docs/plans/README.md` (le lire en entier) et `docs/plans/_modele/`.

## 1. Worktree

L'arbre principal peut porter un autre chantier en cours : ne jamais y écrire.

- Nouveau plan : `NN` = plus grand numéro de `docs/plans/` et `docs/plans/archives/` sur `main` (`git ls-tree --name-only main docs/plans/ docs/plans/archives/`), plus un. Puis `git worktree add ../RacingGame-plan-NN -b feature/<chantier> main`.
- Mise à jour d'un plan actif : `git worktree add ../RacingGame-plan-NN-maj -b plan/NN-maj feature/<chantier>`.
- Tout le travail se fait dans ce worktree, par chemins absolus. Si la branche existe déjà, s'arrêter et demander.

## 2. Cadrer sans explorer soi-même

L'exploration du dépôt est ce qui coûte le plus dans une session Opus.

- Information de conception manquante (but, véhicule, circuit, ressenti visé) : question courte à l'utilisateur.
- Recherche dans le code : sous-agent `Explore`, `model: haiku`, un par question indépendante (en parallèle), consigne « conclusion en 10 lignes : fichiers, symboles, lignes ~n, conventions de signe et d'unités ; pas d'extrait de code ». Lire soi-même seulement les quelques plages que la conception exige.
- Mesure de référence nécessaire (valeurs actuelles, seuils) : ne pas la lancer ; en faire le prompt 01 (Haiku si le scénario existe, Sonnet sinon). Si le choix de solution en dépend, le plan s'arrête à ce prompt de mesure et reprend le choix (étape 3) avec ses résultats.

## 3. Choisir la solution et challenger la demande

Avant tout découpage. Une demande décrit souvent une solution ; le plan doit servir le besoin.

1. **Reformuler le besoin** en une phrase de résultat observable (ce que le joueur ressent ou voit, ce qu'un scénario mesure), sans la solution demandée. Si la reformulation diverge de la demande, le dire.
2. **Remettre en cause** : le problème est-il réel et mesuré (chiffre, scénario, ressenti décrit) ? Existe-t-il déjà dans le code une partie de la réponse ? Le gain justifie-t-il le coût ? Une version plus petite suffirait-elle pour juger ?
3. **Poser 2 ou 3 options**, dont toujours la plus simple qui pourrait suffire, et la demande telle quelle si elle diffère des autres.
4. **Les comparer** sur ces critères, en une ligne chacun : fidélité physique (physique pure, pas d'effet synthétique) ; ressenti au volant (DD, FFB) ; coût d'exécution à 2 000 Hz physique et FFB temps réel ; coût du plan (nombre de prompts, part Sonnet) ; risque (inconnues, régression des scénarios existants) ; respect des « Règles » de `docs/ARCHITECTURE.md` ; réversibilité (bloc de manifeste facultatif, identique au bit sans lui).
5. **Pré-mortem** : « le plan est fini et le résultat déçoit : pourquoi ? ». Chaque cause plausible devient un critère de sortie, un scénario ou une question.
6. **Soumettre à l'utilisateur** avant de rédiger : besoin reformulé, objections, tableau des options, recommandation argumentée, ce qui est laissé de côté. Attendre sa décision ; ne pas rédiger le plan d'une option qu'il n'a pas choisie.
7. Consigner dans `contexte.md` (« Décisions ») l'option retenue, les options écartées et pourquoi.

Challenger ne veut pas dire refuser : une objection s'appuie sur un fait (mesure, code, coût) et propose une alternative. Si la demande tient, le dire en une ligne et avancer.

## 4. Rendre les prompts exécutables par Haiku

La difficulté se retire ici, une fois, plutôt qu'à chaque tentative d'exécution.

- **Contrats complets** : signatures, formules écrites, conventions de signe et d'unités, pseudo-code des algorithmes, cas numériques de référence (« entrée → sortie à ε près »). Rien à déduire.
- **Tests d'abord** : pour une fonctionnalité de calcul, un prompt écrit les scénarios headless avec leurs valeurs attendues (ils échouent ou sont marqués en attente) ; les prompts suivants n'ont qu'à les faire passer.
- **Scénarios intouchables** : un prompt d'implémentation l'écrit dans son corps : « ne pas modifier `<fichiers de scénarios>` ni leurs seuils ; un seuil faux = `Bloqué (échec : …)` ».
- **Un concept par prompt**, une à trois classes, fichiers de départ avec symboles et lignes : le sous-agent ne cherche rien d'autre.
- **Pas de délégation dans un prompt** : un sous-agent ne lance pas de sous-agent. Ce qui dépasse le modèle du prompt passe par l'escalade de l'orchestrateur.

## 5. Choisir le modèle de chaque prompt

| Travail | Modèle |
|---|---|
| Données, manifeste, plomberie, doc, finalisation, code suivant un contrat complet ou un modèle existant, faire passer des tests écrits | Haiku, low (medium si plusieurs fichiers) |
| Écrire les tests et valeurs attendues, mathématiques à poser, débogage numérique, égalité au bit, raisonnement sur plusieurs modules | Sonnet, medium (high si la cause d'un écart sera à chercher) |
| Revue du diff de la branche (plan physique ou FFB) | Sonnet, high ; Opus seulement avec justification sur la ligne `Modèle` |

Partir du cran le plus bas plausible : l'escalade de `/launch-plan` rattrape l'erreur pour un cran d'effort. Un prompt Haiku qui échouerait à coup sûr coûte plus cher qu'un Sonnet direct : dans le doute entre les deux sur du calcul, Sonnet.

Plan qui touche la physique ou le FFB : avant-dernier prompt « Revue » (lit `git diff main...HEAD`, corrige les erreurs de signe et d'unité ou les signale, scénarios intouchables). Prompt qui change le ressenti : le noter `— essai en jeu` dans la liste.

## 6. Rédiger, contrôler, rendre

1. Ordre : `contexte.md` (prose de conception, sources, décisions), contrats, prompts, index en dernier (4 096 octets au plus, 3 Ko visés).
2. `python -I tools/check_plans.py` depuis le worktree : zéro erreur, avertissements traités ou justifiés.
3. Commit avec chemins explicites : `docs(plan NN): création du plan <chantier>` (ou `docs(plan NN): mise à jour`).
4. Retirer le worktree (`git worktree remove ../RacingGame-plan-NN`) ; la branche reste. Mise à jour : demander avant `git merge --no-ff plan/NN-maj` sur `feature/<chantier>`.

Compte rendu, 5 lignes au plus : branche et commit ; nombre de prompts par modèle (Haiku / Sonnet / Opus) ; contrôles ; questions ouvertes ; lancement : session `Haiku, effort low`, `/launch-plan NN-<chantier>`.
