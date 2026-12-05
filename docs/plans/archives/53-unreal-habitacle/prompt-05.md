# Prompt 05 — Finalisation

Modèle : Haiku, thinking low.

- Objectif et périmètre : finalisation seulement. Documentation : `src/clients/RacingGame.Client.Unreal/README.md` (rétroviseurs, écrans, vues `cockpit`), `docs/portage-moteur.md` (écrans redessinés par le client). Validations et corrections éventuelles.
- Fichiers de départ : documents ci-dessus, `docs/plans/README.md` (clôture).
- Scénarios d'itération : suite headless complète, `./tools/verify-quick.ps1 -Client all`, `capture-track-render.ps1 -Tag p05 -Views car -State tous -Quality Haut`.
- Critère de sortie : suite et verify-quick verts (échecs préexistants signalés) ; essais en jeu listés ; plan archivé.
