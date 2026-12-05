# Prompt 20 — Finalisation et essai en jeu

Modèle : Haiku, thinking low

- Objectif : documentation, contrôles ciblés, archivage. Pas de nouvelle fonctionnalité.
- Documentation : `content/stages/README.md` et les README des outils : clés nouvelles (`water`, `fountainJets`, `lights`, zone `rows`).
- Validation (exception à `AGENTS.md`, à écrire dans le compte rendu) : `RG_ONLY=dents :|json|frontière|architecture`, `python -I tools/check_docs.py`, `python -I tools/check_plans.py`.
- Archivage : checklist de `docs/plans/README.md`, sans merge.
- Compte rendu, à ajouter pour l'utilisateur : essai dans ce worktree (992 GT3 R, Long Beach) : vibreurs, murs et grillages de près, chaussée, épingle, marina et fontaine, tribunes, passages sous les ponts, pluie. Après le merge, dans le dépôt principal : `./tools/content/build-trackside.ps1 -Stage long_beach -Store` puis `./tools/content/sync-assets.ps1 -Collect`.
- Correction délicate : `Bloqué (échec : …)`, l'escalade s'en charge.
