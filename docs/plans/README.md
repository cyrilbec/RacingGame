# Plans : format et création

Règles pour créer ou restructurer un plan. Pour exécuter un prompt, ce fichier est inutile : lire l'index, le fichier du prompt et les `contrat-*.md` qu'il cite, rien d'autre (ni les autres prompts, ni `contexte.md`, ni les archives). Partir de `_modele/`. Vérifier avec `python -I tools/check_plans.py`.

## Structure d'un plan

Un plan est un dossier `docs/plans/NN-<chantier>/`. `NN` à deux chiffres, unique, attribué à la création et jamais réutilisé ; `<chantier>` en minuscules sans espaces. L'archive garde le même nom.

| Fichier | Contenu | Lu par |
|---|---|---|
| `index.md` | `Orchestrateur`, objectif, prompt de lancement, règles communes, liste des contrats, acquis, liste des prompts | chaque prompt |
| `prompt-NN.md` | un prompt : `# Prompt 03 — Titre`, ligne `Modèle`, ligne `Contrats à lire`, corps | son prompt |
| `contrat-<sujet>.md` | un contrat figé (signatures, formats, valeurs initiales) | les prompts qui le citent |
| `contexte.md` | faits établis, constats, décisions, suite | jamais par un prompt |

## Budget de tokens

Un prompt lit l'index, son fichier et ses contrats : tout ce qui est dans l'index est payé par chaque prompt. D'où :

- **Index : 4 096 octets au plus** (contrôlé par `check_plans.py`). Objectif visé : 3 Ko.
- **Contrat de plus de 10 lignes ou d'un tableau : dans `contrat-<sujet>.md`**, jamais dans l'index. L'index ne garde qu'un lien et une ligne de résumé. Découper un contrat par lecteur : un prompt ne doit pas lire ce qu'il n'utilise pas.
- **Chaque prompt cite ses contrats** sous la ligne `Modèle`, séparée d'elle par une ligne vide : `Contrats à lire : [contrat-x.md](contrat-x.md).` Pas de citation si le prompt n'en a pas besoin. Chaque contrat doit être cité par au moins un prompt et lié depuis l'index.
- **Orchestrateur Haiku** : l'index est lancé par une session `Haiku, thinking low`. Elle ne fait que lancer chaque prompt « À faire » dans l'ordre de la liste `## Prompts`, dans un sous-agent au modèle et à l'effort de sa ligne `Modèle`. Elle ne lit ni les prompts ni les contrats, ne code, ne valide, ne commit pas. Les dépendances et parallélismes s'écrivent dans la liste `## Prompts` (« vague 2, après prompt 01 ») ; un prérequis bloquant tient en 2 lignes dans l'index.
- **Contrat codé** : remplacer son contenu par un lien vers le fichier source et une ligne de résumé, ou supprimer `contrat-<sujet>.md` (et ses citations) si plus aucun prompt ne le lit.
- Un prompt vise 3 Ko (avertissement au-delà) ; au-delà, le scinder ou en sortir les listes de valeurs dans un contrat.
- Index : pas de prose de conception (elle va dans `contexte.md`), `Acquis` limité à 1 à 3 lignes par prompt fait.

## Conventions

- Prompts numérotés `Prompt 01`, `Prompt 02`, etc. Un numéro ne change jamais une fois attribué. La section `## Prompts` de l'index les liste dans l'ordre d'exécution, qui peut différer de l'ordre des numéros : `- [Prompt 03 — Titre](prompt-03.md) — À faire`, suivi au besoin de `— <vague, dépendances>`.
- Le statut n'existe que dans cette liste : `À faire` ou `Fait`. Un prompt qui n'est plus voulu est retiré, avec la raison dans les décisions de `contexte.md`.
- L'index commence, juste après son titre, par `Orchestrateur : Haiku, thinking low`.
- Chaque prompt précise sous son titre une ligne `Modèle : <modèle>, thinking <niveau>` (par exemple `Modèle : Haiku, thinking low`). `<modèle>` : Haiku, Sonnet ou Opus (version facultative). `<niveau>` : low, medium, high, xhigh ou max. Choisir le moins coûteux suffisant : Haiku pour le mécanique, Sonnet pour le code délicat, Opus seulement avec une justification écrite sur la même ligne. Le modèle peut être ajusté tant que le prompt est `À faire`.
- Prompt de lancement : 2 lignes au plus, à coller tel quel dans une nouvelle session réglée sur `Haiku`, effort `low`. Il dit à l'orchestrateur de lancer chaque prompt « À faire » dans l'ordre, chacun dans un sous-agent du modèle de sa ligne `Modèle`, et de ne lire que l'index.
- Sous-agent : reçoit le fichier du prompt, l'index et les contrats cités, et rien d'autre. Il exécute le prompt, puis fait la fin de prompt (ci-dessous) et rend un compte rendu de 5 lignes au plus.
- Orchestrateur : un sous-agent à la fois, sauf prompts parallélisables selon la liste et les règles de `CLAUDE.md`. Il s'arrête au premier prompt bloqué dont dépendent les suivants et le signale. Si un sous-agent bute deux fois sur le même point, il relance ce prompt avec un cran d'effort de plus, puis un modèle de plus.
- Règles communes : 5 lignes au plus, uniquement ce qui est propre au chantier. Elles ne recopient pas `AGENTS.md`.
- **Validation réservée au dernier prompt** : les prompts intermédiaires ne lancent que leurs scénarios ciblés (`RG_ONLY`) ; `./tools/verify-quick.ps1` (complet ou `-HeadlessOnly`) n'est lancé que par le dernier prompt du plan. Chaque plan le rappelle dans ses règles communes et ses prompts ne citent pas de validation complète avant ce dernier prompt.
- **Dernier prompt réservé à la finalisation** : documentation, validation complète, corrections éventuelles, archivage. Pas de nouvelle fonctionnalité. Modèle `Haiku, thinking low`. Une correction de code délicate est confiée à un sous-agent `sonnet` que le prompt demande explicitement.
- Les plans antérieurs en un seul fichier (`NN-<chantier>.md`) restent valides jusqu'à leur archivage ; ne pas les convertir en cours d'exécution.
- Branche dédiée : avant le premier prompt, tirer `feature/<chantier>` depuis `main` à jour (ou reprendre celle du plan).

## Fin de prompt et fin de plan

- Prompt terminé et validé : sa ligne passe à `Fait` dans l'index, et « Acquis » reçoit 1 à 3 lignes (fichiers créés, valeurs mesurées, écart au plan). Un contrat codé devient un lien vers son fichier source et une ligne de résumé.
- Plan déjà en cours avant cette règle (`Orchestrateur : aucun`) : il garde son ancien mode jusqu'à sa fin ; `check_plans.py` accepte les deux formes.
- **Obligatoire à la fin de chaque prompt (par le sous-agent), dans cet ordre** : déclarer le prompt `Fait` dans l'index (ligne `## Prompts` + « Acquis »), puis commit des fichiers du prompt (y compris l'index) avec des chemins explicites, jamais sur `main`. Avant ce commit : `python -I tools/check_plans.py` (code de retour non nul en cas d'erreur).
- Checklist de fin de plan, dans l'ordre :
  1. Tous les prompts sont `Fait`, `tools/check_plans.py` ne signale aucune erreur, et `./tools/verify-quick.ps1` complet est passé.
  2. **Obligatoire à la fin du dernier prompt** : `git mv` du dossier du plan vers `docs/plans/archives/`, liens qui le citent corrigés, puis commit. Ne jamais archiver un plan partiellement fait.
  3. Demander à l'utilisateur de tester la branche en jeu, en indiquant quoi tester et comment la lancer.
  4. Merger vers `main` (`git merge --no-ff feature/<chantier>` depuis `main`) seulement après son accord explicite. Si l'utilisateur demande des corrections, les faire sur la branche et reprendre à l'étape 3.
