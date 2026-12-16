---
name: auto-plan
description: Mène seul un ou plusieurs chantiers, de la demande à l'essai en jeu : questions groupées au départ, plans rédigés par des sous-agents, implémentation en parallèle dans des worktrees avec synchronisations, preuves automatiques, une seule sollicitation finale. Usage : /auto-plan <besoin> [; <besoin>…] | NN [NN…] | --reprendre <campagne> | --estimer <besoins>.
---

# Campagne autonome

Le coordinateur distribue, tient l'état et applique les règles. Il ne code pas, ne rédige aucun plan, n'explore pas le dépôt, ne lit ni diff, ni journal, ni image : il lit `etat.md`, les index et les comptes rendus des sous-agents.

Ce skill réutilise `.claude/skills/write-plan/SKILL.md` et `.claude/skills/launch-plan/SKILL.md` : seuls les écarts sont écrits ici, et ils priment. Preuves : [preuves.md](preuves.md), lu par les sous-agents.

Arguments : des besoins (campagne complète) ; des numéros de plans déjà écrits (étapes 0 à 3, puis 5) ; `--reprendre` (étape 8) ; `--estimer` (étape 0, puis arrêt).

## 0. Coordinateur minimal

À afficher avant tout, avec une ligne de raison.

| Campagne | Session du coordinateur |
|---|---|
| Plans déjà écrits, un sous-agent à la fois | Haiku, effort low |
| Plans à écrire, un sous-agent à la fois | Sonnet, effort low |
| Tout parallélisme | Sonnet, effort medium |

Jamais Opus ni Fable en coordination. Session plus faible : donner la commande de lancement et s'arrêter. Session plus forte : le dire, et demander à l'étape 2 s'il faut continuer.

## 1. Pré-vol

- dépôt principal sur `main`, arbre propre ; `git fetch origin` ;
- `python -I tools/check_plans.py` sans erreur ;
- console Godot présente, `./tools/content/sync-assets.ps1 -Check` sans écart ;
- `git worktree list`, processus Godot ouverts, disque et mémoire libres ;
- un build, un lancement Godot `--headless` et une prise d'emplacement (`worktree-slot.ps1`) : les demandes d'autorisation doivent apparaître maintenant.

## 2. Une seule salve de questions

Dernière sollicitation avant l'essai final. `AskUserQuestion`, options proposées, seulement ce qui manque :

1. Par besoin sans fiche décidée : les questions de `cadrage-plan`, étape 2 (fiche décidée : rien à demander).
2. Fenêtres Godot autorisées (captures) ? Mesures de performance en plein écran, machine au repos ?
3. Sous-agents compilant en même temps (2 proposés ; plus consomme le quota plus vite) ? Opus permis pour les choix d'architecture ?
4. Après l'essai final réussi : fusionner et pousser `main` sans autre question ?

Rappeler : volant éteint pendant la campagne, mise en veille de la machine désactivée.

## 3. Feuille de route et état

Dossier : `artifacts/campagne/<campagne>/` dans le dépôt principal (hors Git).

Un sous-agent architecte (`sonnet`, effort high ; `opus`, medium, si choix de modélisation et permis) écrit `feuille-de-route.md` : les plans, les fichiers de chacun, les dépendances réelles (code nécessaire, pas préférence d'ordre), ce qui peut tourner en parallèle. Un plan bâti sur un ressenti non encore essayé : un seul niveau ; au-delà, campagne suivante. Plans déjà écrits : le même sous-agent annote le parallélisme et ajoute les synchros.

Le coordinateur attribue les numéros `NN` : `python -I tools/check_plans.py --next-number`, puis +1 pour chaque plan suivant de la campagne.

`etat.md`, mis à jour avant **chaque** lancement et après chaque compte rendu :

```
Campagne : <nom> — branche campagne/<nom>
Autorisations : captures, plein écran, simultanés N, Opus, fusion main
| Plan | Dépend de | Étape (à rédiger, relu, en cours, recette, intégré, parqué) | Worktrees | Prompts lancés | Essais |
Décisions prises seul : …
Parqués : <plan> — <cause> — <question finale>
Prochaine action : …
```

### Worktrees

Autant que nécessaire, pris sans redemander. Hormis la recette, ce sont des emplacements permanents (`./tools/worktree-slot.ps1 -Branch <branche> -From <base>`, chemin sur la dernière ligne `SLOT <chemin>`) :

| Worktree | Branche | Durée de vie |
|---|---|---|
| campagne (emplacement) | `campagne/<campagne>`, depuis `origin/main` | la campagne |
| plan (emplacement) | `feature/<chantier>`, depuis la campagne ; porte l'index | jusqu'à l'intégration du plan |
| prompt parallèle (emplacement) | `wip/<chantier>-pNN`, depuis la branche du plan | jusqu'à la synchro |
| `../RacingGame-recette-…` | détaché, base de comparaison | la recette |

Un emplacement neuf est préparé à sa création (ressources, jonctions, caches d'import Godot et Unreal : `docs/regles-agents.md`, « Worktrees et caches d'import »). Le premier sous-agent qui lance Godot y fait un import (`--headless --import`, différences seules). Libérer un emplacement (`./tools/worktree-slot.ps1 -Release <chemin>`) seulement si son travail est commité et fusionné ; sinon le garder et le noter. Le worktree détaché de recette se retire (`./tools/worktree-remove.ps1 -Path <chemin>`). La limite porte sur les sous-agents qui compilent en même temps, pas sur le nombre de worktrees.

## 4. Rédiger et contre-lire

Rédacteurs et contre-lecteurs tournent en parallèle, hors limite (ils ne compilent rien). Un plan se rédige quand ses dépendances sont **intégrées**.

**Rédacteur** : `sonnet`, effort high ; `opus`, medium, aux conditions de l'étape 3. Il reçoit la fiche, sa ligne de la feuille de route, son `NN`, et suit `write-plan` avec ces écarts :

- base : `campagne/<campagne>` ; dépôt distant : `origin` ;
- aucune question, aucun sous-agent ; il décide seul selon l'étape 7 et consigne dans `contexte.md` ;
- `contrat-preuves.md` selon [preuves.md](preuves.md) : chaque critère a une preuve exécutable sans l'utilisateur, ou figure dans « Essai final » avec la raison ; une sonde manquante est un prompt, placé avant le code qu'elle juge ;
- aucun prompt ne dépend d'une réponse, d'un matériel ou d'un œil humain ;
- prompts parallèles seulement si utile, avec leurs fichiers propres, et clos par une synchro :
  `- [Prompt 03 — Titre](prompt-03.md) — À faire — dépend de 01 — parallélisable`
  `- [Prompt 05 — Synchro](prompt-05.md) — À faire — dépend de 03, 04 — synchro` ;
- ressource exclusive : `— exclusif fenêtre` ou `— exclusif machine` sur la ligne ; celles de la recette dans le compte rendu.

**Contre-lecteur** : autre sous-agent, `sonnet`, effort medium : le plan sert la fiche, chaque preuve peut échouer, les prompts parallèles sont indépendants, aucun n'attend l'utilisateur. Une seule révision ; second refus : plan parqué.

## 5. Implémenter

Après chaque compte rendu, lancer tous les prompts prêts, tous plans confondus, jusqu'à la limite de l'étape 2 ; plusieurs lancements dans un même message. L'index n'est écrit que par le coordinateur, dans le worktree du plan.

**Parallèle** : fichiers distincts, ou recouvrement d'ajouts (enregistrement de scénarios, doc, tables) réglé par la synchro. **En série** : même méthode ou algorithme, interface en cours de définition, ressource non fusionnable (`.glb`, `.blend`, texture, cartes `.bin`), deux changements de comportement physique. `solver.json`, cibles et seuils ne changent qu'après fusion, jamais dans une branche `wip/`.

**Exclusif** : `fenêtre` = un seul Godot fenêtré, les autres compilent ; `machine` (performance, cadence temps réel) = lancé seul. Un échec de cadence obtenu sous charge se rejoue seul avant diagnostic.

**Synchro** : le prompt de synchro, dans le worktree du plan, fusionne les branches `wip/` (`--no-ff`), résout les conflits, compile et contrôle l'ensemble (`haiku`, medium ; `sonnet`, medium, s'il y a recouvrement). Le coordinateur lance en plus une synchro non prévue quand un plan en cours doit reprendre la campagne (fichiers partagés intégrés entre-temps), toujours avant sa recette.

**Prompt** : suivre `launch-plan`, sections 1 à 3, avec ces écarts :

- worktrees et bases de l'étape 3 ; sa règle « un prompt à la fois » est remplacée par ce qui précède ;
- `Bloqué (information manquante)` : sous-agent arbitre (`sonnet`, high) selon l'étape 7, puis relance ;
- finalisation : **ni palier complet (`reference`, `e2e`, `tout`) ni `verify-quick`** (consigne durable de l'utilisateur) ; preuves du plan, tests ciblés (`./tools/test.ps1 -Palier <palier> -Only <fragment>`) des fichiers modifiés depuis `campagne/<campagne>`, scripts `verify_*.gd` concernés ; le compte rendu dit que la suite complète n'a pas tourné ;
- section 4 remplacée par l'étape 6 : rien vers `main`, aucun push.

## 6. Recette et intégration

**Recetteur** : sous-agent qui n'a écrit ni le plan ni le code, `sonnet`, effort high. Il exécute `contrat-preuves.md` et les contrôles anti-complaisance de [preuves.md](preuves.md) : `Recevable` ou `Refusé (preuve, sortie filtrée)`.

- `Refusé` : un prompt correctif, une nouvelle recette ; second refus : parqué.
- `Recevable` : **une fusion à la fois** dans la campagne (`git merge --no-ff feature/<chantier>`), puis build et contrôles ciblés du diff cumulé ; conflit ou échec : sous-agent `sonnet`, avant toute autre fusion.

Tout intégré : une recette de campagne rejoue les preuves de tous les plans sur `campagne/<campagne>`.

## 7. Décider sans l'utilisateur

Dans l'ordre : la fiche ; les « Règles » de `docs/ARCHITECTURE.md` ; l'option la plus simple qui atteint le critère ; la plus réversible. Inconnue mesurable : mesurer. Toute décision va dans `etat.md`.

Jamais seul — **parquer** et continuer ce qui n'en dépend pas : action destructive ou irréversible, push, écriture sur `main`, `--force` ; dépense, ressource sous licence, nouvelle dépendance ; seuil ou tolérance élargi, assertion retirée, empreinte régénérée hors changement voulu ; protection du couple FFB relâchée, matériel réel piloté ; permissions de Claude Code ; contradiction avec la fiche.

Parquer : noter dans `etat.md`, commiter le travail inachevé sur une branche `wip/`, parquer les plans dépendants. Deux plans de suite parqués pour la même cause d'environnement : arrêter et notifier.

## 8. Quota et reprise

Sous-agent interrompu par une limite d'usage ou une panne du service : ce n'est pas un échec (ni essai compté, ni escalade).

- Ne plus rien lancer, noter dans `etat.md` les prompts interrompus et l'heure de remise à zéro si elle est donnée.
- Si la session répond encore : programmer une reprise après cette heure (`CronCreate`, `/auto-plan --reprendre <campagne>`) et notifier. Sinon l'utilisateur lance cette commande ; elle suffit.
- Après la reprise, un seul sous-agent à la fois jusqu'à la fin de la campagne.

`--reprendre` : lire `etat.md`, puis `git worktree list` et `git status --short` de chaque worktree noté. Un prompt interrompu repart de son arbre (`launch-plan`, tentative suivante, au même modèle et effort). Même procédure après une compaction : ne rien reconstituer de mémoire.

## 9. Essai final, seule sollicitation

Un sous-agent (`haiku`, medium) écrit `essai-final.md` : commande pour lancer la branche de campagne ; essais par session de roulage (voiture, circuit, manœuvre, ressenti attendu, signe d'échec, durée) ; essais matériels à part, FFB à gain réduit au premier tour ; planches à regarder ; décisions prises seul et comment revenir dessus ; points parqués, une question chacun ; ce qui n'a pas été vérifié, dont la suite headless complète.

Notifier (`PushNotification` si disponible) ; compte rendu de dix lignes au plus : plans intégrés et parqués, preuves passées et échouées, worktrees restants, chemin d'`essai-final.md`.

Retour de l'utilisateur :

- réussi, et fusion autorisée ou demandée : sur `main` à jour et propre, `git merge --no-ff campagne/<campagne>`, `git push origin main`, libération des emplacements fusionnés ;
- échec : un plan correctif par symptôme, dont le premier prompt le reproduit par une preuve qui échoue.
