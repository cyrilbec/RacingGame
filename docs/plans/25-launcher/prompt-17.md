# Prompt 17 — Projet launcher et règles

Modèle : Sonnet, thinking low

Contrats à lire : [contrat-launcher.md](contrat-launcher.md).

- Objectif et périmètre : créer `src/RacingGame.Launcher` (section « Projet ») avec une fenêtre vide titrée « RacingGame » ; l'ajouter à `RacingGame.sln` et à `tools/rg-only-map.txt` ; appliquer les « Règles d'architecture » dans `ArchitectureScenarios` et le scénario « frontière : launcher » dans `FrontiereScenarios`.
  - Résultat attendu : `dotnet run --project src/RacingGame.Launcher` ouvre une fenêtre ; « architecture » et « frontière » verts ; un jeton `RacingGame.Physics`, puis un `Process.Start`, ajoutés pour essai dans le launcher font échouer « frontière : launcher » (essais non commités).
- Fichiers de départ : `src/RacingGame.Physics.Headless/ArchitectureScenarios.cs` (`Graph` ~15, NuGet ~79-81, `IsAotCompatible` ~218-245), `FrontiereScenarios.cs`, `RacingGame.sln`, `src/Directory.Build.props`, `tools/rg-only-map.txt`.
- Table « Modules » et règle NuGet de `docs/ARCHITECTURE.md` dans le même commit (règle « Dépendances »).
- Scénarios d'itération : `RG_ONLY=architecture|frontière` ; fin de prompt : mêmes scénarios, `dotnet build RacingGame.sln`.
- Critère de sortie : scénarios verts, solution compilée, fenêtre ouverte.
