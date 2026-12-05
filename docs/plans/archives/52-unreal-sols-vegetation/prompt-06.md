# Prompt 06 — Finalisation

Modèle : Haiku, thinking low.

- Objectif et périmètre : finalisation seulement. Documentation : `src/clients/RacingGame.Client.Unreal/README.md` (sols, arbres, herbe, import de Sebring). Validations et corrections éventuelles.
- Fichiers de départ : document ci-dessus, `docs/plans/README.md` (clôture).
- Scénarios d'itération : suite headless complète, `./tools/verify-quick.ps1 -Client all`, `capture-track-render.ps1 -Tag p06 -Stage sebring -State tous -Quality Haut`.
- Critère de sortie : suite et verify-quick verts (échecs préexistants signalés) ; essais en jeu listés (tour de Sebring : LOD, herbe) ; plan archivé.
