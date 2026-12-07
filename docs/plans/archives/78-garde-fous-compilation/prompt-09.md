# Prompt 09 — Scénario « garde-fous » par builds négatifs (en échec)

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-gardes.md](contrat-gardes.md).

- Objectif : nouveau `src/RacingGame.Physics.Headless/GardeFousScenarios.cs`, enregistré dans `Program.cs` sous le nom « garde-fous » : un cas par code (`RG0001`, `RS0030`, `RG1003`, `RG1004`, `RG0004`, `RG1005`, `RG1000`, G6, G7) selon la section « Preuves », plus un projet témoin conforme.
- Projets temporaires sous `Path.GetTempPath()`, construits par `dotnet build` (processus, sortie capturée) ; les fichiers communs sont copiés depuis `src/` à chaque passage pour suivre leurs modifications.
- Le scénario échoue tant que les garde-fous n'existent pas : c'est attendu (pas d'état « en attente »).
- Ne crée ni `Directory.Build.targets` ni analyseur (prompts 10 à 14).
- Scénarios d'itération : `RG_ONLY=garde-fous` ; durée du scénario ≤ 90 s (builds en parallèle par `Parallel.ForEach`).
- Critère de sortie : le témoin réussit, chaque cas négatif échoue « pour la bonne raison » attendue (diagnostic absent) ; liste des cas dans le compte rendu.
