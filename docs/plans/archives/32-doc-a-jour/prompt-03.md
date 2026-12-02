# Prompt 03 — Règles de rédaction et retrait de l'historique

Modèle : Haiku, thinking medium

Contrats à lire : [contrat-redaction.md](contrat-redaction.md).

- **Objectif** : inscrire les règles et retirer l'historique des docs de référence, sauf du README du banc (le prompt 05 le réécrit).
- **Règles** : remplacer le contenu de la section « Documentation » de `docs/regles-agents.md` par les trois puces existantes, auxquelles s'ajoutent les puces « Règles » du contrat (dédoublonner). Ne pas toucher `AGENTS.md`.
- **Historique** : traiter les fichiers dans cet ordre. `python -I tools/check_docs.py` donne leur avertissement `historique` :
  - `docs/force-feedback.md` (39 marqueurs) ;
  - `src/RacingGame.Physics/README.md` ;
  - les trois `src/RacingGame.Client/vehicles/*/SPECIFICATIONS.md` ;
  - `docs/ARCHITECTURE.md`, `docs/vehicle-calibration.md`, `docs/PHYSICS.md`, `docs/replay.md`, `docs/degats.md`, `src/RacingGame.Client/Track/README.md`.
- **Méthode** : appliquer les garde-fous du contrat, pour chaque fichier. Mesurer les nombres avant et après avec un court script Python lancé depuis le dossier scratchpad, hors dépôt.
- **Validation** : `python -I tools/check_docs.py` sort à 0, et l'avertissement `historique` a disparu des fichiers traités, ou il en reste au plus 5 marqueurs justifiés. Pas de build, aucun `.cs` touché.
- **Compte rendu** : marqueurs avant et après par fichier, décomptes de nombres identiques (oui ou non, avec les écarts expliqués).
- **Critère de sortie** : commit `docs(plan 32): prompt 03 règles et historique`.
