# Plans : format et création

Règles pour créer ou restructurer un plan. Pour exécuter un prompt, ce fichier est inutile : lire l'index, le fichier du prompt et les `contrat-*.md` qu'il cite, rien d'autre (ni les autres prompts, ni `contexte.md`, ni les archives). Partir de `_modele/`. Vérifier avec `python -I tools/check_plans.py`. Procédure de rédaction (worktree dédié, choix des modèles) : skill `/write-plan` (`.claude/skills/write-plan/SKILL.md`).

## Structure d'un plan

Un plan est un dossier `docs/plans/NN-<chantier>/`. `NN` à deux chiffres (trois à partir de 100), unique, attribué à la création et jamais réutilisé ; `<chantier>` en minuscules sans espaces. L'archive garde le même nom.

| Fichier | Contenu | Lu par |
|---|---|---|
| `index.md` | `Orchestrateur`, objectif, prompt de lancement, règles communes, liste des contrats, acquis, liste des prompts | chaque prompt |
| `prompt-NN.md` | un prompt : `# Prompt 03 — Titre`, ligne `Modèle`, ligne `Contrats à lire`, corps | son prompt |
| `contrat-<sujet>.md` | un contrat figé (signatures, formats, valeurs initiales) | les prompts qui le citent |
| `contexte.md` | faits établis, constats, décisions, suite | jamais par un prompt |

## Budget de tokens

Un prompt lit l'index, son fichier et ses contrats : tout ce qui est dans l'index est payé par chaque prompt. D'où :

- **Contrat de plus de 10 lignes ou d'un tableau : dans `contrat-<sujet>.md`**, jamais dans l'index. L'index ne garde qu'un lien et une ligne de résumé. Découper un contrat par lecteur : un prompt ne doit pas lire ce qu'il n'utilise pas.
- **Chaque prompt cite ses contrats** sous la ligne `Modèle`, séparée d'elle par une ligne vide : `Contrats à lire : [contrat-x.md](contrat-x.md).` Pas de citation si le prompt n'en a pas besoin. Chaque contrat doit être cité par au moins un prompt et lié depuis l'index.
- **Orchestrateur Haiku** : l'index est lancé par une session `Haiku, thinking low`. Elle ne fait que lancer chaque prompt « À faire » dans l'ordre de la liste `## Prompts`, dans un sous-agent au modèle et à l'effort de sa ligne `Modèle`. Elle ne lit ni les prompts ni les contrats, ne code, ne valide pas ; elle écrit et commit l'index seul. Sa procédure est le skill `/launch-plan` (`.claude/skills/launch-plan/SKILL.md`) : c'est la seule source de cette procédure.
- **Contrat codé** : remplacer son contenu par un lien vers le fichier source et une ligne de résumé, ou supprimer `contrat-<sujet>.md` (et ses citations) si plus aucun prompt ne le lit.
- **Modèle et effort au plus bas qui suffit**, choisis d'après le risque du prompt, pas sa taille. L'escalade du skill (un cran d'effort, puis de modèle) rattrape un échec : partir bas coûte moins qu'un cran de trop sur chaque prompt.
  - Haiku `low` : mécanique (docs, renommages, finalisation) ; Haiku `medium` : code de plomberie guidé par un contrat précis (chargement de configuration, schéma, champ d'en-tête).
  - Sonnet `low` : code borné sur plusieurs fichiers dont le prompt donne les points d'entrée ; Sonnet `medium` : modification du solveur ou d'un comportement existant ; `high` seulement pour un invariant fin (empreintes au bit près, déterminisme, 0 allocation dans le pas) au cœur du prompt.
  - Ce qui permet de descendre d'un cran : ligne « Fichiers de départ » avec symboles et lignes, contrat figé, scénarios `RG_ONLY` nommés, choix de conception déjà tranchés dans le prompt. Le sous-agent ne doit pas avoir à chercher ni à décider.
- Un prompt vise 3 Ko (avertissement au-delà) ; au-delà, le scinder ou en sortir les listes de valeurs dans un contrat.
- Index : pas de prose de conception (elle va dans `contexte.md`), `Acquis` limité à 1 à 3 lignes par prompt fait, chacune commençant par `- Prompt NN : `.
- **« Acquis » porte les noms exacts** que le prompt suivant doit réutiliser : types, méthodes, chemins, noms de scénarios, valeurs mesurées. Un prompt suivant lit ces lignes au lieu de `contexte.md` ; une ligne vague (« moteur ajusté ») ne sert à rien.
- **Contrats et code** : `check_plans.py` avertit si un identifiant en backticks d'un contrat (`Type`, `Type.Membre`) cité par un prompt `Fait` n'existe pas dans `src/`. Un nom renommé se corrige dans le contrat ; un identifiant prévu pour un prompt suivant déclenche aussi l'avertissement.

## Conventions

- Prompts numérotés `Prompt 01`, `Prompt 02`, etc. Un numéro ne change jamais une fois attribué. La section `## Prompts` de l'index les liste dans l'ordre d'exécution, qui peut différer de l'ordre des numéros : `- [Prompt 03 — Titre](prompt-03.md) — À faire`, suivi au besoin de `— dépend de 01, 02` (champ machine-lisible : le checker vérifie qu'il pointe vers un prompt listé plus haut). Le parallélisme se note en texte libre (`— vague 1, parallélisable`).
- Le statut n'existe que dans cette liste : `À faire` ou `Fait`. Un prompt qui n'est plus voulu est retiré, avec la raison dans les décisions de `contexte.md`.
- L'index commence, juste après son titre, par `Orchestrateur : Haiku, thinking low`.
- Chaque prompt précise sous son titre une ligne `Modèle : <modèle>, thinking <niveau>` (par exemple `Modèle : Haiku, thinking low`). `<modèle>` : Haiku, Sonnet ou Opus (version facultative). `<niveau>` : low, medium, high, xhigh ou max. Choisir le moins coûteux suffisant : Haiku pour le mécanique, Sonnet pour le code délicat, Opus seulement avec une justification écrite sur la même ligne. Le modèle peut être ajusté tant que le prompt est `À faire`.
- Prompt de lancement : une ligne, `/launch-plan NN-<chantier>`, dans une session réglée sur `Haiku`, effort `low`.
- Sous-agent : reçoit le fichier du prompt, l'index et les contrats cités, et rien d'autre. Il exécute le prompt, fait son commit (ci-dessous) et rend un compte rendu de 5 lignes au plus, qui donne le statut et les lignes « Acquis » proposées. **Il n'écrit pas dans l'index.**
- Orchestrateur : un sous-agent à la fois, sauf prompts parallélisables selon la liste et les règles de `CLAUDE.md`. Il s'arrête au premier prompt bloqué dont dépendent les suivants et le signale. **Il est seul à écrire l'index** (statut et « Acquis ») et à le commiter, après chaque sous-agent terminé ; deux sous-agents parallèles ne touchent donc jamais le même fichier. Escalade : voir le skill (un cran d'effort, puis un cran de modèle, puis arrêt).
- Règles communes : 5 lignes au plus, uniquement ce qui est propre au chantier. Elles ne recopient pas `AGENTS.md`.
- **Validation : la règle est dans `AGENTS.md`, section « Validation ».** Le plan n'en écrit que l'exception : chaque prompt itère sur ses scénarios ciblés (`RG_ONLY`) sans lancer la suite headless complète ; le dernier prompt lance la suite headless complète (une commande, parallèle) puis la validation complète avec Godot. Ni les règles communes ni les prompts ne recopient ces commandes.
- **Dernier prompt réservé à la finalisation** : documentation, validation complète, corrections éventuelles, archivage. Pas de nouvelle fonctionnalité. Modèle `Haiku, thinking low`. Une correction de code délicate est confiée à un sous-agent `sonnet` que le prompt demande explicitement.
- Les plans antérieurs en un seul fichier (`NN-<chantier>.md`) restent valides jusqu'à leur archivage ; ne pas les convertir en cours d'exécution.
- Branche et worktree dédiés : un plan s'implémente dans un worktree séparé du dépôt principal, sur une branche `feature/<chantier>`. Démarrage avec fetch et base distante : `./tools/plan-start.ps1 -Name <chantier>` (ou prise directe d'un emplacement depuis `origin/main` à jour avec `./tools/worktree-slot.ps1 -Branch feature/<chantier> -From origin/main`). Tout le travail, y compris celui des sous-agents, se fait dans ce worktree, par chemins absolus. Le dépôt principal reste sur `main`.

## Fin de prompt et fin de plan

- Prompt terminé et validé : l'orchestrateur (ou la session seule) fait passer sa ligne à `Fait` dans l'index et ajoute à « Acquis » 1 à 3 lignes (voir plus haut). Un contrat codé devient un lien vers son fichier source et une ligne de résumé.
- Plan déjà en cours avant cette règle (`Orchestrateur : aucun`) : il garde son ancien mode jusqu'à sa fin ; `check_plans.py` accepte les deux formes.
- **Obligatoire à la fin de chaque prompt `Fait`, par le sous-agent** : commit des fichiers du prompt, sans l'index, avec des chemins explicites, jamais sur `main`. Avant ce commit : `python -I tools/check_plans.py` (code de retour non nul en cas d'erreur). Puis compte rendu avec le statut et les lignes « Acquis » proposées. Prompt `Bloqué` : aucun commit, l'arbre reste en l'état pour la tentative suivante, qui le reprend (voir le skill).
- **Une session seule (sans orchestrateur)** : elle inscrit le statut et « Acquis » dans l'index, puis commit l'index seul, comme l'orchestrateur.
- **Orchestrateur, après chaque sous-agent** : inscrit le statut et « Acquis » dans l'index, puis commit l'index seul (`docs(plan NN): ...`).
- Checklist de fin de plan, dans l'ordre :
  1. Tous les prompts sont `Fait`, `tools/check_plans.py` ne signale aucune erreur, et `./tools/verify-quick.ps1` complet est passé.
  2. **Obligatoire à la fin du dernier prompt** : `git mv` du dossier du plan vers `docs/plans/archives/`, liens qui le citent corrigés, puis commit. Ne jamais archiver un plan partiellement fait.
  3. Demander à l'utilisateur de tester la branche en jeu, en indiquant quoi tester et comment la lancer.
  4. Merger vers `main` puis pousser : dans le dépôt principal, sur `main` à jour et arbre propre, `git merge --no-ff feature/<chantier>` puis `git push origin main`.
  5. Libérer : `./tools/worktree-slot.ps1 -Release <chemin du worktree>`. La branche `feature/<chantier>` reste.
  Une fois ces étapes faites, lister à l'utilisateur ce qui reste à tester en jeu.
