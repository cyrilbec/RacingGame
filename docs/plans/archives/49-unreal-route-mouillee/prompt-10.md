# Prompt 10 — Finalisation

Modèle : Haiku, thinking low.

- Objectif et périmètre : finalisation seulement. Documentation : `src/clients/RacingGame.Client.Unreal/README.md` (calque de route, traces, états `route`, `-RoadDebug`), `docs/portage-moteur.md` (API version 3, 21 exports), `src/RacingGame.Host/README.md`. Planche finale et validations ; corrections éventuelles.
- Fichiers de départ : documents ci-dessus, `docs/plans/README.md` (clôture et archivage).
- Scénarios d'itération : suite headless complète, `./tools/verify-quick.ps1 -Client all` depuis la racine, `capture-track-render.ps1 -Tag p10 -State route -Quality Haut -Resolution 3440x1440`.
- Critère de sortie : suite et verify-quick verts (échecs préexistants signalés) ; planche `p10` complète ; essais en jeu restants listés (pluie constante à Imola : flaques animées, film, traces) ; plan archivé.
