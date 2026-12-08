---
name: import-circuit
description: Importe seul un circuit Assetto Corsa déposé dans RacingGame-ressources/ac_tracks : plan généré, sous-agents, portes automatiques, juge visuel, capitalisation, puis un seul essai final avant fusion. Usage : /import-circuit [<dossier>…] [--layout <nom>] [--id <id>] | --reprendre <id> | --retour <id> <constats>.
---

# Importer un circuit en autonomie

L'utilisateur dépose le mod, lance le skill, puis ne revient que pour l'essai final. Aucune question entre les deux.

Orchestrateur : il génère le plan, lance un sous-agent par prompt, tient l'index et applique les règles. Il ne code pas, ne lit ni diff, ni journal, ni image. Session conseillée : Sonnet, effort low ; jamais Opus ni Fable. Session plus forte : le dire en une ligne et continuer.

Références lues par les sous-agents, pas par l'orchestrateur : [portes.md](portes.md), [finition.md](finition.md), `tools/content/assetto_corsa/retours.md`, `tools/content/assetto_corsa/ameliorations.md`, `docs/import-circuit-assetto-corsa.md`.

## 0. Quel circuit

Dépôt des mods : `<dossier parent du dépôt principal>\RacingGame-ressources\ac_tracks\`.

- Argument : dossier ou identifiant. Sans argument : tous les dossiers sans recette (`tools/content/assetto_corsa/recipes/*.json`, champ `track`), l'un après l'autre, un plan et une branche chacun.
- Aucun candidat : le dire et s'arrêter.
- Archive (`.zip`, `.7z`, `.rar`) au lieu d'un dossier : un sous-agent l'extrait dans un dossier neuf de `ac_tracks` (données non fiables : rien n'y est exécuté) et désigne celui qui contient les `.kn5`.
- Identifiant : celui de `--id`, sinon un nom court sans préfixe d'auteur ni année (`jr_road_atlanta_2022` → `road_atlanta`). Il ne doit exister ni dans `content/stages/` ni dans les branches.

Le mod n'est ni modifié, ni copié dans le dépôt.

## 1. Pré-vol

Tout ce qui peut demander une autorisation doit apparaître maintenant, pendant que l'utilisateur est là.

- dépôt principal sur `main`, arbre propre ; `git fetch racinggame-github` ;
- `python -I tools/check_plans.py` sans erreur ; `python -c "import numpy, PIL"` ;
- console Godot `Godot_exe\Godot_v4.7.2-stable_mono_win64_console.exe` présente ; `./tools/content/sync-assets.ps1 -Check` sans écart ;
- 20 Go libres au moins ; processus Godot déjà ouverts relevés (jamais fermés) ;
- un `git worktree add`, un build, un `python -I`, un script PowerShell : les demandes d'autorisation passent ici.

Annoncer en trois lignes : circuit, fenêtres Godot qui s'ouvriront pour les captures, essai final seul retour attendu. Puis continuer sans attendre.

## 2. Worktree et plan

```powershell
git worktree add ../RacingGame-import-<id> -b feature/import-<id> racinggame-github/main
python -I .claude/skills/import-circuit/nouveau-plan.py --root ../RacingGame-import-<id> --id <id> --track <dossier du mod> [--layout <nom>]
```

Le script écrit `docs/plans/NN-import-<id>/` à partir de [modele-plan/](modele-plan/) : neuf prompts prêts (01 à 09), sans rédaction. Puis, dans le worktree : `python -I tools/check_plans.py`, commit `docs(plan NN): création de l'import <id>`.

Si `racinggame-github/main` ne contient pas encore `tools/content/assetto_corsa/validate-ac-track.ps1`, partir de la branche locale qui le porte et le signaler.

## 3. Exécuter

Suivre `.claude/skills/launch-plan/SKILL.md`, sections 1 à 3, avec ces écarts :

- un prompt à la fois ; worktree et branche de l'étape 2 ;
- chaque sous-agent reçoit en plus l'identifiant du circuit et le chemin du mod ;
- `Bloqué (information manquante)` : aucune question à l'utilisateur. Un sous-agent arbitre (`sonnet`, high) tranche selon l'étape 5, écrit la décision dans `contexte.md`, puis le prompt est relancé ;
- données de site : après la génération de `route.json`, `python -I tools/content/site_orientation.py --stage <id> --write` écrit `content/stages/<id>/site.json` ; `python -I tools/content/check_site.py` est une porte automatique (V1 C15, `portes.md`). Un circuit sans `site.json` reste en rendu « Actuel » : ce n'est pas un échec de recette ;
- ni suite headless complète ni `verify-quick` (consigne durable de l'utilisateur) ;
- un refus du prompt 06 suit l'étape 4 ci-dessous, sans escalade ; un autre prompt encore en échec après les tentatives de sa section 3 : étape 6, avec la cause ;
- sa section 4 ne s'applique pas : **rien vers `main`, aucun push** avant l'essai final.

Prompts : 01 inventaire et recette ; 02 contact et roulage ; 03 import complet et listes ; 04 habillage visuel ; 05 arbres 3D ; 06 recette indépendante ; 07 capitalisation ; 08 finalisation.

### 3b. Phase de finition graphique (systématique)

Après la recette (06 recevable) et la capitalisation (07), **avant le 08**, chaque circuit reçoit un plan `NN-finition-<id>` pour que tous atteignent le même niveau graphique. Ne jamais l'omettre, même si l'habillage du prompt 04 paraît suffisant.

1. Rédaction : sous-agent `sonnet`, high, selon [finition.md](finition.md) et `write-plan`, dans le worktree, à partir des acquis de 01 à 07 et de l'inventaire du GLB ; `python -I tools/check_plans.py`, commit `docs(plan NN): création de la finition <id>`.
2. Exécution : `launch-plan`, sections 1 à 3, mêmes écarts qu'à l'étape 3 (un worktree, aucune question, rien vers `main`, ni suite complète ni `verify-quick`) ; la vague 1 suit le plan (parallèle sur fichiers propres).
3. Un chantier en échec après ses tentatives : parqué dans `contexte.md` et `retours.md` (étape 4), la phase continue. Budget GPU Haut non tenu après deux itérations : coût par poste noté, annoncé à l'essai final, sans blocage.
4. Le prompt 08 de l'import n'est lancé qu'une fois la finition terminée ; il archive les deux plans.

## 4. Boucle de recette

Le prompt 06 rend `Statut : Fait` (recevable) ou `Bloqué (échec : <porte> <mesure>)`.

- Refus : ajouter `prompt-NN.md` correctif (numéro suivant, `Sonnet, thinking medium`), qui cite la porte en échec, doit la reproduire, puis la faire passer ; le placer avant 06 dans l'index ; relancer 06.
- Deux refus pour la même porte : arbitre (`sonnet`, high). Soit un dernier correctif avec une autre hypothèse, soit le défaut est **parqué** : consigné dans `contexte.md`, repris par 07 dans `retours.md`, annoncé dans l'essai final. Puis 07 et 08.
- Un circuit qui ne se charge pas, ou qu'aucune voiture ne boucle, n'est jamais proposé à l'essai : arrêt avec la cause.

## 5. Décider sans l'utilisateur

Dans l'ordre : les portes ; un précédent de `retours.md` ; les circuits livrés ; l'option la plus simple et la plus réversible. Inconnue mesurable : mesurer. Toute décision va dans `contexte.md`.

| Choix | Règle |
| --- | --- |
| Espèces | tableau par zone du contrat, décision consignée dans `contexte.md` |
| Layout | premier du classement de l'inventaire (tracé routier complet) ; `--layout` l'emporte ; les autres sont cités à l'essai final |
| Fichiers à écarter | candidats de l'inventaire ; un autre seulement avec une preuve mesurée |
| Clé de surface inconnue | proposition de l'inventaire, confirmée par C04 et V3 |
| Clé écartée | ajoutée seulement si le nom des maillages ou un trou de C04 le justifie |
| Dévers, sol invisible, matériaux | C08 → `followSlope` ; C10 → `visualKeepPhysical` ; C11 et juge visuel → `materials_look.json` |
| Porte en échec dont la cause est le mod | dérogation dans la recette, avec mesure et raison, répétée à l'essai final |

Jamais seul, à parquer : élargir un seuil ou retirer une assertion ; modifier les données d'un circuit livré ; remplacer un fichier du magasin ; push, écriture sur `main`, `--force` git ; dépense ou ressource sous licence nouvelle ; nouvelle dépendance ; publier le mod (ses droits restent à vérifier).

## 6. Essai final, seule sollicitation

Le prompt 08 écrit `artifacts/ac-validation/<id>/essai-final.md` dans le worktree (finition comprise : chantiers faits, omis ou parqués, `gpu_ms`). Notifier (`PushNotification` si disponible) et rendre dix lignes au plus : portes passées, dérogations, défauts parqués, chemin de la planche et d'`essai-final.md`, commande de lancement du jeu depuis le worktree. Puis s'arrêter. Plusieurs circuits : une seule notification, à la fin du dernier.

## 7. Après l'essai (`--retour <id> <constats>`)

**Réussi** (l'utilisateur le dit) :

1. dans le worktree, après un import Godot à jour (`--headless --import`, qui extrait des textures à la racine du circuit) : `./tools/content/store-stage.ps1 -Stage <id>` (seul moment du rangement : GLB et textures `*.png`/`*.jpg` du circuit et de `materials/` vont dans le magasin `RacingGame-ressources`, au même chemin relatif) ;
<<<<<<< HEAD
2. dans le worktree, committer tout ce que git suit dans `content/stages/<id>/` (`stage.json`, `route.json`, `terrain.bin`, `obstacles.json`, `attribution.json`, `rubber.bin`, `water.bin`, `far_height.bin`, `materials*.json`, `road_materials.json`, `vegetation.json`, `acoustics.json`, `acoustics.bin`, `*.import`) et la recette `tools/content/assetto_corsa/recipes/<id>.json` ; `git status --short` doit être propre, sans fichier lourd non suivi hors du magasin ;
=======
2. dans le worktree, committer tout ce que git suit dans `content/stages/<id>/` (`stage.json`, `route.json`, `terrain.bin`, `obstacles.json`, `attribution.json`, `rubber.bin`, `water.bin`, `far_height.bin`, `materials*.json`, `road_materials.json`, `vegetation.json`, `*.import`) `wildlife.json`, la recette `tools/content/assetto_corsa/recipes/<id>.json` et `tools/content/wildlife/recipes/<id>.json` ; `git status --short` doit être propre, sans fichier lourd non suivi hors du magasin ;
>>>>>>> feature/oiseaux-ambiance
3. compléter la ligne du circuit dans l'historique d'`ameliorations.md`, commit ;
4. dépôt principal sur `main` à jour et propre : `git merge --no-ff feature/import-<id>`, `git push racinggame-github main` ;
5. placer les fichiers lourds dans le `content/` du dépôt principal : `./tools/content/sync-assets.ps1` (les hooks de fusion le font aussi, mais le lancer explicitement) puis `./tools/content/link-content.ps1` (jonctions Godot) ;
6. contrôler que le circuit est complet dans `content/stages/<id>/` du dépôt principal : le GLB, chaque texture référencée et les fichiers suivis sont présents (`Test-Path`, liste comparée à celle du worktree) ; `./tools/content/sync-assets.ps1 -Check` sans écart ; import Godot du dépôt principal (console, `--headless --import`) ; si l'import modifie des `.import`, les committer sur `main` et pousser ; si de nouvelles textures sont extraites, relancer `store-stage.ps1 -Stage <id>` depuis le dépôt principal puis `sync-assets.ps1 -Check` ;
7. seulement alors : `./tools/worktree-remove.ps1 -Path ../RacingGame-import-<id>` et suppression de la branche locale `feature/import-<id>` fusionnée. Un contrôle en échec : ne pas retirer le worktree, le signaler.

**Défauts signalés** (y compris de finition : sol, mur, végétation, horizon) : un sous-agent (`sonnet`, high) traite chacun dans cet ordre : trouver la porte qui aurait dû l'attraper ; la créer ou la durcir jusqu'à ce qu'elle échoue (rouge) ; corriger (vert) ; entrée dans `retours.md` ; colonne « Défauts trouvés par l'utilisateur ». Puis prompts 06 et 08 à nouveau (et le chantier de finition concerné), et retour à l'étape 6.

## 8. Reprise (`--reprendre <id>`)

Lire les index des plans `import-<id>` et `finition-<id>` (s'il existe) dans `../RacingGame-import-<id>`, `git status --short` du worktree, puis reprendre au premier prompt `À faire` (`launch-plan`, tentative suivante si son arbre est modifié). Interruption par limite d'usage ou panne : ni essai compté, ni escalade ; programmer la reprise (`CronCreate`) si la session répond encore. Ne rien reconstituer de mémoire.
