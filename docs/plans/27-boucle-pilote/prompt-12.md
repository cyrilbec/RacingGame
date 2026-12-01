# Prompt 12 — Finalisation

Modèle : Haiku, thinking low

- **Objectif et périmètre** : documentation, validation complète et archivage, sans nouvelle fonctionnalité.
- **Documentation :**
  - `docs/ARCHITECTURE.md` :
    - « Flux d'une commande » : axes rapides du worker, `FastAxisChannel`, priorité du chemin de l'image pour le numérique ;
    - « Threads » : le worker DirectInput publie les axes ;
    - « Règles » : un rejeu de révision différente est refusé ; `SolverRevision` s'incrémente avec les empreintes.
  - `docs/replay.md` : enregistrement des tours du joueur, dossier `replays/`, 50 fichiers, `last.rgrp`.
  - `src/RacingGame.Physics.Headless/README.md` : `solverRevision` et `--update-fingerprints`.
  - `src/RacingGame.Host/README.md` : `HealthView` et `HostEventKind.SimulationFault`. Retirer le lien mort vers `contrat-frameview.md` (aussi en commentaire dans `FrameView.cs:70` et `FrameView.Dynamics.cs:7`).
- **Validation** : `./tools/verify-quick.ps1` complet depuis la racine. Une correction de code délicate passe par un sous-agent `sonnet`.
- **Archivage** : `git mv docs/plans/27-boucle-pilote docs/plans/archives/`, liens corrigés, commit.
- **Essai en jeu à demander** : Porsche 992 GT3 R, Imola.
  - Volant plus direct à la Variante Alta, sans oscillation.
  - Un tour franchi produit un fichier dans `replays/`, qui se rejoue.
  - FFB stable après un essai de 10 min.
