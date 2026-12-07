# Prompt 05 — Finalisation

Modèle : Haiku, thinking low

- Objectif : validation complète et archivage. Pas de nouvelle fonctionnalité.
- Banc obligatoire (hôte modifié au prompt 03) : commande de la section « Validation » d'`AGENTS.md` avec `--bench`, un contrôle à la fois ; signaler tout `AVERT` de cadence.
- Validation : `./tools/unreal/prepare.ps1` sans rien d'absent, puis suite headless complète et `./tools/verify-quick.ps1 -Client all` depuis la racine du worktree. Une correction délicate passe par un sous-agent `sonnet`.
- Archivage : checklist de fin de plan de `docs/plans/README.md`. Compte rendu : contenu de la table `UnrealNotRead`, essais en jeu restants (Godot et Unreal lancés en même temps, chacun avec son dossier utilisateur : aucune gêne, le volant reste au premier qui l'ouvre).
