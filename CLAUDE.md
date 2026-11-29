@AGENTS.md

# Claude Code

Les règles du projet sont dans `AGENTS.md`, importé ci-dessus. Ce fichier ne contient que ce qui est propre à Claude Code.

## Sous-agents

- Haiku pour le mécanique, sonnet pour le code délicat, jamais opus par défaut.
- Parallèle seulement pour des tâches indépendantes : fichiers distincts, un seul build ou une seule instance de Godot à la fois, ou worktree séparé.
- Prompt autonome et borné. Compte rendu de 5 lignes au maximum.
- Pas de sous-agent pour moins de trois recherches : il repart sans contexte.

## Coût

- Sonnet par défaut. Opus seulement pour un choix d'architecture ou après deux échecs de Sonnet sur la même tâche.
- Demande imprécise : demander le fichier, le symbole ou le scénario plutôt qu'explorer.
- Tâche longue : `/compact` à mi-parcours, en gardant le plan, les fichiers touchés et les échecs.
