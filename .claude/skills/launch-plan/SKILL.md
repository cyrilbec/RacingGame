---
name: launch-plan
description: Exécute un plan de docs/plans/ : lance chaque prompt « À faire » dans un sous-agent du modèle de sa ligne Modèle, tient l'index, escalade au plus d'un cran. Usage : /launch-plan <NN-chantier>.
---

# Lancer un plan

Argument : le dossier du plan, par exemple `16-essais-hors-piste` (ou `16`). Si absent ou ambigu, lister `docs/plans/*/` et demander lequel.

Orchestrateur décrit dans `docs/plans/README.md`. Il tourne en `Haiku, thinking low`. Il ne lit que l'index, ne code pas, ne valide pas. Il écrit l'index et commit **l'index seul**.

## 1. Préparer

1. Lire `docs/plans/<plan>/index.md` seulement. La ligne `Orchestrateur : Haiku, thinking low` doit être présente ; sinon, signaler l'ancien format et s'arrêter.
2. Worktree : le plan s'implémente dans un emplacement permanent sur `feature/<chantier>`, pris depuis `main` à jour : `./tools/worktree-slot.ps1 -Branch feature/<chantier>` (dernière ligne : `SLOT <chemin>` ; une branche déjà ouverte est reprise). Ne jamais travailler sur `main`, et ne pas basculer la branche du dépôt principal. Tous les chemins donnés aux sous-agents sont ceux de ce worktree.
3. Prompts prêts : « À faire » dont toutes les dépendances (`dépend de NN`) sont `Fait`, dans l'ordre de la liste `## Prompts`.
4. Avant chaque prompt, dans le worktree : `python -I tools/check_plans.py --symboles <plan> <NN>`. Les lignes `ABSENT prompt NN : <nom>` (fichier ou symbole de départ introuvable : renommé, déplacé, ou attendu d'un autre plan) sont transmises telles quelles au sous-agent (section 2). Si un nom absent est attendu d'un plan non fusionné, arrêter et le signaler.

## 2. Lancer un prompt

Un prompt à la fois, sauf si la liste dit « parallélisable » et si `CLAUDE.md` l'autorise (worktree séparé).

Lancer un sous-agent (Agent) avec `model` et `effort` lus sur la ligne `Modèle` de `prompt-NN.md`. Son prompt contient seulement :

- les chemins : `docs/plans/<plan>/prompt-NN.md`, les `contrat-*.md` que ce prompt cite, et l'index ; rien d'autre (`AGENTS.md` et `CLAUDE.md` sont déjà chargés, ne pas les relire) ;
- la branche ;
- le worktree de travail (chemin absolu) ;
- les lignes `ABSENT` de l'étape 1.4, s'il y en a, avec la consigne : « retrouver ces noms par grep (renommés ou déplacés), sans autre exploration ; introuvables = `Bloqué (information manquante : …)` » ;
- la consigne : exécuter le prompt ; itérer sur les tests ciblés qu'il déclare (`./tools/test.ps1 -Palier <palier> -Only <fragment>` ; jamais un palier sans `-Only` ni `verify-quick` sans demande de l'utilisateur, `AGENTS.md`) ; **ne pas écrire dans l'index** ; si `Fait` seulement, commit de ses fichiers avec chemins explicites, après `python -I tools/check_plans.py` ; si `Bloqué`, aucun commit ;
- le compte rendu : 5 lignes au plus, dont la ligne `Statut : Fait | Bloqué (échec : <cause>) | Bloqué (information manquante : <question>)` et les lignes « Acquis » proposées (`- Prompt NN : …`).

Après chaque sous-agent terminé, l'orchestrateur :

1. passe la ligne du prompt à `Fait` seulement si le statut est `Fait` et si la validation déclarée est passée ; sinon, il ne touche pas à la ligne ;
2. ajoute les lignes « Acquis » proposées, 1 à 3 par prompt ;
3. lance `python -I tools/check_plans.py` puis commit l'index seul : `docs(plan NN): prompt MM`.

## 3. Échec et escalade

Une seule règle, pas de cascade :

- Tentative 1 : modèle et effort de la ligne `Modèle`.
- Tentative 2 (si échec) : même modèle, effort d'un cran de plus (`low → medium → high → xhigh → max`).
- Tentative 3 (si échec encore) : modèle d'un cran de plus (`Haiku → Sonnet → Opus`), effort de la tentative 2. Opus seulement si le prompt porte une justification écrite.
- Au-delà : arrêt et signalement à l'utilisateur. Ne jamais marquer `Fait` un prompt non validé.
- `Bloqué (information manquante)` : pas d'escalade ; poser la question à l'utilisateur, puis relancer la tentative en cours avec sa réponse.
- Tentatives 2 et 3 : elles reprennent l'arbre de la précédente au lieu de repartir de zéro. Leur prompt ajoute aux chemins habituels le compte rendu de la tentative précédente, la sortie de `git status --short` et de `git diff --stat`, et la consigne de partir de ces changements (les garder, les corriger ou les retirer).

Erreur de validation (`test.ps1 -Only`, `verify-quick`) : le sous-agent du prompt corrige au plus deux fois. Si l'erreur persiste, un sous-agent correcteur, un cran de modèle au-dessus, une seule tentative, avec : le chemin de `prompt-NN.md`, la sortie d'erreur filtrée, le résumé des tentatives (fichiers touchés, hypothèse écartée), et la consigne de ne corriger que l'erreur. S'il échoue, arrêt et signalement.

Prompt bloquant dont dépendent les suivants : arrêt. Les prompts indépendants peuvent continuer.

## 4. Finalisation

Le dernier prompt du plan (finalisation) lance les contrôles ciblés sur l'ensemble du chantier et archive le plan (`git mv docs/plans/<plan> docs/plans/archives/`, liens corrigés, commit) : c'est son travail, pas celui de l'orchestrateur.

Quand tous les prompts sont `Fait` :

1. Vérifier : `python -I tools/check_plans.py` sans erreur, et le compte rendu du dernier prompt indique les contrôles ciblés du chantier passés (la suite complète, non lancée, est signalée à l'utilisateur). Sinon, signaler et s'arrêter.
2. **Essai en jeu avant toute fusion** : donner à l'utilisateur le worktree et la commande pour lancer la branche, et les essais à faire (critère de sortie de l'index, prompts notés `— essai en jeu` : voiture, circuit, manœuvre, ressenti attendu). Attendre son retour ; rien ne part vers `main` avant.
3. Essai réussi : dans le dépôt principal, sur `main` à jour et arbre propre, `git merge --no-ff feature/<chantier>` puis `git push origin main`. Signaler tout conflit ou échec de push, sans forcer. Puis libérer : `./tools/worktree-slot.ps1 -Release <chemin du worktree>` ; la branche et les caches restent.
4. Essai raté : ne pas fusionner, garder le worktree ; signaler le symptôme et proposer un plan correctif (`/write-plan`) dont le premier prompt le reproduit par un scénario qui échoue.

## Compte rendu final

5 lignes au plus : prompts lancés et statut de chacun ; contrôles et résultats (échecs compris) ; résultat de l'essai en jeu ; commit de merge si fait ; écarts au plan.
