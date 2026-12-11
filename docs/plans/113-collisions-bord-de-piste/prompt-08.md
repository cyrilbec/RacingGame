# Prompt 08 — Banc 2 000 Hz par circuit

Modèle : Sonnet, thinking low

Contrats à lire : [contrat-banc.md](contrat-banc.md).

- Objectif : banc de cadence et banc `TracksidePilot` paramétrés par `--stage`, manifeste chargé ; mesures sur les 4 circuits.
- Fichiers de départ : `src/RacingGame.Physics.Headless/Bench/RealtimeBench.cs` (`TracksidePilot` ~37, `Physics2000HzRealtime` ~78-87), `Program.cs` (`Sebring()` ~261, `LoadStage` ~139-144, bancs ~280 et ~903-904, `--stage` ~1044), `HeadlessOptions.cs:~85`. Commande de banc : `docs/regles-agents.md`, section « Validation ».
- Sans `--stage`, comportement et sortie actuels inchangés.
- Mesurer, machine au repos, chaque circuit doté d'un manifeste ; un `AVERT` se confirme par une seconde mesure au repos.
- Scénarios d'itération : aucun (banc) ; `RG_ONLY=bord de piste` pour la non-régression.
- Critère de sortie : Acquis au format du contrat (circuit, mobiles, µs endormis / actifs, `AVERT`) et verdict de la règle de grille (« requise » ou « inutile »).
