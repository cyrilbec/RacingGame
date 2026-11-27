@AGENTS.md

# Claude Code

Les règles du projet sont dans `AGENTS.md`, importé ci-dessus. Ce fichier ne contient que ce qui est propre à Claude Code.

## Sous-agents

- Seulement sur demande explicite de l'utilisateur.
- Si demandé : haiku pour le mécanique, sonnet pour le code délicat, jamais opus par défaut.
- Parallèle seulement pour des tâches indépendantes : fichiers distincts, un seul build ou une seule instance de Godot à la fois, ou worktree séparé.
- Prompt autonome et borné. Compte rendu de 5 lignes au maximum.
