# Prompt 04 — Finalisation

Modèle : Haiku, thinking low (documentation, validations, archivage ; correction délicate confiée à un sous-agent sonnet).

- Objectif : documenter, valider tout, archiver. Aucune nouvelle fonctionnalité.
- Documentation : `src/RacingGame.Launcher/README.md`, nouvelle section `## Performances graphiques` avant `## Retour de force` : où se trouve le réglage (page Graphismes, groupe Image), « Préréglage » = masquées, effet au démarrage suivant, lignes affichées (reprendre la colonne « Ligne » de `docs/plans/93-perf-graphique/contrat-overlay.md`), `n/d` quand le moteur n'expose pas la mesure.
- Validations, depuis la racine du worktree : suite headless complète ; `./tools/verify-quick.ps1 -Client all` (Godot lancé ici seulement ; Unreal absent = `AVERT` signalé). `-ImportAssets` si des ressources restent à importer.
- Échec : vérifier s'il est préexistant (`git stash`) ; s'il vient de ce plan, le corriger (code délicat : sous-agent `sonnet`).
- Avant de demander l'essai Unreal : `./tools/unreal/prepare.ps1` doit finir sans rien d'absent ni de périmé.
- Archivage : `git mv docs/plans/93-perf-graphique docs/plans/archives/93-perf-graphique`, liens corrigés, commit.
- Essai en jeu à demander : lanceur, Graphismes, « Performances graphiques » = Affichées ; session Godot puis Unreal (les deux en même temps aussi) : overlay en haut à droite, valeurs plausibles et rafraîchies, aussi en pause ; retour à Masquées : plus d'overlay au démarrage suivant. Mesures en plein écran 3440×1440, à annoncer comme telles.
