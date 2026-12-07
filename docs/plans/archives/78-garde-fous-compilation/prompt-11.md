# Prompt 11 — G2 : chargeur commun, clients sans réflexion

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-gardes.md](contrat-gardes.md).

- Objectif : projet `src/RacingGame.Host.Loader` (catégorie chargeur) avec `HostFactoryLoader.Load(string directory, string compositionAssembly) : IHostFactory` (code repris de `HostComposerLoader` et `LauncherHost`) ; Godot et launcher l'appellent ; `BannedSymbols.Clients.txt` et paquet `Microsoft.CodeAnalysis.BannedApiAnalyzers` branchés par `Directory.Build.targets` sur la catégorie client.
- Fichiers de départ : `src/clients/RacingGame.Client.Godot/Assembly/HostComposerLoader.cs` (l.16-21), `src/RacingGame.Launcher/LauncherHost.cs` (l.22-30), csproj Godot (cible `CopyHostComposition`).
- Lectures de fichiers par les clients (`File`, `Directory`) : les passer par le contrat (`IContentSource`, `IHostUserData`) ; ce qui reste au plan 79 (menus) va dans les dettes `[plan 79-hote-calcule-client-applique]`.
- Scénarios d'itération : `RG_ONLY=garde-fous|architecture|contrat d'hôte` ; build de la solution.
- Critère de sortie : cas `RS0030` vert ; plus aucun appel interdit hors dettes.
