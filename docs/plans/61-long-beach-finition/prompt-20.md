# Prompt 20 — Finalisation et essai en jeu

Modèle : Haiku, thinking low

- Objectif : documentation, contrôles ciblés, archivage. Pas de nouvelle fonctionnalité.
- Documentation : `content/stages/README.md` et les README des outils : clés nouvelles (`water`, `fountainJets`, `lights`, zone `rows` si le prompt 16 est fait).
- Validation : contrôles de la ligne « Contrôles » de chaque prompt, relancés ici : `RG_ONLY=dents :|json|frontière|architecture`, `python -I tools/check_docs.py`, `python -I tools/check_plans.py`. Si 15 ou 16 ont été faits après le 18 : chaîne, import et `verify_trackside.gd`.
- Archivage (checklist de `docs/plans/README.md`, sans merge) seulement si tous les prompts sont `Fait` ; sinon le dire.
- Compte rendu, à ajouter pour l'utilisateur : essai dans ce worktree (992 GT3 R, Long Beach) : vibreurs, murs et grillages de près, chaussée, épingle, palmiers, façades, marina et fontaine, passages sous les ponts, pluie, tribunes. Fusion : le plan 60 d'abord (la branche le contient). Après le merge, dans le dépôt principal : `./tools/content/build-trackside.ps1 -Stage long_beach -Store` puis `./tools/content/sync-assets.ps1 -Collect`.
- Correction délicate : `Bloqué (échec : …)`, l'escalade s'en charge.
