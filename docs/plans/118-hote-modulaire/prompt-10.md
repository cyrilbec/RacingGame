# Prompt 10 — Finalisation

Modèle : Haiku, thinking low

- Documentation : `docs/ARCHITECTURE.md` (« Chemins de présentation », « Points d'extension », « Couplages à surveiller » : liste unique `HostFeatures.All`, écrivain unique, désactivation ; grep des titres, retouches ciblées) ; `src/RacingGame.Host/README.md` (section `Présentation (Host/Presentation)` mise à jour vers `Features/`) ; `src/RacingGame.Physics.Headless/README.md` si les scénarios y sont listés.
- Validation : suite headless complète, banc natif (`./tools/native/run-bench.ps1` : le coût du `Tick` a pu changer ; signaler tout `AVERT` et le confirmer au repos), puis `./tools/verify-quick.ps1` complet. Correction de code délicate : sous-agent `sonnet` demandé explicitement.
- Archivage selon `docs/plans/README.md`, « Fin de prompt et fin de plan ».
- Essais en jeu à demander à l'utilisateur : une spéciale avec adversaires, pluie et oiseaux, puis la même tout éteint (adversaires, saisons, bas-côtés, audio, traces) ; rendu, HUD, caméras (dont mode photo et rejeu) et essuie-glaces identiques à l'avant-refonte.
- Critère de sortie : suite, banc et `verify-quick` verts, plan archivé.
