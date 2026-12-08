# Prompt 01 — Données IA : format, lecture, empreinte

Modèle : Haiku, thinking medium

Contrats à lire : [contrat-donnees-ia.md](contrat-donnees-ia.md).

- Objectif : créer `AiTrackData`, `AiStrengthPoint`, `AiTrackDataFile`, `AiTrackDataStatus` et `StrengthLaw` exactement comme le contrat, dans `src/RacingGame.AI/`. Rien n'est encore écrit dans `content/`.
- Fichiers de départ : `src/RacingGame.AI/DriverCapability.cs` (constructeur), `src/RacingGame.AI/TrackLimits.cs` (`TrackLimits`, extension vers `CorridorOptions`), `src/RacingGame.AI/DrivableCorridor.cs` (constructeur, `Count`). JSON : `System.Text.Json` avec un `JsonSerializerContext` source-généré (projet AOT : pas de réflexion), sur le modèle d'un contexte existant (`grep -rn "JsonSerializerContext" src/RacingGame.Host src/RacingGame.Session`).
- Scénarios headless (nouveau fichier `src/RacingGame.Physics.Headless/AiTrackDataScenarios.cs`, enregistrés dans `Program.cs` à côté des scénarios `OptimalLapScenarios`) :
  - « IA données : aller-retour » : un `AiTrackData` construit à la main (5 points de force) → `Save` dans un dossier temporaire → `TryLoad` = `Ok` et champs égaux.
  - « IA données : empreinte » : `SourceHash` de deux octets `"a"`, `"b"`, révision 1 = valeur calculée une fois et écrite en dur dans le scénario ; un octet changé → `Stale` ; `solverRevision` différent seul → `SolverChanged`.
  - « IA données : loi de force » : `LapRatio(0,8) = 1,07`, `LapRatio(1) = 1`, `LapRatio(0,5) = 1,07` (borné) à 1e-6 ; `SpeedFactorAt` interpole et borne.
- Scénarios d'itération : `RG_ONLY=IA données`.
- Critère de sortie : les trois scénarios passent ; build sans avertissement.
