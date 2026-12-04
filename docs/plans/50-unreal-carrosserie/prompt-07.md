# Prompt 07 — Finalisation

Modèle : Haiku, thinking low.

- Objectif et périmètre : finalisation seulement. Documentation : `src/clients/RacingGame.Client.Unreal/README.md` (matériaux de la voiture, `-Views car`), `docs/portage-moteur.md` (API version 4). Validations et corrections éventuelles.
- Fichiers de départ : documents ci-dessus, `docs/plans/README.md` (clôture).
- Scénarios d'itération : suite headless complète, `./tools/verify-quick.ps1 -Client all`, `capture-track-render.ps1 -Tag p07 -Views car -State tous -Quality Haut`.
- Critère de sortie : suite et verify-quick verts (échecs préexistants signalés) ; essais en jeu listés (paillettes en mouvement, disques au freinage, film sous la pluie) ; plan archivé.
