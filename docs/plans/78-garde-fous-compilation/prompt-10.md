# Prompt 10 — G1 : graphe des projets à la compilation

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-gardes.md](contrat-gardes.md).

- Objectif : `src/ProjectGraph.props` (catégories, références et paquets autorisés, repris de la table `Graph` de `ArchitectureScenarios.cs` l.15 et du contrat), `src/Directory.Build.targets` (cible `RgCheckProjectGraph`, erreur `RG0001` avec le projet et la référence fautive) ; `ArchitectureScenarios` lit `ProjectGraph.props` et sa table `Graph` disparaît.
- Godot : vérifier que `Godot.NET.Sdk` importe `Directory.Build.targets` (build du csproj Godot avec une référence interdite ajoutée localement, puis retirée).
- Violations existantes : aucune attendue (le plan 77 a déjà réduit le graphe) ; s'il y en a, ligne dans `src/garde-fous-dettes.txt` au format du contrat.
- Scénarios d'itération : `RG_ONLY=garde-fous|architecture` ; `dotnet build RacingGame.sln -c Release`.
- Critère de sortie : cas `RG0001` du scénario vert ; solution verte.
