# Prompt 10 — Projet launcher et règles

Modèle : Sonnet, thinking low

Contrats à lire : [contrat-launcher.md](contrat-launcher.md).

- Objectif et périmètre : créer `src/RacingGame.Launcher` (section « Projet ») avec une fenêtre vide titrée « RacingGame » ; l'ajouter à `RacingGame.sln` ; appliquer les « Règles d'architecture » dans `ArchitectureScenarios`, et le scénario « frontière : launcher » dans `FrontiereScenarios`.
  - Résultat attendu : `dotnet run --project src/RacingGame.Launcher` ouvre une fenêtre ; « architecture » et « frontière » verts ; un jeton `RacingGame.Physics` ajouté pour essai dans le launcher fait échouer « frontière : launcher » (essai non commité).
- Fichiers de départ : `src/RacingGame.Physics.Headless/ArchitectureScenarios.cs` (`Graph` ~15, NuGet ~80, `VerifyAot` ~236-246), `FrontiereScenarios.cs`, `RacingGame.sln`, `src/Directory.Build.props`.
- Mettre à jour la table « Modules » et la règle NuGet de `docs/ARCHITECTURE.md` dans le même commit (règle « Dépendances »).
- Scénarios d'itération : `RG_ONLY=architecture|frontière` ; fin de prompt : headless complet, `dotnet build RacingGame.sln`.
- Critère de sortie : scénarios verts, solution compilée, fenêtre ouverte.
