# Prompt 02 — Projets Frontend et Host, analyseurs AOT

Modèle : Haiku, thinking medium

Contrats à lire : [contrat-projets.md](contrat-projets.md).

- Objectif et périmètre : créer `src/RacingGame.Frontend/RacingGame.Frontend.csproj` et `src/RacingGame.Host/RacingGame.Host.csproj` (copier la forme de `src/RacingGame.Audio/RacingGame.Audio.csproj`), avec les références du contrat. Ajouter les références dans Client et Headless, et les projets à la solution. Ajouter `IsAotCompatible` aux projets listés (sans `WarningsAsErrors`). Un fichier `AssemblyMarker.cs` vide de logique par projet si le SDK l'exige.
- Fichiers de départ : `src/RacingGame.Physics.Headless/ArchitectureScenarios.cs` (`Graph` ~15-29, `Verify` ~45-53) ; `docs/ARCHITECTURE.md` (tableau « Modules », lignes ~9-20) ; les `.csproj` de `src/`.
- Avertissements AOT : `dotnet build src/<solution> -c Release 2>&1 | Select-String -Pattern 'IL[23]\d{3}' | Group-Object { $_ -replace '.*(IL[23]\d{3}).*','$1' } | Select-Object Name,Count`, et la liste des fichiers concernés. La reporter dans le compte rendu (lignes « Acquis » : codes, nombres, fichiers). Ne pas les corriger ici.
- Ne pas toucher à `RacingGame.Physics` hormis son `.csproj` (propriété seule).
- Scénarios d'itération : `RG_ONLY=architecture` ; fin de prompt : headless complet.
- Critère de sortie : build sans erreur, scénario « architecture » vert avec le nouveau graphe, tableau de `ARCHITECTURE.md` à jour, avertissements AOT relevés.
