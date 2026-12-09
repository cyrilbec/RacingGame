# Prompt 03 — Précalcul et calibrage de la force

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-donnees-ia.md](contrat-donnees-ia.md), [contrat-pilote.md](contrat-pilote.md).

- Objectif : commande headless `--ai-precompute [--vehicles content/vehicles] [--only-vehicle <id>] [--only-stage <id>]` qui écrit `content/stages/<stage>/ai/<vehicule>.json` pour chaque couple voiture × circuit en boucle.
- Fichiers de départ : `src/RacingGame.Physics.Headless/HeadlessOptions.cs` (~115, `--ai-lap`), `Program.cs` (~159), `CalibrationScenarios.cs` (`MeasureEnvelope` ~387), `AiDriverScenarios.cs` (`CapabilityOf` ~19), `src/RacingGame.AI/OptimalLapSearch.cs` (`Run` ~141), `LapSimulation.cs`. Code dans un nouveau `src/RacingGame.Physics.Headless/AiPrecompute.cs`.
- Prérequis : plan 97 fusionné dans `main` puis dans cette branche (`OptimalTrajectoryFile`, 15 fichiers `.optimal.json`) ; sinon `Bloqué (échec : plan 97 absent)`.
- Étapes par couple : lecture du `.optimal.json` (ligne, vitesses, anticipations, capacité, `ReferenceLapSeconds` = `lapSeconds`) → pour chaque force `s` (0,80 … 1,00) : dichotomie de `k` ∈ [0,70 ; 1,06], 10 itérations, sur la moyenne de 2 tours lancés (1 d'échauffement, persona graine 1, force `s`) visant `T(s)` ; un tour invalide compte comme trop rapide. À 1,00, si la cible est hors d'atteinte, garder le plus grand `k` valide. `k` croissant avec `s` exigé, sinon erreur.
- Tours de calibrage : `LapRunOptions.TireStart = TireStartConditions.Optimal(in specs, 20f)`, comme le tour de référence du `.optimal.json` (plan 98).
- Brancher d'abord la persona au mode trajectoire d'`AiDriver` (contrat du pilote, « Mode trajectoire ») ; « IA pilote : » reste vert.
- D'abord Mercedes AMG GT3 / Sebring seul : relever la durée. Puis les 15 couples (en parallèle, un processus par couple). Budget avec le plan 97 : 2 h au total sur 16 cœurs ; s'il est dépassé, réduire le nombre d'itérations de la dichotomie et le noter dans « Acquis ».
- Scénarios (`AiTrackDataScenarios.cs`) :
  - « IA données : à jour » : chaque fichier de `content/stages/*/ai/` donne `Ok` (`SolverChanged` → `AVERT`) ; chaque couple en boucle a son fichier ; message d'échec = commande de régénération du couple.
  - « IA force : loi des chronos (mercedes, sebring) » : pour chaque point, tour mesuré dans [0,995 ; 1,005] · `T(s)` (1,00 : ≤ 1,01 · `Tref`) et strictement croissant quand `s` baisse.
- Scénarios d'itération : `RG_ONLY=IA données|IA force`.
- Critère de sortie : 15 fichiers commités, scénarios verts, durée du précalcul notée.
